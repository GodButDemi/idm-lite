import {test} from "node:test";
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {runInNewContext} from "node:vm";
const read=name=>readFileSync(new URL("../chrome/"+name,import.meta.url),"utf8");
const htmlPage = {origin:"https://demo.example"};
test("session handoff only works from popup to save, once, for the same quality and video",()=>{
 const handlers=[],base="chrome-extension://abc/";
 let seq=0,now=100;
 const chrome={runtime:{id:"abc",getURL:p=>base+p,onMessage:{addListener:fn=>handlers.push(fn)}},
   downloads:{onChanged:{addListener(){}}}};
 runInNewContext(read("badge.js"),{chrome,crypto:{randomUUID:()=>String(++seq)},Date:{now:()=>now},setTimeout(){}});
 const req={id:"A1s_B2t-C3u",quality:"stream-137-140"};
 const ask=(msg,sender)=>{
   let value;
   for(const fn of handlers)fn({...req,...msg},{id:"abc",...sender},reply=>{value=reply;});
   return value;
 };
 const popup={url:base+"popup.html"},save={url:base+"save.html?id="+req.id};
 const issue=(from=popup)=>ask({type:"prepareSession"},from);
 const use=(ticket,change={},from=save)=>ask({type:"consumeSession",ticket,...change},from);
 for(const from of [save,{url:"https://www.youtube.com/watch?v="+req.id},{...popup,id:"other"},{...popup,tab:{incognito:true}}])
   assert.equal(issue(from),undefined);
 const first=issue();
 assert.ok(first);
 assert.equal(use(first,{},popup),undefined);
 assert.equal(use(first),true);
 assert.equal(use(first),false);
 assert.equal(use(issue(),{id:"B1s_B2t-C3u"}),false);
 assert.equal(use(issue(),{quality:"pair-137-140"}),false);
 const late=issue();now+=30001;
 assert.equal(use(late),false);
});
function scan(overrides) {
 const v={localName:"video",currentTime:0, paused:true,src:"",currentSrc:"",closest:()=>null,getAttribute:()=>null,querySelectorAll:()=>[],
   getBoundingClientRect:()=>({left:10,top:10,right:650,bottom:350}),...overrides};
 const document={title:"Test",querySelectorAll:s=>s==="video, audio"?[v]:[]};
 return runInNewContext(read("media.js"),{document,location:htmlPage,URL,innerHeight:550,innerWidth:1024}).files;
}
test("unplayed HTML5 video offers only its best real source without following page links",()=>{
 const files=scan({querySelectorAll:()=>[360,1080,720,360].map(h=>({src:htmlPage.origin+"/"+h+".mp4",getAttribute:k=>k==="label"?h+"p":null}))});
 assert.equal(files.length,1);
 assert.equal(files[0].height,1080);
 assert.equal(files[0].url,htmlPage.origin+"/1080.mp4");
});
test("blocked, hidden, non-file, stream and credential-bearing sources do not appear",()=>{
 const src=htmlPage.origin+"/video.mp4";
 for (const props of [{mediaKeys:{}},{duration:Infinity},{checkVisibility:()=>false},{src:"blob:"+src},
  {src:"https://user@demo.example/file.mov"},{src:"https://other.example/movie.mpd"},
  {src:"https://demo.example/about"}])assert.equal(scan({src,...props}).length,0);
 const [cdn]=scan({src:"https://other.example/movie.mp4?key=sample"});
 assert.equal(cdn.url,"https://other.example/movie.mp4?key=sample");
 assert.equal(cdn.title,"movie");
});
test("no playback hooks or new mandatory host or cookie permissions",()=>{
 const manifest=JSON.parse(read("manifest.json"));
 assert.deepEqual(manifest.permissions,["activeTab","scripting","downloads","nativeMessaging","storage"]);
 assert.equal(manifest.action.default_popup,undefined);
 assert.equal(manifest.background.service_worker,"worker.mjs");
 assert.deepEqual(manifest.host_permissions,["https://www.youtube.com/*"]);
 assert.deepEqual(manifest.optional_permissions,["cookies"]);
 assert.deepEqual(manifest.optional_host_permissions,["https://*/*"]);
 assert.ok(!read("desktop-panel.mjs").includes("https://*/*"));
 assert.ok(!read("desktop.mjs").includes("https://*/*"));
 const feedback = 'href="https://godbutdemi.github.io/idm-lite/feedback/" target="_blank" rel="noreferrer noopener"';
 for(const file of ["popup.html","result.html"]) assert.ok(read(file).includes(feedback));
 assert.doesNotMatch(read("popup.html")+read("popup.js")+read("sources.mjs"),/images-api|nasa\.gov|\.category\b|müzik/i);
 for(const file of ["stream.mjs","watch.js","badge.js","worker.mjs","media.js","popup.js","sources.mjs","save.mjs","disk.mjs"])
  assert.doesNotMatch(read(file),/\.play\(|MediaSource|appendBuffer|__idmPlayerSession|player\.js|new Audio\(|getDisplayMedia|captureStream/);
 assert.doesNotMatch(read("save.mjs"),/chrome\.tabs\.create/);
});
test("YouTube watch action ignores synthetic clicks, can mount twice without duplicates",async()=>{
 let node, opened=0;
 const parent={contains:it=>node===it,prepend:it=>{assert.ok(!node);node=it;}};
 const document={getElementById:()=>node,querySelector:()=>parent,addEventListener(){},
   createElement:()=>({style:{},remove(){node=null;}})};
 const chrome={runtime:{sendMessage:async msg=>{assert.equal(msg.type,"openDirect");opened++;return true;}}};
 runInNewContext(read("watch.js"),{chrome,document,location:{pathname:"/watch"},setTimeout:fn=>fn()});
 await node.onclick({isTrusted:false});
 assert.equal(opened,0);
 await node.onclick({isTrusted:true});
 assert.equal(opened,1);
});
