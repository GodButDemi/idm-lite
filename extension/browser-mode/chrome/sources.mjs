// Resolve public files only. Never open a player, copy cookies, or execute scripts from a page.
const youtube = "https://www.youtube.com";
export const watch = id => youtube + "/watch?v=" + id;

export function videoId(raw) {
  try {
    const u = new URL(raw);
    if (u.protocol !== "https:" || u.port || u.username || u.password) return;
    const id = u.hostname === "youtu.be" ? u.pathname.slice(1) :
      /^(?:www\.|m\.)?youtube\.com$/.test(u.hostname) ?
        (u.pathname === "/watch" ? u.searchParams.get("v") : u.pathname.match(/^\/shorts\/([\w-]+)\/?$/)?.[1]) : null;
    if (/^[\w-]{11}$/.test(id || "")) return id;
  } catch { /* Not a watch link. */ }
}

// Parse the JSON object only, even when different script elements share one line.
export function readResponse(html) {
  const begin = /(?:var\s+)?ytInitialPlayerResponse\s*=\s*(?=\{)/.exec(html);
  if (!begin) return;
  const start = begin.index + begin[0].length;
  let quoted = false, depth = 0;
  for (let i=start; i<html.length; i++) {
    const c = html[i];
    if (quoted && c === "\\") { i++; continue; }
    if (c === '"') quoted = !quoted;
    if (quoted) continue;
    if (c === "{") depth++;
    if (c === "}" && !--depth) return JSON.parse(html.slice(start,i+1));
  }
}

async function request(id, signal, get) {
  const res = await get(watch(id), {credentials:"omit",redirect:"error",cache:"no-store",referrerPolicy:"no-referrer",
    signal:AbortSignal.any([signal,AbortSignal.timeout(15000)])});
  if (!res.ok) throw Error("YouTube izleme sayfası HTTP "+res.status+" döndürdü.");
  const html=await res.text();
  return {p:readResponse(html),version:html.match(/"INNERTUBE_CLIENT_VERSION"\s*:\s*"([0-9.]+)"/)?.[1]};
}

// Only the unmodified endpoint provided by the public watch page. Never log the URL.
export function streamingURL(raw) {
  try {
    const u=new URL(raw);
    if (u.protocol==="https:" && !u.username && !u.password && !u.port && !u.hash &&
        u.hostname.endsWith(".googlevideo.com") && u.pathname==="/videoplayback" &&
        u.searchParams.get("sabr")==="1" && !u.searchParams.has("range") && !u.searchParams.has("sq")) return u.href;
  } catch {}
}

export function mediaURL(raw) {
  try {
    const u = new URL(raw);
    if (u.protocol === "https:" && !u.username && !u.password && !u.port &&
        u.hostname.endsWith(".googlevideo.com") && u.pathname === "/videoplayback" &&
        !u.searchParams.has("range") && !u.searchParams.has("sq") && !u.searchParams.has("sabr")) return u.href;
  } catch { /* Missing, protected or unsupported format. */ }
}

function unprotected(f) {
  return !f.drmFamilies?.length && !f.licenseInfos?.length && !f.signatureCipher &&
    !f.cipher && !f.drmTrackType;
}
function clear(f) {
  return unprotected(f) && mediaURL(f.url);
}
function quality(a,b) {
  return b.height-a.height || Math.round(b.fps)-Math.round(a.fps) || b.bitrate-a.bitrate;
}
export function available(d, transport) {
  const pairs = (d.adaptiveFormats || []).filter(transport ? f=>unprotected(f) && Number.isInteger(f.itag) && f.lastModified && !f.url : clear);
  const audios = pairs.filter(f=>/^audio\/(mp4;.*mp4a|webm;.*opus)/i.test(f.mimeType) &&
      Number(f.contentLength)>0 && Number(f.approxDurationMs)>0 &&
      !f.isDrc && !f.isDubbed && !f.isAutoDubbed && !f.isDescriptive && (!f.audioTrack || f.audioTrack.audioIsDefault))
    .sort((a,b)=>b.bitrate-a.bitrate);
  const rows = [];
  function add(f, audio) {
    const size = Number(f.contentLength)||0;
    const seconds = Number(f.approxDurationMs)/1000;
    if (!f.height || !f.width || !/^video\/(mp4|webm);/i.test(f.mimeType)) return;
    if (audio && (!size || !(seconds>0) || !(Number(audio.contentLength)>0) ||
        Math.abs(seconds - Number(audio.approxDurationMs)/1000) > .2)) return;
    rows.push({source:"YouTube",url:mediaURL(f.url),key:transport ? "stream-"+f.itag+"-"+audio.itag : audio ? "pair-"+f.itag+"-"+audio.itag : "file-"+f.itag,
      width:f.width,height:f.height,fps:f.fps || 0,bitrate:f.bitrate||0,seconds,
      type:f.mimeType.includes("webm")?"webm":"mp4",size,
      stream:transport && {video:f,audio,endpoint:transport.endpoint,config:transport.config,version:transport.version},
      audio:audio && {url:mediaURL(audio.url),size:Number(audio.contentLength)}});
  }
  if (!transport) for (const f of d.formats||[]) {
    if (clear(f) && (f.audioChannels || f.audioQuality || /mp4a|opus/i.test(f.mimeType))) add(f);
  }
  for (const f of pairs) {
    if (!/^video\/(webm;.*(?:vp09|vp9|av01)|mp4;.*(?:avc1|vp09|av01))/i.test(f.mimeType)) continue;
    const a = audios.find(a=>Math.abs(Number(a.approxDurationMs)-Number(f.approxDurationMs))<=200 && a.mimeType.split(";")[0].split("/")[1]===f.mimeType.split(";")[0].split("/")[1]);
    if (a) add(f,a);
  }
  return rows.sort(quality);
}

export async function resolve(id,signal=new AbortController().signal,get=fetch) {
  if (!/^[\w-]{11}$/.test(id)) throw Error("Geçersiz video bağlantısı.");
  const {p,version} = await request(id,signal,get);
  const v = p?.videoDetails;
  const m = p?.microformat?.playerMicroformatRenderer;
  const d = p?.streamingData;
  if (!v || v.videoId!==id || p.playabilityStatus?.status!=="OK" || v.isPrivate || v.isUnpluggedCorpus ||
     !m || m.isUnlisted || !d || d.licenseInfos?.length)
    throw Error("Herkese açık ve korumasız bir video doğrulanamadı.");
  if (v.isLive || v.isLiveContent || m.liveBroadcastDetails) throw Error("Canlı yayın desteklenmiyor.");
  const formats = [...(d.adaptiveFormats||[]),...(d.formats||[])];
  const exact = Math.max(0,...formats.map(f=>Number(f.approxDurationMs)||0))/1000;
  const sources=available(d);
  const endpoint=streamingURL(d.serverAbrStreamingUrl);
  const config=p.playerConfig?.mediaCommonConfig?.mediaUstreamerRequestConfig?.videoPlaybackUstreamerConfig;
  if (version && endpoint && config && typeof config==="string") {
    const dynamic=available(d,{version,endpoint,config});
    sources.push(...dynamic);
  }
  if(!sources.length) throw Error("YouTube, doğrudan aktarılabilecek sesli bir kaynak sunmadı.");
  const best=Math.max(0,...formats.map(f=>f.height||0));
  return {id,title:v.title,seconds:exact || Number(v.lengthSeconds),sources:sources.sort(quality),best};
}

// A signed URL may have expired while the popup was open. Resolve at most once,
// for the identical format, and never retry a valid URL that was denied.
export function stale(f, now = Date.now()) {
  const urls=f.stream?[f.stream.endpoint]:[f.url,f.audio?.url].filter(Boolean);
  return urls.some(url=>{
    const seconds=new URL(url).searchParams.get("expire");
    return !!seconds && /^\d+$/.test(seconds) && Number(seconds)*1000<=now+10000;
  });
}
export async function freshChoice(id,f,signal,get=fetch) {
  if(!stale(f)) return f;
  const job=await resolve(id,signal,get);
  const replacement=job.sources.find(candidate=>candidate.key===f.key && candidate.width===f.width &&
    candidate.height===f.height && candidate.type===f.type && candidate.fps===f.fps);
  if(!replacement || stale(replacement)) throw Error("Bağlantının süresi doldu. Video seçeneklerini yenileyin.");
  return replacement;
}
