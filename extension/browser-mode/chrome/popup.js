import {resolve,resolveWithSession,videoId,freshChoice,fileSummary,localPage} from "./sources.mjs";
import {socialVideo} from "./social.mjs";

const el = id => document.getElementById(id);
const fmt = n => n.toLocaleString("tr-TR",{maximumFractionDigits:1});
const size = n => fmt(n/1048576)+" MiB";
const duration = n => Math.floor(n/60)+":"+String(Math.floor(n%60)).padStart(2,"0");
let job, scanController, active, timer, starting = false;

function notice(message, status="") {
  el("notice").textContent=message;
  el("notice").dataset.result=status;
}
function choice() { return active?.sources[+el("quality").value]; }
function ready() {
  el("localBest").disabled=!active?.local || !el("rights").checked || starting;
  el("manual").disabled=el("localBest").disabled || !!active?.social;
  el("download").disabled=!choice() || !el("rights").checked || starting || (job?.state==="in_progress" && job.url===choice().url);
}
function describe(file) {
  const fps = file.fps>=48 ? Math.round(file.fps) : "";
  const q=file.height ? file.height+"p"+fps : "Video";
  const bytes = file.size ? " · "+size(file.size+(file.audio?.size||0)) : file.approx ? " · ≈ "+file.approx : "";
  return q+" · "+file.type.toUpperCase()+(file.stream?" · Akış":file.audio?" · İki dosya":" · Dosya")+bytes;
}
function updateChoice() {
  const f=choice();
  if (!f) return;
  el("origin").textContent=f.source+" · "+(active.id?"Sesli":"Doğrudan dosya")+
    (f.seconds ? " · "+duration(f.seconds) : "");
  el("download").textContent=(active.local?"Tarayıcıyla indir":"İndir")+(f.height ? " · "+f.height+"p" : "");
  const top=active.best>active.sources[0].height ? "En yüksek kalite ("+active.best+"p) kullanılamıyor. " : "";
  notice(top+(f.stream?fileSummary(active.sources)+" Sunucu aktarımı reddedebilir.":f.audio?
    "Ses ve görüntü birlikte indirilir. İlerleme sekmesini açık bırakın.":"İndirme Chrome’da sürer. Videoyu oynatmanız gerekmez."));
  ready();
}

async function detect(link, withSession=false) {
  scanController?.abort();
  const {signal}=scanController=new AbortController();
  active=null;
  el("video").hidden=true;
  el("rights").checked=false;
  el("heading").textContent=link ? "Bağlantıdaki video" : "Bu sekmedeki video";
  notice("Video aranıyor…");
  try {
    const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
    if(signal.aborted) return;
    const privateTab = tab?.incognito || chrome.extension?.inIncognitoContext;
    el("sessionChoice").hidden=!!privateTab;
    if (withSession && privateTab) throw Error("Gizli pencerede oturum kullanılamaz.");
    const raw=link || tab?.url;
    const social=socialVideo(raw);
    el("quality").hidden=el("download").hidden=el("manualChoice").hidden=!!social;
    if(social) {
      if(privateTab) throw Error("Bu video için normal bir Chrome penceresi kullanın.");
      if(withSession) throw Error("Oturum seçeneği yalnızca YouTube için kullanılabilir.");
      active={social,local:true,sources:[]};
      el("sessionChoice").hidden=true;
      el("url").value=social.url;
      el("video").hidden=el("helper").hidden=false;
      el("source").textContent=social.label;
      el("title").textContent="Video · "+social.id;
      el("origin").textContent="En yüksek kalite · Sesli";
      el("localBest").textContent="Sesli indir";
      notice("Yardımcı herkese açık videoyu kontrol eder. İlerleme yeni sekmede görünür.");
      ready();
      return;
    }
    const id=videoId(raw);
    let result;
    if (id) {
      el("url").value="https://www.youtube.com/watch?v="+id;
      notice("Oynatma başlatılmadan kaynaklar kontrol ediliyor…");
      result=await (withSession ? resolveWithSession(id,signal) : resolve(id,signal));
      result.withSession=withSession;
    } else if (withSession) throw Error("Geçerli bir YouTube video bağlantısı girin.");
    else if (link) throw Error("YouTube, X, Instagram Reels veya TikTok’taki videonun tam bağlantısını girin.");
    else {
      if(!/^https:/.test(tab?.url || "")) return notice("YouTube, X, Instagram Reels veya TikTok videosunun sekmesinde idmLite simgesine tıklayın.");
      const [snap]=await chrome.scripting.executeScript({target:{tabId:tab.id},files:["media.js"]});
      const r=snap.result;
      if (r.restricted) throw Error(r.restricted);
      const files=(r.files||[]).map(x=>({...x,url:publisher.direct(x.url,r.page)})).filter(x=>x.url);
      if (!files.length) return notice("Bu sekmede doğrudan video dosyası bulunamadı.");
      result={title:r.title||"Video",sources:files.map(f=>({...f,source:new URL(f.url).hostname,type:new URL(f.url).pathname.split(".").pop()}))};
    }
    if (signal.aborted) return;
    active=result;
    active.local=!!id && !privateTab && Number.isSafeInteger(active.best) && active.best>0;
    el("helper").hidden=!active.local;
    if(active.local) el("localBest").textContent="En yüksek kalite · "+active.best+"p · Sesli indir";
    el("video").hidden=false;
    el("title").textContent=result.title.slice(0,200);
    el("source").textContent=(id?withSession?"YouTube · Chrome oturumu":"YouTube":"Video")+" · "+(active.sources.length>1?active.sources.length+" seçenek":active.sources[0].stream?"Akış bulundu":"Dosya bulundu");
    el("quality").replaceChildren(...active.sources.map((f,i)=>new Option(describe(f),String(i))));
    updateChoice();
  } catch (e) {
    if(!signal.aborted) notice(e instanceof TypeError || e.name==="TimeoutError"?"Bağlantı kurulamadı. Yeniden deneyin.":e.message,"error");
  }
}

async function track(id) {
  clearTimeout(timer);
  try {
    const [it]=await chrome.downloads.search({id});
    if(!it || it.byExtensionId!==chrome.runtime.id) throw Error();
    job=it;
    el("transfer").hidden=false;
    el("lastJob").textContent=it.state==="complete" ? "Son dosya" : "Chrome aktarımı";
    el("item").textContent=it.filename.split(/[\\/]/).pop()||"İndiriliyor";
    const total=it.totalBytes;
    const seconds=Math.max(.001, ((it.endTime ? Date.parse(it.endTime) : Date.now())-Date.parse(it.startTime))/1000);
    const speed=it.bytesReceived/seconds;
    const done=it.state==="complete";
    const running=it.state==="in_progress";
    const pct=total>0 ? 100*it.bytesReceived/total : 0;
    if (done || total>0) el("progress").value=done?100:pct;
    else el("progress").removeAttribute("value");
    el("state").textContent=done?"İndirme tamamlandı · "+size(it.fileSize>0?it.fileSize:it.bytesReceived):
      !running?"İndirme durdu · "+(it.error==="SERVER_FORBIDDEN"?"Sunucu erişimi reddetti":it.error||"İptal edildi"):
      (it.paused?"Duraklatıldı":"İndiriliyor")+" · "+size(it.bytesReceived)+(total>0?" / "+size(total)+" · %"+fmt(pct):"");
    const eta=total>0 && speed>0 && running && !it.paused ? " · "+duration((total-it.bytesReceived)/speed)+" kaldı":"";
    el("rate").textContent=fmt(seconds)+" sn · Ort. "+size(speed)+"/sn"+eta;
    el("open").hidden=!done;
    el("stop").hidden=el("pause").hidden=!running;
    el("pause").textContent=it.paused?"Devam et":"Duraklat";
    ready();
    if(running) timer=setTimeout(()=>track(id),500);
  } catch {
    el("transfer").hidden=true;
    notice("İndirme durumunu Ctrl+J ile kontrol edin.");
  }
}
el("pause").onclick=async()=>{try{await (job.paused?chrome.downloads.resume(job.id):chrome.downloads.pause(job.id));await track(job.id);}catch{notice("Chrome bu aktarımı sürdüremiyor.","error");}};
el("stop").onclick=async()=>{await chrome.downloads.cancel(job.id);await track(job.id);};
el("open").onclick=()=>chrome.downloads.show(job.id);
el("rights").onchange=ready;
el("quality").onchange=updateChoice;
el("lookup").onsubmit=e=>{e.preventDefault();void detect(el("url").value.trim());};
el("sessionFind").onclick=e=>{
  if(e.isTrusted && !starting) void detect(el("url").value.trim(),true);
};
el("url").oninput=()=>{
  scanController?.abort();
  if(active?.social) el("sessionChoice").hidden=false;
  active=null;
  el("video").hidden=true;
  notice("Bağlantıyı kontrol etmek için Bul’a basın.");
};
el("refresh").onclick=()=>{el("url").value="";void detect();};
el("localBest").onclick=async event=>{
  if(!event.isTrusted || !active?.local || starting || !el("rights").checked) return;
  starting=true;ready();
  try {
    const request=active.social?{type:"best",url:active.social.url}:{type:"best",id:active.id};
    const started=await chrome.runtime.sendMessage(request);
    if(!started) throw Error();
  } catch {notice("Otomatik aktarım başlatılamadı. Eklentiyi yenileyin.","error");}
  finally {starting=false;ready();}
};
el("manual").onclick=async event=>{
  if(!event.isTrusted || !active?.local || active.social || starting || !el("rights").checked) return;
  starting=true;ready();
  try {
    await chrome.tabs.create({url:localPage(active.id,active.best)});
  } catch {notice("Yerel yardımcı açılamadı. yerel/indir.py dosyasını çalıştırın.","error");}
  finally {starting=false;ready();}
};
el("download").onclick=async event=>{
  const f=choice();
  if(!event.isTrusted || !f || !el("rights").checked || starting) return;
  const selection=active;
  const {signal}=scanController;
  starting=true;ready();
  try {
    if(f.audio) {
      const query=new URLSearchParams({id:selection.id,quality:f.key});
      let fragment="";
      if (selection.withSession) {
        const ticket=await chrome.runtime.sendMessage({type:"prepareSession",id:selection.id,quality:f.key});
        if(!ticket || signal.aborted) throw Error();
        fragment="#"+ticket;
      }
      await chrome.tabs.create({url:chrome.runtime.getURL("save.html?"+query+fragment)});
    } else {
      const current=selection.id?await freshChoice(selection.id,f,signal,fetch,selection.withSession):f;
      signal.throwIfAborted();
      const filename=publisher.filename(selection.title,"https://example.invalid/file."+f.type);
      const id=await chrome.downloads.download({url:current.url,filename,conflictAction:"uniquify",saveAs:false});
      notice("Aktarım Chrome’a verildi. Paneli kapatabilirsiniz.");
      await track(id);
    }
  } catch { notice("Chrome indirmeyi başlatamadı.","error"); }
  finally { starting=false;ready(); }
};
void chrome.action.setBadgeText({text:""});
void chrome.downloads.search({filenameRegex:"[\\\\/]idmLite - ",orderBy:["-startTime"],limit:8})
  .then(items=>items.find(it=>it.byExtensionId===chrome.runtime.id && it.exists && (it.state==="in_progress" || Date.now()-Date.parse(it.endTime)<3600000)))
  .then(it=>{if(it&&!job&&!starting) return track(it.id);}).catch(()=>{});
void detect();

// Report the manifest Chrome actually loaded. An unpacked folder may have
// been updated while Chrome was open. Reload only on an explicit click.
async function showVersion() {
  const running = chrome.runtime.getManifest().version;
  const label = document.querySelector("footer span");
  label.textContent = "idmLite " + running;
  try {
    const disk = await fetch(chrome.runtime.getURL("manifest.json"), {cache:"no-store"}).then(r=>r.json());
    if (!disk.version || running === disk.version) return;
    const apply = document.createElement("button");
    apply.className = "plain";
    apply.textContent = disk.version + " sürümünü uygula";
    apply.title = "Eklenti yeniden yüklenir. Etkin indirmeler bitince kullanın.";
    apply.onclick = () => chrome.runtime.reload();
    label.after(apply);
  } catch {
    // Showing the active version never requires network access.
  }
}
void showVersion();
