import {test} from "node:test";
import assert from "node:assert/strict";
import {collectMedia,downloadItem,mediaDetails,scanTab} from "../chrome/page-media.mjs";
import publisher from "../chrome/publisher.js";

const tab = {id:12,url:"https://example.org/page",title:"Ders"};
const video = {kind:"video",type:"mp4",url:"https://cdn.example.org/a.mp4?x=1",width:1920,height:1080,title:"Ders",seconds:3605};
const audio = {kind:"audio",type:"mp3",url:"https://cdn.example.org/b.mp3",title:"Ses.mp3",seconds:62.1};
const frame = (...files)=>({result:{files}});
const id = "A1s_B2t-C3u";

test("multi-frame scan has no side effects and clicking an audio row transfers only that file",async()=>{
  const calls=[];
  const api={
    tabs:{query:async()=>[tab]},
    scripting:{executeScript:async ({target,files})=>{
      assert.deepEqual(files,["media.js"]);
      assert.deepEqual(target,{tabId:tab.id,allFrames:true});
      return [frame(video),frame({...video,url:video.url+"#t=12"},audio),{result:null}];
    }},
    downloads:{download:async data=>{calls.push(data);return 34;}}
  };
  const {items}=await scanTab(api);
  assert.deepEqual(calls,[]);
  assert.deepEqual(items.map(mediaDetails),["Video · MP4 · 1920 × 1080 · 1:00:05","Ses · MP3 · 1:02"]);
  assert.deepEqual(await downloadItem(api,items[1],publisher.mediaName),{id:34});
  assert.deepEqual(calls,[{url:audio.url,filename:"idmLite - Ses.mp3",conflictAction:"uniquify",saveAs:false}]);
});
test("an inaccessible subframe does not suppress media from the current page",async()=>{
  const calls=[];
  const api={tabs:{query:async()=>[tab]},scripting:{executeScript:async ({target})=>{
    calls.push(target.allFrames);
    if (target.allFrames) throw Error("Cannot access frame");
    return [frame(video)];
  }}};
  const {items}=await scanTab(api);
  assert.deepEqual(calls,[true,false]);
  assert.equal(items[0].url,video.url);
  api.tabs.query=async()=>[{id:10,url:"chrome://newtab/"}];
  assert.deepEqual(await scanTab(api),{unavailable:true,items:[]});
  assert.equal(calls.length,2);
});
test("the only helper requests are for a specific video and carry no query data",async()=>{
  const embed={result:{embeds:[{id,title:"Ders"},{id},{id:"not a video"}]}};
  const items=collectMedia(tab,[embed,embed,frame(audio)]);
  assert.equal(items.length,2);
  const posted=[];
  const api={runtime:{sendMessage:async message=>{posted.push(message);return true;}}};
  assert.deepEqual(await downloadItem(api,items[0]),{queued:true});
  const [reel]=collectMedia({...tab,url:"https://instagram.com/reel/abc/?user=1"},[]);
  await downloadItem(api,reel);
  assert.deepEqual(posted,[{type:"best",id},{type:"best",url:"https://www.instagram.com/reel/abc/"}]);
  assert.equal(collectMedia({...tab,incognito:true},[embed]).length,0);
  const [watch]=collectMedia({...tab,url:"https://www.youtube.com/watch?v="+id+"&list=example"},[]);
  assert.deepEqual(watch.request,{type:"best",id});
});
test("unsafe media URLs are skipped and filenames are local with a known extension",()=>{
  const unsafe=["blob:https://example.org/test","data:,x","file:///x.wav","https://user@host/b.mp3","javascript:void(0)"];
  assert.deepEqual(collectMedia(tab,[frame(...unsafe.map(url=>({...audio,url})))]),[]);
  const name=publisher.mediaName("../CON\\test:\u202e ?*|.MP3","mp3");
  assert.ok(!/[<>:"/\\|?*\u202e]/.test(name));
  assert.ok(name.endsWith("mp3") && !name.includes(".."));
  assert.throws(()=>publisher.mediaName("test","exe"));
  assert.throws(()=>publisher.mediaName("test","mp4/../evil"));
});
test("rejected downloads never appear as started",async()=>{
  await assert.rejects(downloadItem({downloads:{download:async()=>undefined}},audio,publisher.mediaName));
  await assert.rejects(downloadItem({runtime:{sendMessage:async()=>false}},{request:{type:"best",id}}));
});
