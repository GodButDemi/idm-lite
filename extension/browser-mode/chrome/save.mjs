import {temporary,transfer} from "./disk.mjs";
import {resolve,resolveWithSession,sessionFetch,watch,freshChoice,fileSummary} from "./sources.mjs";
import {combineMedia} from "./mux.mjs";

const query = new URLSearchParams(location.search);
const el = id=>document.getElementById(id);
const control = new AbortController();
const {signal}=control;
let fileId, cancelled=false, denied;
let started=performance.now();
const mib=n=>(n/1048576).toLocaleString("tr-TR",{maximumFractionDigits:1})+" MiB";
function show(text,pct) {
  el("state").textContent=text;
  el("bar").value=pct;
}
async function serverAccess(f) {
  const origins=[...new Set((f.stream?[f.stream.endpoint]:[f.url,f.audio.url]).map(u=>new URL(u).origin+"/*"))];
  const permissions={origins};
  if(await chrome.permissions.contains(permissions)) return;
  el("note").textContent="Chrome’a bu video için seçilen medya sunucusuna erişim izni vermeniz gerekir. İzin Chrome’da kalabilir.";
  show("Aktarım izni bekleniyor",0);
  el("note").textContent+=" "+origins.map(origin=>new URL(origin).hostname).join(", ");
  el("allow").hidden=false;
  try {
    await new Promise((resolve,reject)=>{
      el("allow").onclick=()=>{
        chrome.permissions.request(permissions).then(allowed=>{
          if(allowed) resolve(); else reject(Error("Medya bağlantısı izni verilmedi."));
        },()=>reject(Error("Medya bağlantısı izni alınamadı.")));
      };
      signal.addEventListener("abort",()=>reject(signal.reason),{once:true});
    });
  } finally {el("allow").hidden=true;}
}
async function save(folder) {
  const id=query.get("id"), quality=query.get("quality");
  const ticket=location.hash.slice(1);
  if(ticket) {
    history.replaceState(null,"",location.pathname+location.search);
    if (chrome.extension?.inIncognitoContext ||
        !await chrome.runtime.sendMessage({type:"consumeSession",ticket,id,quality}))
      throw Error("Tek seferlik oturum isteği geçersiz. Eklentiden yeniden başlatın.");
  }
  const job=await (ticket?resolveWithSession(id,signal):resolve(id,signal));
  let f=job.sources.find(x=>x.key===query.get("quality")&&x.audio);
  if (!f) throw Error("Seçilen akış artık sunulmuyor.");
  el("name").textContent=job.title;
  el("link").href=watch(job.id);
  el("resolution").textContent=f.width+" × "+f.height;
  el("time").textContent=Math.round(f.seconds)+" sn";
  el("service").textContent="YouTube · "+(f.stream?"SABR":"Ses + görüntü")+
    (ticket?" · Chrome oturumu":" · Oturumsuz");
  await serverAccess(f);
  const actual=await freshChoice(job.id,f,signal,fetch,!!ticket);
  if (actual!==f) {f=actual; await serverAccess(f);}
  const get=ticket?sessionFetch(id,f):fetch;
  const total=f.size+f.audio.size;
  started=performance.now();
  el("note").textContent="Oynatma başlamadan doğrudan aktarılıyor.";
  show("YouTube medya sunucusuna bağlanılıyor…",0);
  const pos=[0,0];
  function report(i,n) {
    pos[i]=n;
    const got=pos[0]+pos[1];
    show(mib(got)+" / "+mib(total)+" · "+mib(got/Math.max(.1,(performance.now()-started)/1000))+"/sn",got/total*83);
  }
  let tracks;
  if(f.stream){
    const {downloadStream}=await import("./stream.mjs");
    tracks=await downloadStream(job,f,folder,signal,report,status=>{
      el("format").textContent="googlevideo.com · HTTP "+status;
      if(status===403) denied=fileSummary(job.sources);
    },get);
  } else {
  const tasks=[f,f.audio].map(async(track,i)=>transfer(track,await folder.getFileHandle(i?"audio":"video",{create:true}),signal,n=>report(i,n),get));
  try {tracks=await Promise.all(tasks);}
  catch(e) {control.abort();await Promise.allSettled(tasks);throw e;}
  }
  const handle=await folder.getFileHandle("media.out",{create:true});
  const out=await combineMedia(...tracks,f.seconds,handle,p=>show("Ses ve görüntü birleştiriliyor…",83+p*15),signal);
  if(!out.audioCodec || out.width!==f.width || out.height!==f.height) throw Error("Çözünürlük veya ses doğrulanamadı.");
  signal.throwIfAborted();
  el("format").textContent=out.videoCodec.toUpperCase()+" + "+out.audioCodec.toUpperCase();
  show("Dosya kaydediliyor…",99);
  const url=URL.createObjectURL(out.blob);
  try {
    const filename=publisher.filename(job.title,"https://example.invalid/video."+out.extension);
    fileId=await chrome.downloads.download({url,filename,conflictAction:"uniquify"});
    for(;;) {
      if(signal.aborted) {await chrome.downloads.cancel(fileId).catch(()=>{});signal.throwIfAborted();}
      const [it]=await chrome.downloads.search({id:fileId});
      if(!it || it.state==="interrupted") throw Error("İndirme durdu.");
      if(it.state==="complete"){
        if (it.bytesReceived!==out.blob.size) throw Error("Kayıt boyutu farklı.");
        break;
      }
      await new Promise(r=>setTimeout(r,350));
    }
  } finally {URL.revokeObjectURL(url);}
  document.body.dataset.state="done";
  show("İndirme tamamlandı · "+mib(out.blob.size)+" · "+((performance.now()-started)/1000).toFixed(1)+" sn",100);
  el("note").textContent="Ses ve görüntü yeniden kodlanmadan birleştirildi.";
  el("show").hidden=false;
}
el("show").onclick=()=>chrome.downloads.show(fileId);
el("stop").onclick=()=>{cancelled=true;control.abort();el("stop").disabled=true;};
try {await temporary(save);}
catch(e) {
  document.body.dataset.state="error";
  show(cancelled?"İptal edildi.":e instanceof TypeError?"Sunucu doğrudan aktarımı kabul etmedi.":e.message,0);
  el("note").textContent=cancelled?"Geçici dosyalar temizlendi.":"Dosya kaydedilmedi. "+
    (denied || "Başka kaynak veya oynatma kullanılmadı.");
  el("status").textContent=cancelled?"İptal edildi":"Aktarım durdu";
  el("status").className="status offline";
}
finally {el("stop").hidden=true;}
