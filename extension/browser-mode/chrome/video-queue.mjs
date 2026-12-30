import {createListReader} from "./desktop.mjs";

const labels = {
  queued:"Masaüstünde sırada", probing:"Görüntü ve ses kaynakları aranıyor",
  scheduled:"Başlangıç saati bekleniyor", downloading:"Görüntü ve ses indiriliyor",
  merging:"Ses ve görüntü birleştiriliyor", paused:"Duraklatıldı. Video baştan indirilecek.",
  completed:"Sesli video kaydedildi. Dosyanızı idmLite’ta açabilirsiniz.",
  cancelled:"İndirme iptal edildi", failed:"Video indirilemedi. idmLite’ı kontrol edin."
};
const positive = n => Number.isFinite(n) && n > 0 ? n : 0;

export function measurements(frame) {
  const bytes = positive(frame.bytes), total = positive(frame.total), speed = positive(frame.speed);
  const progress = Number.isFinite(frame.progress) ? frame.progress : total ? 100 * bytes / total : null;
  const eta = positive(frame.eta) || (speed && total > bytes ? (total - bytes) / speed : 0);
  return {bytes,total,speed,eta,progress:progress == null ? null : Math.max(0,Math.min(100,progress))};
}

export function rowStatus(row, minimum) {
  if (!Object.hasOwn(labels,row.state)) return null;
  const done = row.state === "completed";
  const state = done ? "complete" : row.state === "failed" ? "error" : row.state;
  const status = {state, message:labels[row.state],
    ...measurements({bytes:row.downloadedBytes??(done?row.totalBytes:0),total:row.totalBytes,
      speed:row.state==="downloading"?row.speed:0,progress:row.progress,
      eta:row.state==="downloading"?row.etaSeconds:0})};
  if (row.error && ["failed","paused"].includes(row.state))
    status.message = String(row.error).replace(/https?:\/\/\S+/gi,"[bağlantı]").slice(0,250);
  if (!done) return status;
  const {height,width,audio,video,channels,duration,sha256} = row;
  if (!(height >= minimum && width > 0 && audio && video && channels > 0 && status.bytes > 0 &&
        /^[a-f0-9]{64}$/i.test(sha256)))
    return {state:"error", message:"İndirme bitti ancak kalite ve ses bilgileri doğrulanamadı. Dosyayı idmLite’ta kontrol edin."};
  return {...status,height,width,audio,video,channels,duration,sha256,progress:100,seconds:row.elapsedSeconds,
    title:String(row.filename || "").split(/[\\/]/).pop().slice(0,512)};
}

// Share one read across jobs and overlapping refreshes. A failed status check
// must never create a second job in the fallback host.
let read;
export async function refreshQueue(job) {
  if (job.finished || !job.queueId) return job.status;
  read ??= createListReader(chrome);
  const reply = await read(job.queueId);
  // An ID-scoped empty list is authoritative. Missing replies and temporary
  // disconnects must retain the job to avoid submitting duplicates.
  if (reply?.appRunning === true && !reply.legacyList && Array.isArray(reply.downloads) && !reply.downloads.length) {
    job.finished = true;
    job.status = {...job.status,state:"error",speed:0,eta:0,
      message:"Bu kayıt artık listede yok. Yeniden indirmek için video sekmesinde idmLite simgesine tıklayın."};
    void chrome.action.setBadgeText({text:""});
    return job.status;
  }
  const row = Array.isArray(reply?.downloads) && reply.downloads.find(item => item?.id === job.queueId);
  job.legacyMissing = !!(reply?.legacyList && reply.appRunning === true && Array.isArray(reply.downloads) && !row);
  const status = row && rowStatus(row,job.minimum || 1);
  if (!status) {
    return {...job.status, state:"disconnected",legacyMissing:job.legacyMissing,speed:0,eta:0,message:reply?.appRunning
      ? "Kayıt son indirmelerde bulunamadı. idmLite geçmişini kontrol edin."
      : "Masaüstüne ulaşılamıyor. idmLite’ı açın. Bağlantı yeniden denenecek."};
  }
  Object.assign(job.status,status);
  job.finished = ["complete","error","cancelled"].includes(status.state);
  if (job.finished) {
    void chrome.action.setBadgeBackgroundColor({color:status.state==="complete" ? "#1C755B" : "#AD384B"});
    void chrome.action.setBadgeText({text:status.state==="complete" ? "✓" : "!"});
  }
  return job.status;
}
