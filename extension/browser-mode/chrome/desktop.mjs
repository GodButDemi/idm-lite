// Only browser-originated download events can request a desktop handoff.
const HOST = "com.idmlite.files.portable";
const VERSION = 2;
const MAX_FRAME = 8192;
const TIMEOUT = 7500;
const states = new Set(["queued", "probing", "scheduled", "downloading", "merging",
  "paused", "completed", "failed", "cancelled"]);

export const defaultExtensions = Object.freeze([
  "7z", "avi", "apk", "bz2", "csv", "doc", "docx", "epub", "exe", "flac", "gz", "iso", "m4a",
  "mkv", "mov", "mp3", "mp4", "msi", "msix", "ogg", "pdf", "ppt", "pptx", "rar", "tar", "tgz",
  "wav", "webm", "wmv", "xls", "xlsx", "xz", "zip"
]);

export function parseExtensions(text) {
  if (typeof text !== "string") return null;
  const list = [...new Set(text.split(/[\s,;]+/).filter(Boolean)
    .map(part => part.toLowerCase().replace(/^\*?\./, "")))];
  return list.length && list.length <= 128 &&
    list.every(ext => /^[a-z0-9][a-z0-9_-]{0,15}(?:\.[a-z0-9][a-z0-9_-]{0,15}){0,2}$/.test(ext))
    ? list : null;
}

function webAddress(raw) {
  try {
    const url = new URL(raw);
    if (!["http:", "https:"].includes(url.protocol) || url.username || url.password) return null;
    url.hash = "";
    return url;
  } catch {
    return null;
  }
}

function localDelivery(url) {
  // Some browsers omit byExtensionId during onDeterminingFilename.
  return url.hostname === "127.0.0.1" && /^\/[a-f0-9]{64}$/i.test(url.pathname);
}

function validId(id) {
  return typeof id === "string" && id !== "00000000-0000-0000-0000-000000000000" &&
    /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id);
}

function cleanItems(downloads) {
  if (!Array.isArray(downloads)) return [];
  return downloads.filter(row => validId(row?.id) && states.has(row.state) &&
    typeof row.filename === "string").slice(0, 5).map(row => ({
    id: row.id, state: row.state, filename: row.filename.split(/[\\/]/).pop().slice(0, 512),
    progress: Number.isFinite(row.progress) ? Math.min(100, Math.max(0, row.progress)) : 0,
    speed: Number.isFinite(row.speed) && row.speed > 0 ? row.speed : 0,
    totalBytes: Number.isSafeInteger(row.totalBytes) && row.totalBytes >= 0 ? row.totalBytes : null
  }));
}

// One short-lived port per operation. A passive ping/list must not open the app.
// The status operation can issue one list request on its original ping port.
function exchange(api, payload) {
  return new Promise(resolve => {
    let port, requestId, type, settled = false;
    const timeout = setTimeout(() => finish(null), TIMEOUT);
    function finish(result) {
      if (settled) return;
      settled = true;
      clearTimeout(timeout);
      try { port?.disconnect(); } catch { /* already disconnected */ }
      resolve(result);
    }
    function send(fields) {
      type = fields.type;
      requestId = crypto.randomUUID();
      const message = {...fields, protocolVersion: VERSION, requestId};
      if (new TextEncoder().encode(JSON.stringify(message)).length > MAX_FRAME) return finish(null);
      try {
        if (!port) {
          port = api.runtime.connectNative(HOST);
          port.onDisconnect.addListener(() => { void api.runtime.lastError; finish(null); });
          port.onMessage.addListener(reply => {
            if (settled || reply?.requestId !== requestId) return;
            if (reply.protocolVersion !== VERSION || reply.ok !== true) return finish(null);
            if (type === "ping" && reply.appRunning === true) return send({type:"list"});
            finish(reply);
          });
        }
        port.postMessage(message);
      } catch { finish(null); }
    }
    send(payload);
  });
}

export function installDesktop(api, videoNames = new Map()) {
  const recent = new Map();

  function submit(fields) {
    const keys = [fields.url, fields.finalUrl];
    for (const key of keys) {
      const previous = recent.get(key);
      if (previous) return previous;
    }
    const pending = exchange(api, fields).then(reply => reply?.appRunning === true);
    for (const key of keys) recent.set(key, pending);
    function forget() {
      for (const key of keys) if (recent.get(key) === pending) recent.delete(key);
    }
    pending.then(ok => { if (ok) setTimeout(forget, 2000); else forget(); });
    return pending;
  }

  async function capture(item) {
    if (item.byExtensionId || item.incognito || item.paused ||
        (item.state && item.state !== "in_progress")) return;
    const source = webAddress(item.url), target = webAddress(item.finalUrl || item.url);
    if (!source || !target || localDelivery(source) || localDelivery(target)) return;
    const referrer = webAddress(item.referrer);
    const settings = await api.storage.local.get({enabled:true, excluded:[], extensions:defaultExtensions});
    if (!settings.enabled || !Array.isArray(settings.excluded) || !Array.isArray(settings.extensions)) return;
    if ([source,target,referrer].some(url => url && settings.excluded.some(domain =>
        url.hostname === domain || url.hostname.endsWith("." + domain)))) return;
    const name = (item.filename || "").split(/[\\/]/).pop();
    const leaf = (name || decodeURIComponent(target.pathname.split("/").pop())).toLowerCase();
    if (!settings.extensions.some(ext => leaf.endsWith("." + ext))) return;
    const accepted = await submit({
      type:"addDownload", url:source.href, finalUrl:target.href, referrer:referrer?.href || "",
      suggestedFilename:name.slice(0,512), cookieHeader:"", userAgent:navigator.userAgent.slice(0,1024),
      contentType:(item.mime || "").slice(0,256),
      totalBytes:Number.isSafeInteger(item.totalBytes) && item.totalBytes >= 0 ? item.totalBytes : -1
    });
    if (accepted) await api.downloads.cancel(item.id);
  }

  api.downloads.onDeterminingFilename?.addListener((item, suggest) => {
    // Chrome gives this listener precedence over downloads.download({filename}).
    // Only a one-use URL from an active conversion can claim a video name.
    const filename = videoNames.get(item.url);
    if (filename && (!item.byExtensionId || item.byExtensionId === api.runtime.id)) {
      suggest({filename, conflictAction:"uniquify"});
      return;
    }
    // On any refused or failed handoff, Chrome retains ownership of the download.
    capture(item).catch(() => {}).finally(() => suggest());
    return true;
  });

  api.runtime.onMessage.addListener((message, sender, reply) => {
    if (sender.id !== api.runtime.id || sender.tab || api.extension?.inIncognitoContext ||
        sender.url !== api.runtime.getURL("popup.html")) return;
    if (message?.type === "desktopStatus") {
      exchange(api, {type:"ping"}).then(response => reply({
        connected: !!response, appRunning: response?.appRunning === true,
        items: cleanItems(response?.downloads)
      }));
      return true;
    }
    if (message?.type === "desktopAction") {
      if (!validId(message.id) || !["pause","resume","cancel"].includes(message.action)) {
        reply(false);
        return;
      }
      exchange(api, {type:"action",id:message.id,action:message.action}).then(response => reply(!!response));
      return true;
    }
  });
}
