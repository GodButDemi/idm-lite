import {test} from "node:test";
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {runInNewContext} from "node:vm";
const read=name=>readFileSync(new URL("../chrome/"+name,import.meta.url),"utf8");
const htmlPage = {origin:"https://demo.example"};
function scan(overrides) {
 const v={currentTime:0, paused:true,src:"",currentSrc:"",closest:()=>null,querySelectorAll:()=>[],
   getBoundingClientRect:()=>({left:10,top:10,right:650,bottom:350}),...overrides};
 const document={title:"Test",querySelectorAll:s=>{assert.equal(s,"video");return [v];}};
 return runInNewContext(read("media.js"),{document,location:htmlPage,URL,innerHeight:550,innerWidth:1024}).files;
}
test("unplayed HTML5 video ranks real source files without following page links",()=>{
 const files=scan({querySelectorAll:()=>[360,1080,720,360].map(h=>({src:htmlPage.origin+"/"+h+".mp4",getAttribute:()=>h+"p"}))});
 assert.equal(files.length,3);
 assert.equal(files[0].height,1080);
});
test("blocked, hidden, non-file, stream and credential-bearing sources do not appear",()=>{
 const src=htmlPage.origin+"/video.mp4";
 for (const props of [{mediaKeys:{}},{duration:Infinity},{checkVisibility:()=>false},{src:"blob:"+src},
  {src:src+"?key=secret"},{src:"https://other.example/movie.mp4"},{src:"https://user@demo.example/file.mov"},
  {src:"https://demo.example/about"}])assert.equal(scan({src,...props}).length,0);
});
test("no playback hooks and only scoped optional media permissions",()=>{
 const manifest=JSON.parse(read("manifest.json"));
 assert.deepEqual(manifest.permissions,["activeTab","scripting","downloads"]);
 assert.deepEqual(manifest.host_permissions,["https://www.youtube.com/*"]);
 assert.deepEqual(manifest.optional_host_permissions,["https://*.googlevideo.com/*"]);
 assert.doesNotMatch(read("popup.html")+read("popup.js")+read("sources.mjs"),/images-api|nasa\.gov|\.category\b|müzik/i);
 for(const file of ["stream.mjs","watch.js","badge.js","media.js","popup.js","sources.mjs","save.mjs","disk.mjs"])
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
