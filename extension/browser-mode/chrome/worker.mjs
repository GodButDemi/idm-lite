import "./badge.js";
import {publicVideo,videoId} from "./sources.mjs";
import {socialVideo} from "./social.mjs";
import {installDesktop,exchange,validId as guid} from "./desktop.mjs";
import {measurements,refreshQueue} from "./video-queue.mjs";

const jobs=new Map();
const videoNames = new Map();
installDesktop(chrome,videoNames,id=>Array.from(jobs.values()).some(job=>job.queueId===id));
const host="com.idmlite.video.portable";
const help="Chrome yardımcıya bağlanamadı. ZIP’i ayıklayın, KUR.cmd dosyasını çalıştırın ve gösterilen chrome klasörünü yükleyin.";
const validId=id=>typeof id==="string" && /^[\w-]{11}$/.test(id);
const page=path=>chrome.runtime.getURL(path);

// MV3 may suspend this worker between status requests. Save only the
// desktop job handle and display metadata in extension-only session storage.
function remember(job) {
  if (!job.queueId || !chrome.storage?.session) return;
  const {id,key,platform,queueId,tabId,minimum}=job;
  const {title,label}=job.status;
  void chrome.storage.session.set({["video:"+key]:{id,key,platform,queueId,tabId,minimum,title,label}}).catch(()=>{});
}
async function restore() {
  if (!chrome.storage?.session) return;
  const stored=await chrome.storage.session.get(null);
  for (const [name,item] of Object.entries(stored)) {
    if (!name.startsWith("video:") || !guid(item?.key) || !guid(item.queueId)) continue;
    const {id,key,platform,queueId,tabId,minimum,title,label}=item;
    jobs.set(key,{id,key,platform,queueId,tabId,minimum,
      status:{id,label,title,desktop:true,height:minimum,state:"queued",message:"Durum kontrol ediliyor…"}});
  }
}
const restored=restore().catch(()=>{});

async function show(job) {
  if (job.opening) return job.opening;
  job.opening=(async()=>{
    if (job.tabId) {
      try {
        const tab=await chrome.tabs.update(job.tabId,{active:true});
        if (tab?.windowId && chrome.windows) await chrome.windows.update(tab.windowId,{focused:true});
        return;
      } catch { delete job.tabId; }
    }
    const tab=await chrome.tabs.create({url:page("result.html#"+job.key)});
    job.tabId=tab.id;
    remember(job);
  })();
  try {await job.opening;} finally {delete job.opening;}
}

async function options(tab) {
  // A declared default popup would suppress the actual toolbar click event.
  await chrome.action.setPopup({tabId:tab.id,popup:"popup.html"});
  try { await chrome.action.openPopup({windowId:tab.windowId}); }
  finally { await chrome.action.setPopup({tabId:tab.id,popup:""}); }
}

function failure(job,message) {
  if(job.finished) return;
  videoNames.delete(job.deliveryUrl);
  delete job.deliveryUrl;
  job.finished=true;
  job.status={...job.status,state:"error",message};
  job.port?.disconnect();
  void chrome.action.setBadgeBackgroundColor({color:"#AD384B"});
  void chrome.action.setBadgeText({text:"!"});
}

async function receive(job,msg) {
  if(job.finished || job.delivering) return;
  if(msg?.state==="running" || msg?.state==="error" || msg?.type==="progress") {
    const text=String(msg.message||job.status.message||help).replace(/https?:\/\/\S+/gi,"[bağlantı]").slice(0,250);
    if(msg.state==="error") return failure(job,text);
    if(msg.type==="progress" || msg.bytes!=null) Object.assign(job.status,measurements(msg));
    job.status.message=text;
    return;
  }
  if(msg?.state!=="ready" || !Number.isInteger(msg.port) || msg.port<1024 || msg.port>65535 ||
     !/^[a-f0-9]{64}$/.test(msg.token) || !/^[a-f0-9]{64}$/.test(msg.sha256) ||
     !["mp4","webm","mkv"].includes(msg.ext) || !Number.isSafeInteger(msg.height) ||
     msg.height<(job.status.height??1) || msg.height>16384 || !msg.channels || !msg.audio || !msg.bytes) {
    return failure(job,"Yardımcıdan geçerli bir sesli dosya alınamadı.");
  }
  job.delivering=true;
  const {height,width,channels,audio,video,sha256,seconds,transferSeconds,bytes,duration,formats}=msg;
  Object.assign(job.status,{height,width,channels,audio,video,sha256,seconds,transferSeconds,
    bytes,duration,formats,message:"Doğrulandı. Chrome’a kaydediliyor…"});
  const title=String(msg.title||job.id).replace(/[<>:"/\\|?*\x00-\x1f\u202a-\u202e\u2066-\u2069]/g,"_").slice(0,100).trim();
  if(!job.status.title) job.status.title=title;
  const url="http://127.0.0.1:"+msg.port+"/"+msg.token;
  const filename="idmLite - "+title+"."+msg.ext;
  videoNames.set(url,filename);
  job.deliveryUrl=url;
  try {
    const downloadId=await chrome.downloads.download({url,filename,conflictAction:"uniquify",saveAs:false});
    job.status.downloadId=downloadId;
    job.status.state="saving";
    await updateDownload(job);
  } catch { failure(job,"Chrome dosyayı kaydedemedi. İndirilenler’i kontrol edin."); }
}

async function updateDownload(job) {
  if(job.finished || job.status.downloadId===undefined) return;
  const [item]=await chrome.downloads.search({id:job.status.downloadId});
  if(!item || item.byExtensionId!==chrome.runtime.id || item.state==="interrupted")
    return failure(job,"Chrome indirmeyi tamamlayamadı. Ctrl+J ile kontrol edin.");
  if(item.state!=="complete") return;
  if(item.fileSize!==job.status.bytes) return failure(job,"Kaydedilen dosyanın boyutu doğrulanamadı.");
  videoNames.delete(job.deliveryUrl);
  delete job.deliveryUrl;
  job.finished=true;
  job.status.state="complete";
  job.status.message="Sesli video kaydedildi";
}
chrome.downloads.onChanged.addListener(({id,state})=>{
  if(!state) return;
  for(const job of jobs.values()) if(job.status.downloadId===id) void updateDownload(job);
});

async function start(id,social) {
  if(!social && !validId(id)) return false;
  await restored;
  const platform=social?.platform??"youtube";
  const label=social?.label??"YouTube";
  for(const other of jobs.values()) if(other.platform===platform && other.id===id && !other.finished) {
    await show(other);
    return true;
  }
  const key=crypto.randomUUID();
  const job={id,key,platform,status:{id,label,state:"running",message:"En yüksek çözünürlük belirleniyor…"}};
  jobs.set(key,job);
  try {
    await show(job);
    await chrome.action.setBadgeText({text:"…"});
    let request;
    if(social) {
      // The helper checks the public post and selects the best audio/video.
      request={platform,url:social.url};
    } else {
      try {
        const selected=await publicVideo(id);
        Object.assign(job.status,selected);
        request={id,height:selected.height};
      } catch(e) {
        failure(job,e instanceof TypeError?"YouTube’a bağlanılamadı.":e.message);
        return true;
      }
    }
    const url=social?.url ?? ("https://www.youtube.com/watch?v="+id);
    const title=(job.status.title || label+" "+id).replace(/[\x00-\x1f\x7f-\x9f]/g," ");
    job.status.message="Masaüstü kuyruğuna bağlanılıyor…";
    const ack=await exchange(chrome,{type:"queueVideo",url,suggestedFilename:title,
      ...(request.height ? {height:request.height} : {})});
    if (!ack) {
      failure(job,"Kuyruktan onay alınamadı. Çift indirmemek için önce idmLite listesini kontrol edin.");
      return true;
    }
    if (ack.rejected) {
      failure(job,"Masaüstü isteği reddetti. idmLite’ı ve yardımcı kurulumunu kontrol edin.");
      return true;
    }
    if (ack.id) {
      job.queueId=ack.id;
      job.minimum=request.height;
      Object.assign(job.status,{desktop:true,state:"queued",message:"Masaüstü kuyruğuna eklendi."});
      remember(job);
      return true;
    }
    job.status.message="Yerel yardımcı başlatılıyor…";
    job.status.direct=true;
    const port=job.port=chrome.runtime.connectNative(host);
    port.onMessage.addListener(msg=>void receive(job,msg));
    port.onDisconnect.addListener(()=>{
      void chrome.runtime.lastError;
      if(!job.finished && !job.delivering) failure(job,help);
    });
    port.postMessage(request);
    return true;
  } catch { failure(job,help);return false; }
}

chrome.action.onClicked.addListener(tab=>{
  if(!tab.incognito && !chrome.extension?.inIncognitoContext) {
    const social=socialVideo(tab.url);
    const id=social?.id ?? videoId(tab.url);
    if(id) return void start(id,social);
  }
  void options(tab).catch(()=>chrome.action.setBadgeText({text:"!"}));
});

chrome.runtime.onMessage.addListener((m,sender,reply)=>{
  if(sender.id!==chrome.runtime.id || !m) return;
  if(m.type==="openDirect" && sender.frameId===0 && sender.tab?.active &&
     sender.url?.startsWith("https://www.youtube.com/watch?")) {
    options(sender.tab).then(()=>reply(true),()=>reply(false));
    return true;
  }
  if(sender.tab?.incognito || chrome.extension?.inIncognitoContext) return;
  if(m.type==="best" && sender.url===page("popup.html") && !sender.tab) {
    const social=socialVideo(m.url);
    if(m.url!==undefined ? !social || m.id!==undefined : !validId(m.id)) return;
    start(social?.id??m.id,social).then(reply,()=>reply(false));
    return true;
  }
  if (!["status","videoAction"].includes(m.type) || !guid(m.key) ||
      sender.url!==page("result.html#"+m.key) || sender.frameId!==0 || !sender.tab?.id) return;
  const report=()=>{
    const job=jobs.get(m.key);
    if (!job || sender.tab.id!==job.tabId) return reply(null);
    if (m.type==="status") {
      if (job.queueId && !job.finished) return refreshQueue(job).then(status=>{
        // A stopped MV3 worker must not restore a known failure as an active
        // transfer. Keep the handle during temporary disconnections.
        if (job.finished && ["error","cancelled"].includes(status.state))
          void chrome.storage?.session?.remove("video:"+job.key).catch(()=>{});
        reply(status);
      },()=>reply(null));
      return reply(job.status);
    }
    if (m.action==="release" && job.queueId && job.legacyMissing && !job.finished) {
      return refreshQueue(job).then(async status=>{
        // A second lookup must still confirm an online legacy host and a
        // missing row. Only forget this tab's handle. Never enqueue on a poll.
        if (!status.legacyMissing || job.finished) return reply(false);
        job.finished=true;
        job.status={...job.status,state:"error",message:"Takip sonlandırıldı. Video sekmesinde idmLite simgesine tıklayarak baştan indirebilirsiniz."};
        await chrome.storage?.session?.remove("video:"+job.key);
        reply(true);
      }).catch(()=>reply(false));
    }
    if (job.finished || job.delivering || !["pause","resume","cancel"].includes(m.action)) return reply(false);
    if (job.queueId) {
      return exchange(chrome,{type:"action",id:job.queueId,action:m.action}).then(result=>reply(!!result));
    }
    if (job.port && m.action==="cancel") {
      job.finished=true;
      job.status.state="cancelled";
      job.status.message="İndirme iptal edildi.";
      job.port.disconnect();
      void chrome.action.setBadgeText({text:""});
      return reply(true);
    }
    reply(false);
  };
  if (jobs.has(m.key)) void report();
  else void restored.then(report);
  return true;
});

chrome.tabs.onRemoved.addListener(tabId=>{
  void restored.then(()=>{
    for(const [key,job] of jobs) if(job.tabId===tabId) {
      delete job.tabId;
      if(job.finished) {
        jobs.delete(key);
        if (job.queueId) void chrome.storage?.session?.remove("video:"+key);
      } else remember(job);
    }
  });
});
