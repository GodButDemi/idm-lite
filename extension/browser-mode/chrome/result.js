"use strict";
const el=id=>document.getElementById(id);
const key=location.hash.slice(1);
const fmt=n=>n.toLocaleString("tr-TR",{maximumFractionDigits:2});
function render(job) {
  const done=job.state==="complete",error=job.state==="error";
  document.body.dataset.state=job.state;
  el("badge").textContent=done?"Tamamlandı":error?"İndirilemedi":"İndiriliyor";
  document.title="idmLite · "+el("badge").textContent;
  el("note").textContent=job.message;
  if(job.title) el("title").textContent=job.title;
  if(job.id) el("source").textContent=job.label+" · "+job.id+(job.height?" · "+job.height+"p":"");
  el("bar").hidden=error;
  if(done) el("bar").value=1;
  if(job.sha256 && !error) {
    el("facts").hidden=false;
    el("format").textContent=job.width+" × "+job.height+" · "+job.video.toUpperCase();
    el("audio").textContent=job.audio.toUpperCase()+(job.channels===2?" · Stereo":" · "+job.channels+" kanal");
    const seconds=Math.round(job.duration);
    el("duration").textContent=Math.floor(seconds/60)+":"+String(seconds%60).padStart(2,"0");
    el("size").textContent=fmt(job.bytes/1048576)+" MiB";
    el("timing").textContent="İndirme ve birleştirme "+fmt(job.transferSeconds)+" sn · Doğrulama dahil "+fmt(job.seconds)+" sn";
    el("hash").textContent="Biçimler "+job.formats+"\nSHA-256\n"+job.sha256;
    el("show").hidden=!done;
    el("show").onclick=()=>chrome.downloads.show(job.downloadId);
  }
  return done||error;
}

async function update() {
  let job;
  try {job=await chrome.runtime.sendMessage({type:"status",key});} catch {}
  if(!job && attempts++<4) return setTimeout(update,250);
  if(!job) return render({state:"error",message:"Aktarım durumu bulunamadı. İndirilenler’i Ctrl+J ile kontrol edin."});
  if(!render(job)) setTimeout(update,400);
}
let attempts=0;
void update();
