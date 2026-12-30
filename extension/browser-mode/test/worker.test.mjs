import test from "node:test";
import assert from "node:assert/strict";

const event=()=>({listeners:[],addListener(fn){this.listeners.push(fn);},fire(...args){for(const f of this.listeners) f(...args);}});
const runtime={id:"abc",getURL:p=>"chrome-extension://abc/"+p,onMessage:event()};
const sent=[],ports=[],tabs=[],downloads=[],menus=[];
const id="HY_utC-hrjI";
const tick=()=>new Promise(r=>setImmediate(r));
runtime.connectNative=name=>{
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
