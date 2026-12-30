// Only browser-originated download events can request a desktop handoff.
const HOST = "com.idmlite.files.portable";
const VERSION = 2;
const MAX_FRAME = 8192;
const TIMEOUT = 7500;
const states = new Set(["queued", "probing", "scheduled", "downloading", "merging",
  "paused", "completed", "failed", "cancelled"]);

export const defaultExtensions = Object.freeze([
  "7z", "avi", "apk", "bz2", "csv", "doc", "docx", "epub", "flac", "gz", "m4a",
  "mkv", "mov", "mp3", "mp4", "ogg", "pdf", "ppt", "pptx", "rar", "tar", "tgz",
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

export function validId(id) {
  return typeof id === "string" && id !== "00000000-0000-0000-0000-000000000000" &&
    /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id);
}

function cleanItems(downloads, knownVideo) {
  if (!Array.isArray(downloads)) return [];
  return downloads.filter(row => validId(row?.id) && states.has(row.state) &&
    typeof row.filename === "string").slice(0, 5).map(row => ({
    id: row.id, state: row.state, filename: row.filename.split(/[\\/]/).pop().slice(0, 512),
    ...(row.isVideo === true || knownVideo(row.id) ? {isVideo:true} : {}),
    progress: Number.isFinite(row.progress) ? Math.min(100, Math.max(0, row.progress)) : 0,
    speed: Number.isFinite(row.speed) && row.speed > 0 ? row.speed : 0,
    totalBytes: Number.isSafeInteger(row.totalBytes) && row.totalBytes >= 0 ? row.totalBytes : null
  }));
}

// One short-lived port per operation. A passive ping/list must not open the app.
// A video preflight uses the same port as the eventual queue request.
// No URL is sent until the desktop bridge answers its passive ping.
export function exchange(api, payload) {
  return new Promise(resolve => {
    let port, requestId, type, timeout, settled = false;
    const queue = payload.type === "queueVideo";
    function finish(result) {
      if (settled) return;
      settled = true;
      clearTimeout(timeout);
      try { port?.disconnect(); } catch { /* already disconnected */ }
      // Before the handoff, even a blocked or unresponsive bridge is safe
      // to skip. Once submitted, a missing ACK must not start a second job.
      resolve(queue && type === "ping" ? {unavailable:true} : result);
    }
    function send(fields) {
      type = fields.type;
      clearTimeout(timeout);
      timeout = setTimeout(() => finish(null), type === "queueVideo" ? 15000 : TIMEOUT);
      requestId = crypto.randomUUID();
      const message = {...fields, protocolVersion: VERSION, requestId};
      if (wireSize(message) > MAX_FRAME) return finish(null);
      try {
        if (!port) {
          port = api.runtime.connectNative(HOST);
          port.onDisconnect.addListener(() => {
            void api.runtime.lastError;
            finish(null);
          });
          port.onMessage.addListener(reply => {
            if (settled || reply?.requestId !== requestId) return;
            if (reply.protocolVersion !== VERSION) return finish(null);
            if (queue) {
              if (type === "ping") return reply.ok === true ? send(payload) : finish(null);
              if (reply.ok === false && reply.error === "unsupported" && reply.id == null)
                return finish({unavailable:true});
              if (reply.ok === false) return finish({rejected:true});
              return finish(reply.ok === true && reply.appRunning === true && validId(reply.id)
                ? {id:reply.id} : null);
            }
            if (reply.ok !== true) return finish(null);
            if (type === "ping" && reply.appRunning === true) return send({type:"list"});
            finish(reply);
          });
        }
        port.postMessage(message);
      } catch { finish(null); }
    }
    send(queue ? {type:"ping"} : payload);
  });
}

const wireSize = frame => new TextEncoder().encode(JSON.stringify(frame)).length;

// Use one read-only host process across active video tabs. Each list request
// has its own deadline and correlation ID. Close the port after polling stops.
export function createListReader(api) {
  let port, request, timer, legacy = false;
  function close() {
    clearTimeout(timer);
    const old = port;
    port = null;
    request?.resolve(null);
    request = null;
    try { old?.disconnect(); } catch { /* already disconnected */ }
  }
  function connect() {
    const active = port = api.runtime.connectNative(HOST);
    active.onDisconnect.addListener(() => {
      void api.runtime.lastError;
      if (active === port) close();
    });
    active.onMessage.addListener(reply => {
      if (active !== port || !request || reply?.requestId !== request.id) return;
      // The 0.13.1 v2 bridge explicitly rejects list-by-ID. Downgrade this
      // reader once on a correlated rejection, never on silence or timeout.
      if (reply.protocolVersion === VERSION && reply.ok === false && request.target && !legacy) {
        legacy = true;
        const pending = request;
        request = null;
        pending.resolve(read());
        return;
      }
      if (reply.protocolVersion !== VERSION || reply.ok !== true) return close();
      clearTimeout(timer);
      request.resolve(legacy ? {...reply,legacyList:true} : reply);
      request = null;
      timer = setTimeout(close, 8500);
      timer.unref?.();
    });
  }
  function read(target) {
    if (target !== undefined && !validId(target)) return Promise.resolve(null);
    if (legacy) target = undefined;
    // Only merge identical requests. A different video needs its own lookup.
    if (request) return request.target === target ? request.promise : request.promise.then(() => read(target));
    clearTimeout(timer);
    const id = crypto.randomUUID();
    let resolve;
    const promise = new Promise(done => { resolve=done; });
    request = {id,target,promise,resolve};
    try {
      if (!port) connect();
      timer = setTimeout(close,TIMEOUT);
      port.postMessage({type:"list",protocolVersion:VERSION,requestId:id,...(target ? {id:target} : {})});
    } catch { close(); }
    return promise;
  }
  return read;
}

// Never request wildcard site access at runtime. The user opts in separately
// for each HTTPS origin, even if Chrome has already granted host access.
export function sitePermission(origin) {
  const site = webAddress(origin);
  if (!site || site.protocol !== "https:" || site.origin !== origin || site.port ||
      site.hostname.includes("*")) return null;
  return {permissions:["cookies"],origins:[origin+"/*"]};
}

export async function fileSession(api, fields, allowed) {
  const source = webAddress(fields.url), target = webAddress(fields.finalUrl);
  if (!target || source?.origin !== target.origin || !Array.isArray(allowed) ||
      !allowed.includes(target.origin)) return {};
  const permission = sitePermission(target.origin);
  if (!permission) return {};
  try {
    if (!await api.permissions.contains(permission)) return {};
    const cookies = await api.cookies.getAll({url:target.href});
    if (!cookies?.length) return {};
    // Drop complete, shortest-lived cookies first. Keep Chrome's path order
    // for the surviving entries (several cookies may have the same name).
    const parts = cookies.map(c => c.name + "=" + c.value);
    const frame = {...fields, protocolVersion:VERSION, requestId:crypto.randomUUID()};
    function fits(cookieHeader, truncated) {
      return cookieHeader.length <= 8000 && wireSize({...frame,cookieHeader,
        ...(truncated ? {cookieTruncated:true} : {})}) <= MAX_FRAME;
    }
    const header = parts.join("; ");
    if (!/[\x00-\x1f\x7f]/.test(header) && fits(header, false)) return {cookieHeader:header};
    const order = cookies.map((c,index) => ({index,expires:c.expirationDate ?? Infinity}))
      .sort((a,b) => b.expires - a.expires);
    const keep = new Set();
    let remaining = MAX_FRAME - wireSize({...frame,cookieTruncated:true,cookieHeader:""});
    for (const {index} of order) {
      const part = parts[index];
      if (/[\x00-\x1f\x7f]/.test(part)) continue;
      const bytes = wireSize(part) - 2 + (keep.size ? 2 : 0);
      if (bytes > remaining) break;
      remaining -= bytes;
      keep.add(index);
    }
    const cookieHeader = parts.filter((_,i) => keep.has(i)).join("; ");
    return {cookieHeader:fits(cookieHeader,true) ? cookieHeader : "", cookieTruncated:true};
  } catch {
    return {}; // No values, URLs or API errors in logs.
  }
}

export function installDesktop(api, videoNames = new Map(), knownVideo = () => false) {
  const recent = new Map();

  function submit(fields, allowed) {
    const key = JSON.stringify([fields.url, fields.finalUrl, fields.suggestedFilename]);
    if (recent.has(key)) return recent.get(key);
    const pending = fileSession(api, fields, allowed)
      .then(session => exchange(api, {...fields,...session}))
      .then(reply => reply?.appRunning === true);
    recent.set(key, pending);
    function forget() {
      if (recent.get(key) === pending) recent.delete(key);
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
    const settings = await api.storage.local.get({enabled:true, excluded:[], extensions:defaultExtensions, sessionOrigins:[]});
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
    }, settings.sessionOrigins);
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
        items: cleanItems(response?.downloads,knownVideo)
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
