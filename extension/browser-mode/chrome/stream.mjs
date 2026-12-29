import {SabrStream,buildSabrFormat} from "./googlevideo.mjs";
import {streamingURL} from "./sources.mjs";

async function consume(input,handle,signal,report) {
  const writer=await handle.createWritable();
  const reader=input.getReader();
  let count=0;
  try {
    for (;;) {
      signal.throwIfAborted();
      const {value,done}=await reader.read();
      if(done) break;
      signal.throwIfAborted();
      await writer.write(value);
      count+=value.byteLength;
      report(count);
    }
    signal.throwIfAborted();
    if (!count) throw Error("Boş akış.");
    await writer.close();
    const file=await handle.getFile();
    if (file.size!==count) throw Error("Eksik medya parçası.");
    return file;
  } catch (e) {await writer.abort().catch(()=>{});throw e;}
  finally {reader.releaseLock();}
}

export async function downloadStream(job,f,folder,signal,report,notify,get=fetch) {
  const {video,audio,endpoint,config,version}=f.stream;
  signal.throwIfAborted();
  if (!streamingURL(endpoint)) throw Error("YouTube medya sunucusu doğrulanamadı.");
  const host=new URL(endpoint).hostname;
  let fail, status,received=false;
  const stop=()=>{
    if(!session.isAborted) void session.abort().catch(()=>{});
  };
  const session=new SabrStream({
    videoId:job.id,
    serverAbrStreamingUrl:endpoint,
    videoPlaybackUstreamerConfig:config,
    clientInfo:{clientName:1,clientVersion:version},
    formats:[video,audio].map(buildSabrFormat),
    fetchFunction:async (url,opt)=>{
      signal.throwIfAborted();
      const safe=streamingURL(url);
      if(!safe || new URL(safe).hostname!==host) throw Error("Kaynak değişti.");
      const res=await get(safe,{method:"POST",body:opt.body,signal:AbortSignal.any([signal,opt.signal]),
        headers:{"Content-Type":"application/x-protobuf","Accept":"application/vnd.yt-ump"},
        redirect:"error",referrerPolicy:"no-referrer",credentials:"omit",cache:"no-store"});
      status=res.status;
      notify(status);
      if(!res.ok) fail="YouTube medya sunucusu HTTP "+res.status+" döndürdü.";
      if(res.ok)received=true;
      return res;
    }
  });
  session.on("streamProtectionStatusUpdate",s=>{
    if (s.status>1) {fail="YouTube ek doğrulama istiyor. Aktarım durdu.";stop();}
  });
  session.on("error",()=>{});
  const handles=await Promise.all(["video","audio"].map(name=>folder.getFileHandle(name,{create:true})));
  signal.throwIfAborted();
  signal.addEventListener("abort",stop,{once:true});
  const tasks=[];
  try {
    const all=session.start({videoFormat:video.itag,audioFormat:audio.itag,maxRetries:0,stallDetectionMs:20000,isPostLiveDvr:false});
    tasks.push(consume(all.videoStream,handles[0],signal,n=>report(0,n)),
               consume(all.audioStream,handles[1],signal,n=>report(1,n)));
    const files=await Promise.all(tasks);
    if (fail || !received) throw Error();
    return files;
  } catch {
    stop();
    await Promise.allSettled(tasks);
    signal.throwIfAborted();
    throw Error(fail || (!status ? "YouTube medya sunucusundan yanıt alınamadı." : "YouTube eksiksiz ses ve görüntü göndermedi."));
  } finally {signal.removeEventListener("abort",stop);}
}
