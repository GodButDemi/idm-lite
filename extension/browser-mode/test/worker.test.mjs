import test from "node:test";
import assert from "node:assert/strict";

const event=()=>({listeners:[],addListener(fn){this.listeners.push(fn);},fire(...args){for(const f of this.listeners) f(...args);}});
const runtime={id:"abc",getURL:p=>"chrome-extension://abc/"+p,onMessage:event()};
const sent=[],ports=[],tabs=[],downloads=[],menus=[];
const id="HY_utC-hrjI";
const tick=()=>new Promise(r=>setImmediate(r));
runtime.connectNative=name=>{
  if(name==="com.idmlite.files.portable") throw Error("Specified native messaging host not found.");
  assert.equal(name,"com.idmlite.video.portable");
  const port={postMessage:m=>sent.push(m),onMessage:event(),onDisconnect:event(),disconnect(){}};
  ports.push(port);
  return port;
};
globalThis.chrome={runtime,
  action:{onClicked:event(),setBadgeText:async()=>{},setBadgeBackgroundColor:async()=>{},
    setPopup:async x=>menus.push(x.popup),openPopup:async()=>menus.push("opened")},
  downloads:{onChanged:event(),onDeterminingFilename:event(),download:async m=>{downloads.push(m);return 21;},
    search:async()=>[{state:"complete",fileSize:111,byExtensionId:runtime.id}]},
  tabs:{onRemoved:event(),create:async({url})=>{tabs.push(url);return {id:tabs.length};},update:async()=>{}}
};
globalThis.fetch=async (url,options)=>{
  assert.equal(url,"https://www.youtube.com/watch?v="+id);
  assert.equal(options.credentials,"omit");
  return {ok:true,text:async()=>"var ytInitialPlayerResponse = "+JSON.stringify({
    videoDetails:{videoId:id,title:"Fixture"},playabilityStatus:{status:"OK"},
    microformat:{playerMicroformatRenderer:{}},streamingData:{adaptiveFormats:[{height:360},{height:1080}]}
  })+";"};
};
await import("../chrome/worker.mjs");
const current={id:5,url:"https://www.youtube.com/watch?v="+id+"&list=unused&some=private"};
function status() {
  let out;
  runtime.onMessage.fire({type:"status",key:tabs.at(-1).split("#")[1]},
    {id:runtime.id,url:tabs.at(-1),frameId:0,tab:{id:tabs.length}},r=>out=r);
  return out;
}
test("toolbar opens only the panel on unrelated pages and incognito tabs",async()=>{
  for(const tab of [{...current,incognito:true},{...current,url:"https://notyoutube.com/watch?v="+id}]){
    chrome.action.onClicked.fire(tab);await tick();
    assert.deepEqual(menus.splice(0),["popup.html","opened",""]);
  }
  assert.equal(sent.length,0);
});
test("ordinary page messages cannot start the host",async()=>{
  runtime.onMessage.fire({type:"best",id},{id:runtime.id,url:current.url,frameId:0,tab:current},()=>{});
  await tick();
  assert.equal(sent.length,0);
});
test("single toolbar click selects highest resolution, deduplicates, saves verified audio and video",async()=>{
  chrome.action.onClicked.fire(current);
  chrome.action.onClicked.fire(current);
  await tick();
  assert.deepEqual(sent,[{id,height:1080}]);
  assert.equal(tabs.length,1);
  assert.equal(status().state,"running");
  let suggested;
  chrome.downloads.download=async m=>{
    downloads.push(m);
    chrome.downloads.onDeterminingFilename.fire({url:m.url,filename:"a".repeat(64)},s=>suggested=s);
    return 21;
  };
  const reply={state:"ready",port:34058,token:"a".repeat(64),sha256:"f".repeat(64),title:"File",
    ext:"mp4",height:1080,width:1920,audio:"aac",channels:2,bytes:111};
  ports[0].onMessage.fire(reply);
  ports[0].onMessage.fire(reply);
  await tick();
  assert.equal(downloads.length,1);
  assert.deepEqual(suggested,{filename:"idmLite - File.mp4",conflictAction:"uniquify"});
  chrome.downloads.onDeterminingFilename.fire({url:downloads[0].url,byExtensionId:runtime.id},s=>suggested=s);
  await tick();
  assert.equal(suggested,undefined);
  assert.deepEqual(downloads[0],{url:"http://127.0.0.1:34058/"+reply.token,filename:"idmLite - File.mp4",conflictAction:"uniquify",saveAs:false});
  assert.equal(status().state,"complete");
  assert.equal(status().token,undefined);
});
test("failed native startup has visible recovery, rejects wrong resolution, does not start a Chrome download",async()=>{
  chrome.action.onClicked.fire(current);await tick();
  ports.at(-1).onDisconnect.fire();
  assert.match(status().message,/KUR\.cmd/);
  chrome.action.onClicked.fire(current);await tick();
  ports.at(-1).onMessage.fire({state:"ready",port:30000,token:"a".repeat(64),sha256:"f".repeat(64),
      ext:"mp4",height:720,channels:2,audio:"aac",bytes:111});
  assert.equal(status().state,"error");
  assert.equal(downloads.length,1);
});

test("social toolbar click sends one canonical post to the helper without page fetch or playback",async t=>{
  const get=t.mock.method(globalThis,"fetch",async()=>{throw Error("Unexpected network request");});
  for(const [platform,label,url] of [
    ["x","X","https://x.com/demo/status/12345"],
    ["instagram","Instagram Reels","https://www.instagram.com/reel/AbC_321/"],
    ["tiktok","TikTok","https://www.tiktok.com/@demo/video/12345"]
  ]) {
    const before=sent.length;
    const saved=downloads.length;
    chrome.action.onClicked.fire({id:9,url:url+"?tracking=private"});
    chrome.action.onClicked.fire({id:9,url});
    await tick();
    assert.deepEqual(sent.slice(before),[{platform,url}]);
    assert.equal(status().label,label);
    assert.equal(status().state,"running");
    assert.equal(status().url,undefined);
    ports.at(-1).onMessage.fire({state:"ready",title:"Example",port:40001,token:"3".repeat(64),
      sha256:"1".repeat(64),ext:"mp4",height:1920,width:1080,video:"h264",audio:"aac",channels:2,bytes:111});
    await tick();
    assert.equal(status().state,"complete");
    assert.equal(status().title,"Example");
    assert.equal(status().height,1920);
    assert.equal(status().channels,2);
    assert.equal(downloads.length,saved+1);
    assert.equal(downloads.at(-1).filename,"idmLite - Example.mp4");
  }
  assert.equal(get.mock.callCount(),0);
});

test("only the popup can dispatch a pasted post and the worker rejects mixed requests",async()=>{
  const popup={id:runtime.id,url:runtime.getURL("popup.html")};
  const url="https://x.com/demo/status/4321";
  const before=sent.length;
  for(const [sender,args] of [
    [{...popup,tab:{}},{url}], [{...popup,url:"https://example.test/"},{url}],
    [popup,{url,id}], [popup,{url:"https://x.com.invalid/demo/status/4321"}]
  ]) runtime.onMessage.fire({type:"best",...args},sender,()=>{});
  chrome.action.onClicked.fire({id:10,url,incognito:true});
  await tick();
  assert.equal(sent.length,before);
  const started=await new Promise(reply=>runtime.onMessage.fire({type:"best",url:url+"?share=private"},popup,reply));
  assert.equal(started,true);
  assert.deepEqual(sent.slice(before),[{platform:"x",url}]);
  const saved=downloads.length;
  ports.at(-1).onMessage.fire({state:"ready",port:40001,token:"3".repeat(64),sha256:"1".repeat(64),
    ext:"mp4",height:720,width:1280,video:"h264",channels:0,bytes:111});
  await tick();
  assert.equal(status().state,"error");
  assert.equal(downloads.length,saved);
});

const guid="12345678-1234-1234-abcd-012345678901";
function ask(type="status",action,override={}) {
  const url=tabs.at(-1),key=url.split("#")[1];
  return new Promise(resolve=>runtime.onMessage.fire({type,key,action,id:"not-the-id"},
    {id:runtime.id,url,frameId:0,tab:{id:tabs.length},...override},resolve));
}
function bridge(t, running=false) {
  const fallback=runtime.connectNative;
  const frames=[];
  t.mock.method(runtime,"connectNative",name=>{
    if (name!=="com.idmlite.files.portable") return fallback(name);
    const port={onMessage:event(),onDisconnect:event(),disconnect(){},
      postMessage(data) {
        if (data.type==="ping") {
          port.onMessage.fire({ok:true,appRunning:running,protocolVersion:2,requestId:data.requestId});
          return;
        }
        frames.push({data,port});
      }};
    return port;
  });
  function reply(fields={}) {
    const {data,port}=frames.at(-1);
    port.onMessage.fire({ok:true,appRunning:true,protocolVersion:2,requestId:data.requestId,...fields});
  }
  return {frames,reply};
}

test("v2 queues canonical video once, restores closed result, and binds controls to the matching row",async t=>{
  const {frames,reply}=bridge(t);
  const stored={};
  chrome.storage={session:{set:async values=>Object.assign(stored,values),remove:async key=>delete stored[key]}};
  const previous=sent.length;
  chrome.action.onClicked.fire(current);
  chrome.action.onClicked.fire(current);
  await tick();
  assert.equal(frames.length,1);
  assert.deepEqual(frames[0].data,{type:"queueVideo",protocolVersion:2,requestId:frames[0].data.requestId,
    url:"https://www.youtube.com/watch?v="+id,suggestedFilename:"Fixture",height:1080});
  reply({id:guid});
  await tick();
  assert.equal(Object.keys(stored).length,1);
  assert.doesNotMatch(JSON.stringify(stored),/https|cookie|private/i);
  assert.equal(await ask("videoAction","pause",{tab:{id:500}}),null);
  assert.equal(await ask("videoAction","remove"),false);
  const tabCount=tabs.length;
  const page=tabs.at(-1);
  chrome.tabs.onRemoved.fire(tabCount);
  await tick();
  chrome.action.onClicked.fire(current);
  await tick();
  assert.equal(tabs.length,tabCount+1);
  assert.equal(tabs.at(-1),page);
  assert.equal(frames.length,1);
  const row={id:guid,filename:"Fixture.mp4",state:"downloading",downloadedBytes:1200,
    totalBytes:4000,progress:30,speed:100,etaSeconds:28};
  const status=ask();
  assert.equal(frames.at(-1).data.type,"list");
  reply({downloads:[{...row,id:"other",progress:94},row]});
  const result=await status;
  assert.equal(result.progress,30);
  assert.equal(result.eta,28);
  assert.equal(result.bytes,1200);
  assert.equal(result.speed,100);
  assert.equal(result.desktop,true);
  for (const action of ["pause","resume","cancel"]) {
    const pending=ask("videoAction",action);
    assert.deepEqual(frames.at(-1).data,{type:"action",id:guid,action,requestId:frames.at(-1).data.requestId,protocolVersion:2});
    reply({ok:action!=="cancel"});
    assert.equal(await pending,action!=="cancel");
  }
  const done=ask();
  reply({downloads:[{...row,state:"completed",sha256:"e".repeat(64),height:2160,width:3840,audio:"aac",
    video:"h264",duration:120,channels:2,downloadedBytes:4000}]});
  const complete=await done;
  assert.equal(complete.state,"complete");
  assert.equal(complete.channels,2);
  assert.equal(complete.height,2160);
  assert.equal(complete.progress,100);
  assert.equal(complete.downloadId,undefined);
  assert.equal(sent.length,previous);
  chrome.tabs.onRemoved.fire(tabs.length);
  await tick();
  assert.deepEqual(stored,{});
  frames.at(-1).port.onDisconnect.fire();
});

test("an indexed lookup distinguishes a removed Reel from a disconnected desktop and permits a new job",async t=>{
  const {frames,reply}=bridge(t);
  const stored={};
  chrome.storage={session:{set:async values=>Object.assign(stored,values),remove:async key=>delete stored[key]}};
  const reel={id:49,url:"https://www.instagram.com/reel/removed_job/"};
  chrome.action.onClicked.fire(reel);
  await tick();
  reply({id:guid});
  await tick();
  chrome.tabs.onRemoved.fire(tabs.length);
  await tick();
  chrome.action.onClicked.fire(reel);
  await tick();
  const first=ask();
  assert.equal(frames.at(-1).data.id,guid);
  reply({appRunning:false,downloads:[]});
  assert.equal((await first).state,"disconnected");
  assert.equal(Object.keys(stored).length,1);
  const second=ask();
  reply({appRunning:true,downloads:[]});
  assert.equal((await second).state,"error");
  assert.deepEqual(stored,{});
  chrome.action.onClicked.fire(reel);
  await tick();
  assert.equal(frames.filter(f=>f.data.type==="queueVideo").length,2);
  reply({ok:false,error:"rejected"});
  await tick();
  frames.find(f=>f.data.type==="list").port.onDisconnect.fire();
});

test("a failed Reel can be retried after worker suspension without losing active jobs",async t=>{
  const {frames,reply}=bridge(t);
  const stored={};
  chrome.storage={session:{set:async values=>Object.assign(stored,values),remove:async key=>delete stored[key]}};
  const reel={id:49,url:"https://www.instagram.com/reel/duration_test/"};
  chrome.action.onClicked.fire(reel);
  await tick();
  reply({id:guid});
  await tick();
  const pending=ask();
  reply({appRunning:false,downloads:[]});
  assert.equal((await pending).state,"disconnected");
  assert.equal(Object.keys(stored).length,1);
  const failed=ask();
  reply({downloads:[{id:guid,state:"failed",error:"duration mismatch"}]});
  assert.equal((await failed).state,"error");
  assert.deepEqual(stored,{});
  frames.at(-1).port.onDisconnect.fire();
  chrome.action.onClicked.fire(reel);
  await tick();
  assert.equal(frames.filter(f=>f.data.type==="queueVideo").length,2);
  reply({ok:false,error:"rejected"});
  await tick();
});

test("explicit unsupported response enables direct progress and cancellation, never on ambiguous disconnect",async t=>{
  const {frames,reply}=bridge(t);
  const previous=sent.length;
  const post={id:50,url:"https://www.instagram.com/reel/test_1234/?private=ref"};
  chrome.action.onClicked.fire(post);
  await tick();
  assert.equal(frames[0].data.url,"https://www.instagram.com/reel/test_1234/");
  assert.equal(frames[0].data.height,undefined);
  frames[0].port.onDisconnect.fire();
  await tick();
  assert.equal(status().state,"error");
  assert.equal(sent.length,previous);
  chrome.action.onClicked.fire(post);
  await tick();
  reply({ok:false,error:"unsupported"});
  await tick();
  assert.equal(sent.length,previous+1);
  const port=ports.at(-1);
  const disconnect=t.mock.method(port,"disconnect");
  port.onMessage.fire({type:"progress",state:"running",bytes:16384,total:65536,speed:1024});
  assert.equal(status().progress,25);
  assert.equal(status().eta,48);
  assert.equal(await ask("videoAction","pause"),false);
  assert.equal(await ask("videoAction","cancel"),true);
  assert.equal(disconnect.mock.callCount(),1);
  assert.equal(status().state,"cancelled");
});

test("a blocked passive desktop ping goes straight to the local helper without submitting a queue request",async t=>{
  const fallback=runtime.connectNative;
  const observed=[];
  t.mock.method(runtime,"connectNative",name=>{
    if (name!=="com.idmlite.files.portable") return fallback(name);
    const port={onMessage:event(),onDisconnect:event(),disconnect(){},
      postMessage(message) {
        observed.push(message);
        runtime.lastError={message:"Failed to start native messaging host."};
        port.onDisconnect.fire();
        delete runtime.lastError;
      }};
    return port;
  });
  const previous=sent.length;
  chrome.action.onClicked.fire(current);
  await tick();
  assert.equal(observed.length,1);
  assert.deepEqual(observed[0],{type:"ping",protocolVersion:2,requestId:observed[0].requestId});
  assert.equal(sent.length,previous+1);
  assert.deepEqual(sent.at(-1),{id,height:1080});
  assert.equal(status().direct,true);
  assert.equal(await ask("videoAction","cancel"),true);
});

test("legacy lists retain active videos, identify them in the popup and require confirmation before a fresh click",async t=>{
  const {frames,reply}=bridge(t,true);
  const stored={};
  chrome.storage={session:{set:async values=>Object.assign(stored,values),remove:async key=>delete stored[key]}};
  const reel={id:52,url:"https://www.instagram.com/reel/legacy_status/"};
  chrome.action.onClicked.fire(reel);
  await tick();
  reply({id:guid});
  await tick();
  const row={id:guid,state:"downloading",progress:20,filename:"Demo",downloadedBytes:50};
  const panel=new Promise(resolve=>runtime.onMessage.fire({type:"desktopStatus"},
    {id:runtime.id,url:runtime.getURL("popup.html")},resolve));
  reply({downloads:[row]});
  assert.equal((await panel).items[0].isVideo,true);
  const old=ask();
  assert.equal(frames.at(-1).data.id,guid);
  reply({ok:false});
  assert.equal(frames.at(-1).data.id,undefined);
  reply({downloads:[]});
  assert.equal((await old).legacyMissing,true);
  const cancelled=ask("videoAction","release");
  reply({downloads:[row]});
  assert.equal(await cancelled,false);
  const again=ask();
  reply({downloads:[]});
  assert.equal((await again).legacyMissing,true);
  const confirmed=ask("videoAction","release");
  reply({downloads:[]});
  assert.equal(await confirmed,true);
  assert.deepEqual(stored,{});
  assert.equal(frames.filter(f=>f.data.type==="queueVideo").length,1);
  chrome.action.onClicked.fire(reel);
  await tick();
  assert.equal(frames.filter(f=>f.data.type==="queueVideo").length,2);
  reply({ok:false,error:"rejected"});
  await tick();
});
