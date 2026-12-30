import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { runInNewContext } from "node:vm";
import { defaultExtensions, installDesktop, parseExtensions,sitePermission,exchange,createListReader } from "../chrome/desktop.mjs";

function event() {
  return { addListener(fn) { this.emit = fn; } };
}

const tick = () => new Promise(resolve => setImmediate(resolve));
const fixture = {
  id:9, state:"in_progress", url:"https://origin.example/file#skip", totalBytes:256,
  finalUrl:"https://cdn.example/test.zip", filename:"C:\\Dosyalar\\ödev.zip",
  referrer:"https://page.example/test#fragment", mime:"application/zip"
};
const uuid = "0033ece1-3886-4d36-bbc3-c011efc324eb";

function mock(t, prefs = {}, extras = {}) {
  t.mock.timers.enable({apis:["setTimeout"]});
  const ports = [], events = [], requests = [];
  const runtime = {
    id:"local", getURL:path=>"chrome-extension://local/"+path, onMessage:event(),
    connectNative(name) {
      assert.equal(name,"com.idmlite.files.portable");
      const port = {
        onMessage:event(), onDisconnect:event(),
        postMessage(message) { requests.push(message); },
        reply(data = {}) {
          this.onMessage.emit({protocolVersion:2, requestId:requests.at(-1).requestId,
            ok:true, appRunning:true, ...data});
        },
        disconnect() { this.closed=true; this.onDisconnect.emit(); }
      };
      ports.push(port);
      return port;
    }
  };
  const downloads = {
    onDeterminingFilename:event(), cancel:async id=>events.push("cancel"+id)
  };
  const storage = {local:{get:async defaults=>({...defaults,...prefs})}};
  installDesktop({runtime, downloads, storage,...extras});
  function capture(values = {}) {
    const item = {...fixture, ...values};
    assert.equal(downloads.onDeterminingFilename.emit(item,()=>events.push("suggest"+item.id)),true);
  }
  function send(message, overrides = {}) {
    const sender = {url:runtime.getURL("popup.html"),id:runtime.id,...overrides};
    return new Promise(resolve=>{
      if (!runtime.onMessage.emit(message,sender,resolve)) resolve(undefined);
    });
  }
  return { runtime, downloads, storage, ports, events, requests, capture, send };
}

test("desktop extension keeps the shared parser and omits Windows installers and images by default",()=>{
  const code = readFileSync(new URL("../../chrome/formats.js",import.meta.url),"utf8");
  const desktop = runInNewContext(code+"\nformats");
  const excluded=["exe","iso","msi","msix"];
  assert.deepEqual(defaultExtensions,[...desktop.defaults].filter(ext=>!excluded.includes(ext)));
  assert.deepEqual(parseExtensions(excluded.join(", ")),excluded);
  for (const text of [" *.ZIP; zip , .MOV\n tar.gz ","raw,abc_2","","!file","..zip", "a.b.c.d"]) {
    const parsed = desktop.parse(text);
    assert.deepEqual(parseExtensions(text),parsed && [...parsed]);
  }
});

test("v2 ACK opens desktop handoff before cancelling, excludes paths, fragments and cookies",async t=>{
  const x = mock(t);
  assert.deepEqual(x.ports,[]);
  x.capture();
  await tick();
  assert.deepEqual(x.events,[]);
  const request = x.requests[0];
  assert.deepEqual(request,{
    type:"addDownload", protocolVersion:2, requestId:request.requestId, cookieHeader:"",
    url:"https://origin.example/file", finalUrl:fixture.finalUrl, referrer:"https://page.example/test",
    suggestedFilename:"ödev.zip", userAgent:navigator.userAgent, totalBytes:256, contentType:"application/zip"
  });
  x.ports[0].reply({requestId:"unrelated"});
  await tick();
  assert.deepEqual(x.events,[]);
  x.ports[0].reply();
  await tick();
  assert.deepEqual(x.events,["cancel9","suggest9"]);
  assert.equal(x.ports[0].closed,true);
});

test("disabled, excluded, unrelated, incognito and local video transfers stay in the browser",async t=>{
  const prefs = {};
  const x = mock(t,prefs);
  const variants = [{byExtensionId:"local"},{byExtensionId:"different"},
    {url:"http://127.0.0.1:45123/"+"a".repeat(64),filename:"demo.mp4"},
    {finalUrl:"http://127.0.0.1:45123/"+"f".repeat(64),filename:"demo.mp4"},
    {url:"blob:https://example.org/"},{url:"data:text/plain,hello"},
    {finalUrl:"http://username:pw@localhost/test.zip"},{url:"https://a.test/"+"a".repeat(8200)},
    {incognito:true},{paused:true},{state:"complete"},{filename:"file.html"}];
  for (const entry of variants) x.capture(entry);
  await tick();
  for (const host of ["page.example","origin.example","cdn.example","example"]) {
    prefs.excluded = [host];
    x.capture();
    await tick();
  }
  prefs.excluded = [];
  prefs.enabled = false;
  x.capture();
  await tick();
  assert.equal(x.ports.length,0);
  assert.deepEqual(x.events,Array(variants.length+5).fill("suggest9"));
});

test("custom extensions support filename-less requests at localhost",async t=>{
  const x = mock(t,{extensions:["custom"]});
  x.capture();
  x.capture({id:10,url:"http://127.0.0.1:8000/sample.CUSTOM",finalUrl:"",filename:""});
  await tick();
  assert.equal(x.requests.length,1);
  x.ports[0].reply();
  await tick();
  assert.deepEqual(x.events,["suggest9","cancel10","suggest10"]);
});

test("identical requests share one handoff and expire after two seconds",async t=>{
  const x=mock(t);
  x.capture();
  x.capture({id:10});
  await tick();
  assert.equal(x.requests.length,1);
  x.ports[0].reply();
  await tick();
  t.mock.timers.tick(1999);
  x.capture({id:11});
  await tick();
  assert.equal(x.requests.length,1);
  assert.equal(x.events.filter(e=>e.startsWith("cancel")).length,3);
  t.mock.timers.tick(1);
  x.capture({id:12});
  await tick();
  assert.equal(x.requests.length,2);
  x.ports[1].reply({ok:false});
  await tick();
  assert.equal(x.events.at(-1),"suggest12");
});

test("shared endpoints, filenames and redirects do not swallow different files or signed query strings",async t=>{
  const x=mock(t);
  x.capture();
  x.capture({id:10,finalUrl:fixture.finalUrl+"?n=1"});
  x.capture({id:11,finalUrl:fixture.finalUrl+"?n=2"});
  x.capture({id:12,url:"https://origin.example/other"});
  x.capture({id:13,filename:"different.zip"});
  await tick();
  assert.equal(x.requests.length,5);
  for (let i=0;i<5;i++) x.ports[i].reply({requestId:x.requests[i].requestId, ok:i!==3});
  await tick();
  assert.deepEqual(x.events.filter(v=>v.startsWith("cancel")),["cancel9","cancel10","cancel11","cancel13"]);
  assert.ok(x.events.includes("suggest12"));
});

const origin="https://cdn.example";
const same={url:origin+"/get"};

test("opted-in HTTPS files hand off whole cookies once to the desktop, including HttpOnly",async t=>{
  const calls=[];
  const x=mock(t,{sessionOrigins:[origin]},{
    permissions:{contains:async request=>{calls.push(request);return true;}},
    cookies:{getAll:async arg=>{calls.push(arg);return [{name:"oturum",value:"ABC123",httpOnly:true},
      {name:"a",value:"1"},{name:"b",value:"2"}];}}
  });
  x.capture(same);x.capture({...same,id:10});
  await tick();
  assert.deepEqual(calls,[{permissions:["cookies"],origins:[origin+"/*"]},{url:fixture.finalUrl}]);
  assert.equal(x.requests.length,1);
  assert.equal(x.requests[0].cookieHeader,"oturum=ABC123; a=1; b=2");
  assert.equal(x.requests[0].cookieTruncated,undefined);
  x.ports[0].reply();
  await tick();
  assert.equal(x.events.filter(v=>v.startsWith("cancel")).length,2);
});

test("no cookie reads by default, on redirects across sites, subdomains, HTTP, incognito or revoked permission",async t=>{
  const prefs={sessionOrigins:[]},reads=[];
  let enabled=true;
  const x=mock(t,prefs,{permissions:{contains:async()=>enabled},cookies:{getAll:async arg=>reads.push(arg)}});
  x.capture(same);
  await tick();
  prefs.sessionOrigins=[origin,"http://cdn.example"];
  x.capture();
  x.capture({...same,incognito:true});
  for (const url of ["https://sub.cdn.example/test.zip","http://cdn.example/test.zip"])
    x.capture({url,finalUrl:url});
  await tick();
  enabled=false;
  x.capture({...same,filename:"private.zip"});
  await tick();
  assert.equal(x.requests.length,5);
  assert.ok(x.requests.every(r=>r.cookieHeader===""));
  assert.deepEqual(reads,[]);
  assert.equal(sitePermission("https://cdn.example:8443"),null);
  assert.equal(sitePermission("http://cdn.example"),null);
  assert.equal(sitePermission("https://cdn.example/a"),null);
  assert.equal(sitePermission("https://*.example"),null);
});

test("read-only list polling shares one process, retires it after idle and ignores stale replies",async t=>{
  const x=mock(t);
  const read=createListReader({runtime:x.runtime});
  const a=read();
  assert.equal(read(),a);
  assert.equal(x.requests.length,1);
  const oldId=x.requests[0].requestId;
  x.ports[0].reply({downloads:[1]});
  assert.deepEqual((await a).downloads,[1]);
  t.mock.timers.tick(1400);
  const b=read();
  assert.equal(x.ports.length,1);
  assert.notEqual(x.requests.at(-1).requestId,oldId);
  x.ports[0].reply({requestId:oldId,downloads:[1]});
  x.ports[0].reply({downloads:[2]});
  assert.deepEqual((await b).downloads,[2]);
  t.mock.timers.tick(9000);
  assert.equal(x.ports[0].closed,true);
  const c=read();
  assert.equal(x.ports.length,2);
  t.mock.timers.tick(8000);
  assert.equal(await c,null);
  assert.ok(x.requests.every(m=>m.type==="list"));
});

test("0.13.1 list rejection downgrades once without reopening the bridge or guessing that a job was deleted",async t=>{
  const x=mock(t);
  const read=createListReader({runtime:x.runtime});
  const a=read(uuid);
  assert.equal(x.requests[0].id,uuid);
  x.ports[0].reply({ok:false,appRunning:true});
  assert.equal(x.requests.length,2);
  assert.equal(x.requests[1].id,undefined);
  x.ports[0].reply({downloads:[{id:uuid}]});
  assert.deepEqual((await a).downloads,[{id:uuid}]);
  const b=read(uuid);
  assert.equal(x.requests[2].id,undefined);
  x.ports[0].reply({downloads:[]});
  assert.equal((await b).legacyList,true);
  assert.equal(x.ports.length,1);
});

test("empty cookies and API errors still hand off the download with an empty header",async t=>{
  const x=mock(t,{sessionOrigins:[origin]}, {permissions:{contains:async()=>true},
    cookies:{getAll:async({url})=>{if(url===fixture.finalUrl) throw Error("no permission");return [];}}});
  x.capture(same);
  x.capture({...same,finalUrl:fixture.finalUrl+"?empty=1"});
  await tick();
  assert.deepEqual(x.requests.map(r=>r.cookieHeader),["",""]);
});

test("UTF-8 JSON budget removes shorter-lived cookies first without splitting values",async t=>{
  const sample="ş".repeat(3000);
  const x=mock(t,{sessionOrigins:[origin]}, {permissions:{contains:async()=>true},
    cookies:{getAll:async()=>[{name:"short",value:"z".repeat(2000),expirationDate:1},
      {name:"long",value:sample,expirationDate:99},{name:"session",value:"a"}]}});
  x.capture(same);
  await tick();
  const [request]=x.requests;
  assert.equal(request.cookieTruncated,true);
  assert.equal(request.cookieHeader,"long="+sample+"; session=a");
  assert.ok(Buffer.byteLength(JSON.stringify(request))<=8192);
  assert.ok(request.cookieHeader.length<=8000);
});

test("v2 queue disambiguates explicit unsupported, absent host, rejection, lost reply and malformed ACK",async t=>{
  const x=mock(t);
  const request={type:"queueVideo",url:"https://x.com/demo/status/12345"};
  const call=()=>exchange({runtime:x.runtime},request);
  function submit() {
    const waiting=call();
    const ping=x.requests.at(-1);
    assert.deepEqual(ping,{type:"ping",protocolVersion:2,requestId:ping.requestId});
    x.ports.at(-1).reply({appRunning:false});
    assert.notEqual(x.requests.at(-1).requestId,ping.requestId);
    assert.equal(x.requests.at(-1).type,"queueVideo");
    return waiting;
  }
  for(const [data,expected] of [[{id:uuid},{id:uuid}], [{},null],
    [{ok:false,error:"unsupported"},{unavailable:true}],[{ok:false},{rejected:true}],
    [{id:"bad-id"},null],[{protocolVersion:1},null]]) {
    const result=submit();
    x.ports.at(-1).reply(data);
    assert.deepEqual(await result,expected);
  }
  const lost=submit();
  t.mock.timers.tick(16000);
  assert.equal(await lost,null);
  const disconnected=submit();
  x.ports.at(-1).disconnect();
  assert.equal(await disconnected,null);
  const missing=call();
  x.runtime.lastError={message:"Specified native messaging host not found."};
  x.ports.at(-1).disconnect();
  assert.deepEqual(await missing,{unavailable:true});
  const unresponsive=call();
  t.mock.timers.tick(8000);
  assert.deepEqual(await unresponsive,{unavailable:true});
  assert.equal(x.requests.at(-1).type,"ping");
});

test("timeout, host failure and invalid ACKs return ownership to Chrome, retry immediately",async t=>{
  const x = mock(t);
  for (const reply of [{ok:false},{protocolVersion:1},{appRunning:false}]) {
    x.capture();
    await tick();
    x.ports.at(-1).reply(reply);
    await tick();
  }
  x.capture();
  await tick();
  x.ports.at(-1).disconnect();
  await tick();
  x.capture();
  await tick();
  t.mock.timers.tick(8000);
  x.ports.at(-1).reply();
  await tick();
  x.runtime.connectNative = ()=>{throw Error("no bridge");};
  x.capture();
  await tick();
  assert.equal(x.ports.length,5);
  assert.ok(x.ports.every(port=>port.closed));
  assert.deepEqual(x.events, Array(6).fill("suggest9"));
});

test("only the popup can check status and control a download", async t=>{
  const x=mock(t);
  const action={type:"desktopAction",id:uuid,action:"pause"};
  for(const sender of [{url:fixture.url},{id:"unrelated"},{tab:{id:1}},
    {url:x.runtime.getURL("result.html")}]) {
    assert.equal(await x.send(action,sender),undefined);
    assert.equal(await x.send({type:"desktopStatus"},sender),undefined);
  }
  assert.equal(await x.send({...action,id:"not-a-guid"}),false);
  assert.equal(await x.send({...action,action:"remove"}),false);
  assert.equal(x.requests.length,0);
  for(const command of ["pause","resume","cancel"]) {
    const result=x.send({...action,action:command,extra:"ignored"});
    assert.deepEqual(x.requests.at(-1),{
      type:"action",action:command,id:uuid,protocolVersion:2,requestId:x.requests.at(-1).requestId
    });
    x.ports.at(-1).reply();
    assert.equal(await result,true);
  }
});

test("passive popup uses no startup or openSetup request, only sanitized list fields",async t=>{
  const x=mock(t);
  const status={type:"desktopStatus"};
  const idle=x.send(status);
  assert.equal(x.requests[0].type,"ping");
  assert.equal(x.requests[0].openSetup,undefined);
  x.ports[0].reply({appRunning:false});
  assert.deepEqual(await idle,{connected:true,appRunning:false,items:[]});
  const active=x.send(status);
  x.ports[1].reply();
  assert.equal(x.requests.at(-1).type,"list");
  const row={id:uuid,state:"paused",filename:"C:\\data\\test.zip",progress:34,speed:0,totalBytes:12,url:fixture.url};
  x.ports[1].reply({downloads:[null,{...row,id:"invalid"},...Array(6).fill(row)]});
  assert.deepEqual(await active,{connected:true,appRunning:true,items:Array(5).fill({
    id:uuid,state:"paused",filename:"test.zip",progress:34,speed:0,totalBytes:12
  })});
  const failed=x.send(status);
  x.ports.at(-1).disconnect();
  assert.deepEqual(await failed,{connected:false,appRunning:false,items:[]});
});
