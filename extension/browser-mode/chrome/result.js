"use strict";
const el=id=>document.getElementById(id);
const key=location.hash.slice(1);
const fmt=n=>n.toLocaleString("tr-TR",{maximumFractionDigits:2});
const size=n=>n>=1073741824?fmt(n/1073741824)+" GiB":fmt(n/1048576)+" MiB";
const duration=n=>Math.floor(n/60)+":"+String(Math.floor(n%60)).padStart(2,"0");
const labels={complete:"Tamamlandı",error:"İndirilemedi",paused:"Duraklatıldı",cancelled:"İptal edildi",
  queued:"Sırada",scheduled:"Zamanlandı",probing:"Hazırlanıyor",merging:"Birleştiriliyor",
  saving:"Kaydediliyor",disconnected:"Yeniden bağlanılıyor"};
let busy=false,timer,attempts=0,revision=0;

async function issue(action) {
  if (busy || (action==="cancel" && !confirm("Video indirmesi iptal edilsin mi?"))) return;
  if (action==="release" && !confirm("Bu video son 50 kayıtta görünmüyor. Eski indirme sürüyorsa ikinci kopya oluşabilir. Önce idmLite’ta kontrol edin. Takibi sonlandırıp yeniden indirmeye izin verilsin mi?")) return;
  if (action==="pause" && !confirm("Videoyu duraklatırsanız indirilen bölüm silinir. Devam ettiğinizde video baştan indirilir. Duraklatılsın mı?")) return;
  busy=true;
  clearTimeout(timer);
  revision++;
  el("toggle").disabled=el("cancel").disabled=true;
  const ok=await chrome.runtime.sendMessage({type:"videoAction",key,action}).catch(()=>false);
  el("problem").textContent=ok?"":"İşlem uygulanamadı. İndirme durumunu kontrol edin.";
  el("problem").hidden=!!ok;
  busy=false;
  el("toggle").disabled=el("cancel").disabled=false;
  void update();
}

function render(job) {
  const done=job.state==="complete",error=job.state==="error",paused=job.state==="paused";
  const finished=done || error || job.state==="cancelled";
  document.body.dataset.state=job.state;
  el("badge").textContent=labels[job.state] || "İndiriliyor";
  document.title="idmLite · "+el("badge").textContent;
  el("note").textContent=job.message;
  if(job.title) el("title").textContent=job.title;
  if(job.id) el("source").textContent=job.label+" · "+job.id+
    (job.width && job.height ? " · "+job.width+" × "+job.height : "");
  el("bar").hidden=error || job.state==="cancelled";
  const pct=done?100:job.progress;
  if(Number.isFinite(pct)) el("bar").value=pct;
  else el("bar").removeAttribute("value");
  el("percent").textContent=Number.isFinite(pct) && !finished ? "%"+fmt(pct) : "";
  el("amount").textContent=!finished && (job.bytes || job.total) ?
    size(job.bytes||0)+(job.total?" / "+size(job.total):""):"";
  const rate=[];
  if(job.speed>0) rate.push(size(job.speed)+"/sn");
  if(job.eta>0) rate.push(duration(Math.ceil(job.eta))+" kaldı");
  el("speed").textContent=finished?"":rate.join(" · ");
  el("toggle").hidden=!job.legacyMissing && (!job.desktop || !["downloading","paused","queued","scheduled","probing"].includes(job.state));
  el("toggle").textContent=job.legacyMissing?"Yeniden indirmeye izin ver":paused?"Baştan indir":"Duraklat";
  el("toggle").onclick=()=>issue(job.legacyMissing?"release":paused?"resume":"pause");
  el("cancel").hidden=finished || (!job.direct && !job.desktop) || ["saving","disconnected"].includes(job.state);
  el("cancel").onclick=()=>issue("cancel");
  if(job.sha256 && !error) {
    el("facts").hidden=false;
    el("format").textContent=job.width+" × "+job.height+" · "+String(job.video||"").toUpperCase();
    el("audio").textContent=String(job.audio).toUpperCase()+(job.channels===2?" · Stereo":" · "+job.channels+" kanal");
    const seconds=Math.round(job.duration);
    el("duration").textContent=seconds>0?duration(seconds):"—";
    el("size").textContent=size(job.bytes);
    el("timing").textContent=(job.transferSeconds?"İndirme ve birleştirme "+fmt(job.transferSeconds)+" sn · ":"")+
      (job.seconds?"Toplam "+fmt(job.seconds)+" sn":"");
    el("hash").textContent=(job.formats?"Biçimler "+job.formats+"\n":"")+"SHA-256\n"+job.sha256;
    el("show").hidden=!done || !Number.isInteger(job.downloadId);
    el("show").onclick=()=>chrome.downloads.show(job.downloadId);
  }
  return finished;
}

async function update() {
  if (busy) return;
  const token=++revision;
  let job;
  try {job=await chrome.runtime.sendMessage({type:"status",key});} catch {}
  if(token!==revision) return;
  if(!job && attempts++<4) return timer=setTimeout(update,250);
  if(!job) return render({state:"error",message:"Aktarım durumu bulunamadı. İndirilenler’i Ctrl+J ile kontrol edin."});
  attempts=0;
  if(!render(job)) timer=setTimeout(update,job.state==="disconnected"?6000:job.desktop?(document.hidden?5000:1400):500);
}
void update();
