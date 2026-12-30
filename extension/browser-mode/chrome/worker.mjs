import "./badge.js";
import {publicVideo,videoId} from "./sources.mjs";
import {socialVideo} from "./social.mjs";
import {installDesktop} from "./desktop.mjs";

const videoNames = new Map();
installDesktop(chrome,videoNames);

const jobs=new Map();
const host="com.idmlite.video.portable";
const help="Chrome yardımcıya bağlanamadı. ZIP’i ayıklayın, KUR.cmd dosyasını çalıştırın ve gösterilen chrome klasörünü yükleyin.";
const validId=id=>typeof id==="string" && /^[\w-]{11}$/.test(id);
const page=path=>chrome.runtime.getURL(path);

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
  if(msg?.state==="running" || msg?.state==="error") {
    const text=String(msg.message||help).slice(0,250);
    if(msg.state==="error") return failure(job,text);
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
  const platform=social?.platform??"youtube";
  const label=social?.label??"YouTube";
  for(const other of jobs.values()) if(other.platform===platform && other.id===id && !other.finished) {
    if(other.tabId) await chrome.tabs.update(other.tabId,{active:true}).catch(()=>{});
    return true;
  }
  const key=crypto.randomUUID();
  const job={id,platform,status:{id,label,state:"running",message:"En yüksek çözünürlük belirleniyor…"}};
  jobs.set(key,job);
  try {
    const tab=await chrome.tabs.create({url:page("result.html#"+key)});
    job.tabId=tab.id;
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
    job.status.message="Yerel yardımcı başlatılıyor…";
    const port=job.port=chrome.runtime.connectNative(host);
    port.onMessage.addListener(msg=>void receive(job,msg));
    port.onDisconnect.addListener(()=>{
      const error=chrome.runtime.lastError?.message;
      if(!job.finished && !job.delivering) failure(job,help+(error?" "+error:""));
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
  if(m.type!=="status" || sender.url?.split("#")[0]!==page("result.html") || sender.frameId!==0) return;
  const job=jobs.get(m.key);
  if(job && sender.tab?.id===job.tabId) reply(job.status);
  else reply(null);
});

chrome.tabs.onRemoved.addListener(tabId=>{
  for(const [key,job] of jobs) if(job.tabId===tabId && job.finished) jobs.delete(key);
});
