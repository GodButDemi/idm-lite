import {videoId} from "./sources.mjs";
import {socialVideo} from "./social.mjs";

function cleanTitle(text, fallback) {
  return String(text || "").replace(/[\x00-\x1f\x7f\u202a-\u202e\u2066-\u2069]/g, " ")
    .replace(/\s+/g, " ").trim().slice(0, 180) || fallback;
}

export function mediaDetails(item) {
  const fields = [item.kind === "audio" ? "Ses" : "Video"];
  if (item.service) fields.push(item.service);
  if (item.type) fields.push(item.type.toUpperCase());
  if (item.kind === "video" && item.height > 0) {
    fields.push(item.width > 0 ? item.width + " × " + item.height : item.height + "p");
  }
  if (Number.isFinite(item.seconds) && item.seconds >= 1) {
    const s = Math.floor(item.seconds), mins = Math.floor(s/60);
    const pad = v => String(v).padStart(2, "0");
    fields.push((mins >= 60 ? Math.floor(mins/60) + ":" + pad(mins%60) : mins) + ":" + pad(s%60));
  }
  return fields.join(" · ");
}

// Keep media URLs in popup memory only. No requests to the site while scanning.
export function collectMedia(tab, frames) {
  const items = new Map();
  function post(id, title, social) {
    const service = social?.label || "YouTube";
    const key = service + "/" + id;
    if (!items.has(key)) items.set(key, {key,kind:"video",service,
      title:cleanTitle(title,service + " videosu"),
      request:social ? {type:"best",url:social.url} : {type:"best",id}});
  }
  if (!tab.incognito) {
    const social = socialVideo(tab.url);
    const id = social?.id || videoId(tab.url);
    if (id) {
      post(id,tab.title,social);
      return [...items.values()];
    }
  }
  for (const {result} of frames) {
    if (!tab.incognito) {
      for (const embed of result?.embeds || []) {
        if (/^[\w-]{11}$/.test(embed.id)) post(embed.id,embed.title);
      }
    }
    for (const file of result?.files || []) {
      // The isolated scanner validated the source and media type. Never issue a
      // download for a page-provided filename or a non-web URL.
      if (!["audio","video"].includes(file.kind) || !/^[a-z0-9]{2,4}$/.test(file.type)) continue;
      let url;
      try { url = new URL(file.url); } catch { continue; }
      if (!["https:","http:"].includes(url.protocol) || url.username || url.password) continue;
      url.hash = "";
      const key = url.href;
      if (items.has(key)) continue;
      items.set(key, {key,kind:file.kind,type:file.type,width:file.width,height:file.height,
        seconds:file.seconds,url:key,title:cleanTitle(file.title,file.kind==="audio" ? "Ses" : "Video")});
    }
  }
  return [...items.values()];
}

export async function scanTab(api) {
  const [tab] = await api.tabs.query({active:true,currentWindow:true});
  if (!tab?.id || !/^https?:\/\//i.test(tab.url || "")) return {items:[],unavailable:true};
  const page = {...tab, incognito:!!(tab.incognito || api.extension?.inIncognitoContext)};
  const known = collectMedia(page,[]);
  if (known.length) return {items:known};
  const run = allFrames => api.scripting.executeScript({
    target:{tabId:tab.id,allFrames},files:["media.js"]
  });
  // Some browsers reject the entire injection if one embedded frame is off-site.
  const frames = await run(true).catch(() => run(false));
  return {items:collectMedia(page,frames)};
}

export async function downloadItem(api, item, filename) {
  if (item.request) {
    if (!await api.runtime.sendMessage(item.request)) throw Error("Video aktarılamadı.");
    return {queued:true};
  }
  const id = await api.downloads.download({
    url:item.url,filename:filename(item.title,item.type),
    conflictAction:"uniquify",saveAs:false
  });
  if (!Number.isInteger(id)) throw Error("İndirme başlatılamadı.");
  return {id};
}
