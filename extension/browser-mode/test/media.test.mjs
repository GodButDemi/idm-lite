import test from "node:test";
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {runInNewContext} from "node:vm";

const code=readFileSync(new URL("../chrome/media.js",import.meta.url),"utf8");
const page="https://demo.example";
function node(localName,properties={},attributes={}) {
  return {
    localName, closest:()=>null, checkVisibility:()=>true, paused:true,
    getBoundingClientRect:()=>({top:2000,width:640,height:360}),
    getAttribute:key=>attributes[key]??null,
    querySelectorAll:key=>key==="source[src]"?properties.children??[]:[],
    ...properties
  };
}
const source=(src,attributes)=>node("source",{src},attributes);
const link=(href,attributes)=>node("a",{href},attributes);
const frame=(src,properties)=>node("iframe",{src,...properties});
function scan(...elements) {
  const groups={"video, audio":["video","audio"],"a[href]":["a"],"iframe[src]":["iframe"]};
  const document={baseURI:page+"/media/",title:"Test",querySelectorAll:selector=>
    elements.filter(el=>selector==="*" || groups[selector]?.includes(el.localName))};
  return structuredClone(runInNewContext(code,{document,location:{origin:page},URL}));
}

test("a playing audio track, offscreen videos and an unplayed podcast are distinct, with one best copy per player",()=>{
  const first=node("video",{title:"Ders",currentSrc:page+"/media/low.mp4",src:"low.mp4",duration:124.5,
    videoWidth:640,videoHeight:360,children:[source("low.mp4"),source("high.mp4",{label:"1920 × 1080"}),source("mid.mp4",{res:"720p"})]});
  const playing=node("audio",{currentSrc:"https://cdn.example/bell.mp3?t=12#t=1",paused:false},{"aria-label":"Kayıt"});
  const second=node("video",{src:"http://demo.example:8090/test.webm"});
  const third=node("audio",{children:[source("podcast",{type:"audio/ogg; codecs=opus"})]});
  const result=scan(first,link("low.mp4"),playing,second,third,link("mid.mp4"),link("high.mp4#t=5"));
  assert.equal(result.page,page);
  assert.deepEqual(result.files.map(f=>[f.kind,f.title,f.type]),[
    ["audio","Kayıt","mp3"],["video","Ders","mp4"],["video","test","webm"],["audio","Test","ogg"]
  ]);
  assert.equal(result.files[0].url,"https://cdn.example/bell.mp3?t=12");
  assert.deepEqual(result.files[1],{kind:"video",title:"Ders",type:"mp4",width:1920,height:1080,
    seconds:124.5,url:page+"/media/high.mp4"});
  assert.equal(result.files[2].url,"http://demo.example:8090/test.webm");
  assert.equal(result.files[3].url,page+"/media/podcast");
});

test("resolution labels choose a higher source without guessing its width or duplicating the active stream",()=>{
  const {files}=scan(node("video",{currentSrc:"movie.mp4",videoHeight:1080,videoWidth:1920,
    children:[source("movie.mp4"),source("uhd.webm",{"data-quality":"auto",label:"4K"})]}));
  assert.equal(files.length,1);
  assert.equal(files[0].type,"webm");
  assert.equal(files[0].height,2160);
  assert.equal(files[0].width,0);
});

test("direct video and audio links are deduplicated without returning navigation, unrelated or disguised links",()=>{
  const {files}=scan(
    link("record%20one.WAV#time"),link("record%20one.WAV"),link("track.m4a"),
    link("https://cdn.example/episode?id=3",{type:"video/mp4"}),
    node("a",{href:"other.mov",textContent:"Kısa film"}),
    link("https://www.youtube.com/watch?v=A1s_B2t-C3u"),link("about"),
    link("download?name=video.mp4"),link("movie.mp4",{type:"text/html"}),
    link("video.mp4.exe",{type:"video/mp4"}),link("file%2Ebat",{type:"audio/wav"}),
    link("http://user:password@host.example/log.mp3"),link("file:///C:/music.wav"),
    link("data:video/mp4,bytes"),link("blob:https://demo.example/file.mov"),
    link("javascript:alert(1)//music.mp3"),link("https://x.example/file.mp4?x="+"x".repeat(8200))
  );
  assert.deepEqual(files.map(f=>f.title),["record one","track","Test","Kısa film"]);
  assert.deepEqual(files.map(f=>f.kind),["audio","audio","video","video"]);
});

test("hidden, broken, encrypted and live sources or fragments are not direct downloads",()=>{
  const blocked=["list.m3u8","list.mpd","init.m4s","part.ts","file.php"].map(url=>link(url,{type:"video/mp4"}));
  const {files}=scan(...blocked,
    node("video",{src:"live.mp4",duration:Infinity}),link("live.mp4"),
    node("video",{mediaKeys:{},children:[source("drm.mp4")]}),link("drm.mp4"),
    node("audio",{srcObject:{},src:"recording.mp3"}),
    node("audio",{error:{},src:"broken.mp3"}),
    node("a",{href:"hidden.mp3",checkVisibility:()=>false}),
    node("video",{src:"sponsor.webm",closest:()=>({})}),
    node("video",{src:"https://cdn.example/player.m3u8",videoHeight:1080})
  );
  assert.deepEqual(files,[]);
});

test("YouTube frame detection accepts a rendered official embed only, with no query, referrer or cookie data",()=>{
  const id="A1s_B2t-C3u",path="/embed/"+id;
  const {embeds,files}=scan(
    frame("https://www.youtube-nocookie.com"+path+"?start=2",{title:"Kısa ders"}),
    frame("https://youtube.com"+path),frame("https://youtube.com"+path+"/playlist"),
    frame("https://www.youtube.com/embed/not-an-id"),
    frame("https://example.org/embed/12345678901"),frame("https://youtube.com.invalid/embed/12345678901"),
    frame("https://user@youtube.com/embed/12345678901"),frame("http://youtube.com/embed/12345678901"),
    frame("https://www.youtube.com:8081/embed/12345678901"),
    frame("https://www.youtube.com/embed/12345678901",{checkVisibility:()=>false}),
    frame("https://www.youtube.com/embed/12345678901",{getBoundingClientRect:()=>({width:1,height:1})}),
    link("https://www.youtube.com/embed/12345678901")
  );
  assert.deepEqual(embeds,[{id,title:"Kısa ders"}]);
  assert.deepEqual(files,[]);
});

test("audio with custom controls and players inside open components are discoverable without playing",()=>{
  const sound=node("audio",{src:"recording.wav",controls:false,checkVisibility:()=>false});
  const film=node("video",{src:"player.mp4"});
  const root={querySelectorAll:s=>s==="video, audio"?[film]:[]};
  const host=node("my-player",{shadowRoot:root});
  const {files}=scan(sound,host,node("audio",{src:"private.mp3",closest:()=>({})}));
  assert.deepEqual(files.map(f=>f.title),["recording","player"]);
});
