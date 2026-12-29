import test from "node:test";
import assert from "node:assert/strict";
import { freshChoice, stale, available, streamingURL, mediaURL, readResponse, resolve, videoId, watch } from "../chrome/sources.mjs";

// Fictional public video. Every request is answered in memory.
const id = "A1s_B2t-C3u";
const name = "Orion Crew Briefing With Ground Control";
const date = "2023-02-10";
const description = "Flight engineers describe their mission to reporters in the control room.";
const cdn = "https://r2.test.googlevideo.com/videoplayback";
const nasaChannel = "UC_aP7p621ATY_yAa8jMqUVA";
const mp4 = { itag: 22, url: cdn+"?itag=22", height: 720, width: 1280, fps: 30, bitrate: 1000000,
  contentLength: "8000000", approxDurationMs: "64000", mimeType: 'video/mp4; codecs="avc1.64001F, mp4a.40.2"' };
const picture = {...mp4, itag: 137, url: cdn+"?itag=137", height:1080, width:1920, mimeType: 'video/mp4; codecs="avc1.640028"'};
const audio = {itag:140, url:cdn+"?itag=140", mimeType:'audio/mp4; codecs="mp4a.40.2"',
  bitrate:128000, contentLength:"1024000", approxDurationMs:"64010"};
const page = (channelId="other") => ({
  videoDetails: {videoId:id, title:name, shortDescription:description, channelId, lengthSeconds:"64"},
  playabilityStatus:{status:"OK"},
  microformat:{playerMicroformatRenderer:{category:"Science & Technology",publishDate:date+"T10:10:10Z"}},
  streamingData:{formats:[mp4]}
});
const html = p => "<script>var ytInitialPlayerResponse = "+JSON.stringify(p)+";</script>";

function fixture(p, {status=200}={}) {
  const calls=[];
  async function get(url, options) {
    calls.push({url,options});
    options.signal.throwIfAborted();
    if (url===watch(id)) return new Response(html(p),{status});
    assert.fail("Unexpected request: "+url);
  }
  return {calls, run:signal=>resolve(id,signal,get)};
}

test("canonical watch, short links and Shorts drop unrelated parameters, lists and seek offsets", () => {
  assert.equal(watch(id), "https://www.youtube.com/watch?v="+id);
  for (const link of [watch(id)+"&list=abc", "https://m.youtube.com/watch?v="+id,
    "https://youtu.be/"+id+"?t=22", "https://youtube.com/shorts/"+id+"/"]) assert.equal(videoId(link),id);
  for (const bad of [watch(id)+"Z",watch(id).replace("https:","http:"),watch(id).replace("com","com.invalid"),
    watch(id).replace("www.","user@www."),watch(id).replace("com","com:8888"),"not a link"])
    assert.equal(videoId(bad), undefined);
});

test("only a complete JSON object is read, including escaped text and nested braces", () => {
  const obj={message:'say " } " \\\\ {', items:[{}, {k:"}" }]};
  assert.deepEqual(readResponse(html(obj)+"<script>throw new Error('no execution')</script>"),obj);
  assert.equal(readResponse("ytInitialPlayerResponse = {"),undefined);
  assert.equal(readResponse("no response"),undefined);
});

test("third-party hosts, fragments of a stream and unsafe schemes are rejected", () => {
  assert.equal(mediaURL(mp4.url),mp4.url);
  for (const raw of ["http://x.googlevideo.com/videoplayback",cdn.replace("com","com.attacker.invalid"),
      cdn.replace(".googlevideo","-googlevideo"),cdn.replace("r2","u:p@r2"),cdn.replace("com","com:444"),
      cdn+"/extra",cdn+"?sq=1",cdn+"?range=10-19",cdn+"?sabr=1","blob:"+cdn])
    assert.equal(mediaURL(raw),undefined,raw);
});

test("progressive files rank by height, FPS and bitrate and include audio", () => {
  const rows=available({formats:[mp4, {...mp4,itag:17,height:360,bitrate:8000000},
    {...mp4,itag:30,fps:60}, {...mp4,itag:31,fps:60,bitrate:2000000},picture]});
  assert.deepEqual(rows.map(f=>f.key), ["file-31","file-30","file-22","file-17"]);
  assert.equal(rows[0].audio,undefined);
});

test("adaptive video uses compatible highest-rate original audio, outranking a lower-quality file", () => {
  const high={...audio,itag:141,url:cdn+"?itag=141",bitrate:256000};
  const rows=available({formats:[mp4],adaptiveFormats:[picture,audio,high,
    {...audio,bitrate:500000,isDubbed:true}, {...audio,bitrate:450000,isDrc:true},
    {...audio,bitrate:420000,audioTrack:{audioIsDefault:false}},
    {...audio,bitrate:400000,mimeType:'audio/webm; codecs="opus"'}]});
  assert.deepEqual(rows.map(f=>f.key),["pair-137-141","file-22"]);
  assert.deepEqual(rows[0].audio,{url:high.url,size:Number(high.contentLength)});
  assert.equal(rows[0].seconds,64);
});

test("incomplete, mismatched, protected or unsupported streams are never offered as pairs", () => {
  for (const other of [[], [{...audio,contentLength:"0"}],[{...audio,approxDurationMs:"65000"}],
    [{...audio,mimeType:'audio/webm; codecs="opus"'}],[{...audio,isDescriptive:true}],
    [{...audio,signatureCipher:"opaque"}],[{...audio,drmFamilies:["test"]}],[{...audio,licenseInfos:[{}]}]])
    assert.deepEqual(available({adaptiveFormats:[picture,...other]}),[]);
  assert.deepEqual(available({formats:[{...mp4,cipher:"opaque"},{...mp4,drmTrackType:"protected"}],
    adaptiveFormats:[audio,{...picture,mimeType:"video/unknown"},{...picture,url:undefined}]}),[]);
});

test("a higher bitrate but mismatched duration does not hide the next compatible track", () => {
  const bad={...audio,itag:141,bitrate:256000,approxDurationMs:"74000"};
  assert.deepEqual(available({adaptiveFormats:[picture,bad,audio]}).map(r=>r.key),["pair-137-140"]);
});

test("unknown audio duration cannot be compared with the selected video", () => {
  for (const approxDurationMs of [undefined, "not-a-number"])
    assert.deepEqual(available({adaptiveFormats:[picture,{...audio,approxDurationMs}]}),[]);
});

test("container and codec must match on both tracks", () => {
  const vp9={...picture,mimeType:'video/webm; codecs="vp09.00.41.08"'};
  const opus={...audio,mimeType:'audio/webm; codecs="opus"'};
  assert.equal(available({adaptiveFormats:[vp9,opus]})[0].type,"webm");
  for (const pair of [
    [picture,{...audio,mimeType:'audio/mp4; codecs="opus"'}],
    [vp9,{...opus,mimeType:'audio/webm; codecs="mp4a.40.2"'}],
    [{...vp9,mimeType:'video/webm; codecs="avc1.640028"'},opus],
    [picture,opus], [vp9,audio]
  ]) assert.deepEqual(available({adaptiveFormats:pair}),[]);
});

test("public, non-NASA video resolves without contacting the archive or fetching media",async()=>{
  const f=fixture(page());
  const result=await f.run();
  assert.deepEqual(f.calls.map(c=>c.url),[watch(id)]);
  assert.equal(result.sources[0].url,mp4.url);
  assert.equal(result.sources[0].source,"YouTube");
});

test("invalid id, cancellation, and HTTP errors never start playback or fetch more sources",async()=>{
  await assert.rejects(resolve("../bad",undefined,()=>assert.fail("network call")));
  const f=fixture(page(),{status:403});
  await assert.rejects(f.run(),/403/);
  assert.equal(f.calls.length,1);
  const controller = new AbortController();
  controller.abort();
  await assert.rejects(fixture(page()).run(controller.signal),{name:"AbortError"});
});

test("private, mismatched, live, gated or DRM responses stop before transfer",async()=>{
  for (const change of [
    p=>p.videoDetails.videoId="differentID", p=>p.videoDetails.isPrivate=true, p=>p.videoDetails.isLive=true,
    p=>p.microformat.playerMicroformatRenderer.isUnlisted=true,
    p=>p.playabilityStatus.status="LOGIN_REQUIRED",p=>p.streamingData.licenseInfos=[{}]
  ]) {
    const p=page(nasaChannel);
    change(p);
    const f=fixture(p);
    await assert.rejects(f.run());
    assert.equal(f.calls.length,1);
  }
});

test("no direct file or pair means an explicit error, with no player or capture fallback",async()=>{
  const p=page();
  p.streamingData={adaptiveFormats:[{...picture,url:undefined}],serverAbrStreamingUrl:"https://example.invalid"};
  const f=fixture(p);
  await assert.rejects(f.run(),/doğrudan/i);
  assert.equal(f.calls.length,1);
});


test("category or absence of category cannot exclude a public video",async()=>{
  for(const category of ["Music","Müzik","Science","News","Other",undefined]){
    const p=page();
    p.microformat.playerMicroformatRenderer.category=category;
    assert.equal((await fixture(p).run()).sources[0].url,mp4.url);
  }
});
test("only the public YouTube page is consulted regardless of channel",async()=>{
 const f=fixture(page(nasaChannel));
 const r=await f.run();
 assert.equal(r.sources[0].source,"YouTube");
 assert.deepEqual(f.calls.map(x=>x.url),[watch(id)]);
 assert.equal(f.calls[0].options.credentials,"omit");
 assert.equal(f.calls[0].options.cache,"no-store");
});
const pair=[picture,audio].map(f=>({...f,lastModified:"1234",url:undefined}));
const transport={endpoint:cdn+"?sabr=1",config:"AAAA",version:"2.1"};
test("SABR uses first party only, no fabricated single-file URL, no partial or protected tracks",()=>{
 for(const url of ["http://googlevideo.com/videoplayback?sabr=1",cdn+"?sabr=1&sq=0",cdn+"?sabr=1&range=5-9",
       cdn.replace(".com",".com.test")+"?sabr=1",cdn.replace("https://","https://user@")+"?sabr=1",cdn])
   assert.equal(streamingURL(url),undefined);
 assert.equal(streamingURL(transport.endpoint),transport.endpoint);
 const [choice]=available({adaptiveFormats:pair},transport);
 assert.equal(choice.key,"stream-137-140");
 assert.equal(choice.url,undefined);
 assert.equal(choice.audio.size,1024000);
 for(const prop of [{drmFamilies:["test"]},{signatureCipher:"not public"},{cipher:"locked"}])
    assert.equal(available({adaptiveFormats:[pair[0],{...pair[1],...prop}]},transport).length,0);
});
test("403 at the media endpoint stops both tracks, no retry, file, or secondary request",async()=>{
 const {downloadStream}=await import("../chrome/stream.mjs");
 const [choice]=available({adaptiveFormats:pair},transport);
 const statuses=[];
 let calls=0, aborted=0;
 const folder={getFileHandle:async()=>({createWritable:async()=>({
    abort:async()=>{aborted++},close:async()=>assert.fail("commit"),write:async()=>assert.fail("bytes")
 })})};
 const get=async(url,opt)=>{
   calls++;
   assert.equal(new URL(url).hostname,new URL(cdn).hostname);
   assert.equal(opt.credentials,"omit");assert.equal(opt.referrerPolicy,"no-referrer");
   return new Response(null,{status:403,headers:{"Content-Type":"application/vnd.yt-ump"}});
 };
 await assert.rejects(downloadStream({id},choice,folder,new AbortController().signal,()=>{},s=>statuses.push(s),get),/HTTP 403/);
 assert.deepEqual(statuses,[403]);assert.equal(calls,1);assert.equal(aborted,2);
});
test("only expiring URLs are renewed, never changes quality or retries an access denial",async()=>{
 const expiry=Date.now()+5000;
 const [f]=available({formats:[{...mp4,url:cdn+"?expire="+Math.floor(expiry/1000)}]});
 assert.ok(stale(f));
 const [current]=available({formats:[mp4]});
 const get=p=>async()=>new Response(html(p));
 assert.equal(await freshChoice(id,current,undefined,()=>assert.fail("unnecessary refresh")),current);
 assert.equal((await freshChoice(id,f,undefined,get(page()))).url,mp4.url);
 const p=page();
 p.streamingData.formats=[{...mp4,height:360}];
 await assert.rejects(freshChoice(id,f,undefined,get(p)),/süresi/);
 let calls=0;
 await assert.rejects(freshChoice(id,f,undefined,async()=>{calls++;return new Response(null,{status:403});}),/403/);
 assert.equal(calls,1);
});
