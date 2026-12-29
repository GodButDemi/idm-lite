"use strict";

if (typeof importScripts === "function") importScripts("formats.js");
const api = globalThis.browser ?? chrome;
const hostName = "com.idmlite.bridge";
const protocolVersion = 2;
const defaults = { enabled: true, hover: true, excluded: [], extensions: formats.defaults, cookieOrigins: [] };
const COOKIE_LIMIT = 8000;
const MESSAGE_LIMIT = 8192;
const encoder = new TextEncoder();
const wireBytes = value => encoder.encode(JSON.stringify(value)).length;
function validId(id) {
  return typeof id === "string" && id !== "00000000-0000-0000-0000-000000000000" &&
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id);
}
const states = new Set(["queued", "probing", "scheduled", "downloading", "merging", "paused", "completed", "failed", "cancelled"]);
const warningId = "idmlite-needs-setup";
const pending = new Map();
const recent = new Map();
let port, retryTimer, heartbeat;
let sequence = 0, failures = 0, warning = null;
let status = { connected: false, appRunning: false };

function address(value) {
  try {
    const url = new URL(value);
    if (["http:", "https:"].includes(url.protocol) && !url.username && !url.password) {
      url.hash = ""; // A fragment belongs to the page and is never part of an HTTP request.
      return url;
    }
  } catch { /* Not a URL that the desktop app can download. */ }
}

function blocked(settings, ...urls) {
  return !settings.enabled || urls.some(url => {
    const domain = address(url)?.hostname;
    return domain && settings.excluded.some(site => domain === site || domain.endsWith("." + site));
  });
}

function notify(id, message) {
  api.notifications.create(id, {
    type: "basic", title: "idmLite", message, iconUrl: api.runtime.getURL("icon128.png")
  }).catch(() => {});
}

function warnOnce() {
  if (warning) return;
  warning = status.connected ? "handoff" : "host";
  notify(warningId, warning === "host"
    ? "Yerel bağlantı başlatılamadı. Önce uygulamada Eklenti kurulumu’nu aç. Kurulum için buraya tıkla."
    : "İndirme idmLite’a aktarılamadı. Eklenti kurulumunu kontrol etmek için tıkla.");
}

function updateStatus(connected, appRunning) {
  status = { connected, appRunning };
  api.action.setTitle({ title: "idmLite · " + (!connected ? "Bağlantı yok" :
    appRunning ? "Bağlı" : "İndirme aktarılınca uygulama açılacak") });
  if (connected && failures >= 3) {
    api.action.setIcon({ path: api.runtime.getManifest().icons });
  }
  if (connected) {
    failures = 0;
    if (warning && (appRunning || warning === "host")) {
      warning = null;
      api.notifications.clear(warningId).catch(() => {});
    }
  } else if (++failures === 3) {
    // Chromium workers have no document. ImageData also works in Firefox event pages.
    const canvas = new OffscreenCanvas(32, 32);
    const ctx = canvas.getContext("2d");
    ctx.fillStyle = "#dc3545";
    ctx.beginPath();
    ctx.arc(16, 16, 15, 0, 2 * Math.PI);
    ctx.fill();
    ctx.fillStyle = "white";
    ctx.fillRect(14, 7, 4, 12);
    ctx.fillRect(14, 22, 4, 4);
    api.action.setIcon({ imageData: ctx.getImageData(0, 0, 32, 32) });
  }
}

function disconnected(oldPort) {
  if (port !== oldPort) return;
  port = undefined;
  clearTimeout(heartbeat);
  for (const request of pending.values()) request.finish(false);
  pending.clear();
  updateStatus(false, false);
  warnOnce();
  clearTimeout(retryTimer);
  retryTimer = setTimeout(connect, 3000);
}

function connect() {
  if (port) return;
  clearTimeout(retryTimer);
  try {
    const current = api.runtime.connectNative(hostName);
    port = current;
    current.onDisconnect.addListener(() => {
      void api.runtime.lastError;
      disconnected(current);
    });
    current.onMessage.addListener(reply => {
      const request = pending.get(reply?.requestId);
      if (current !== port || !request) return;
      pending.delete(reply.requestId);
      const ok = reply.protocolVersion === protocolVersion && reply.ok === true;
      request.finish(ok && request.type === "list" ? reply : ok);
      if (ok) updateStatus(true, reply.appRunning === true);
      else if (request.type === "ping") {
        disconnected(current);
        current.disconnect();
      }
    });
    async function ping() {
      await sendNative({ type: "ping" });
      if (current === port) heartbeat = setTimeout(ping, 5000);
    }
    void ping();
  } catch {
    disconnected(port);
  }
}

async function sendNative(payload, cookieSource) {
  const current = port;
  if (!current) return false;
  const requestId = String(++sequence);
  const message = { ...payload, protocolVersion, requestId };
  if (wireBytes(message) > MESSAGE_LIMIT) return false;
  if (cookieSource) {
    const result = await buildCookieHeader(message.finalUrl, message, cookieSource.storeId);
    if (current !== port) return false;
    if (result.header || result.truncated) {
      message.cookieHeader = result.header;
      message.cookieTruncated = result.truncated;
    }
  }
  if (wireBytes(message) > MESSAGE_LIMIT) return false;
  return new Promise(resolve => {
    const timer = setTimeout(() => {
      // Ignore all stale responses on timeout, including a possible late success.
      disconnected(current);
      current.disconnect();
    }, 8000);
    pending.set(requestId, {
      type: payload.type, finish(ok) { clearTimeout(timer); resolve(ok); }
    });
    try { current.postMessage(message); }
    catch { disconnected(current); }
  });
}

async function openSetup() {
  connect();
  if (!await sendNative({ type: "ping", openSetup: true })) {
    await api.tabs.create({ url: api.runtime.getURL("setup.html?open=1") });
  }
}

api.notifications.onClicked.addListener(id => {
  if (id === warningId) void openSetup();
});

// Keep only a display name and hostname. Signed URLs and referrers stay in memory.
let historyWrite = Promise.resolve();
function remember(name, hostname) {
  historyWrite = historyWrite.then(async () => {
    const { history } = await api.storage.local.get({ history: [] });
    await api.storage.local.set({ history: [{ name, hostname }, ...history].slice(0, 5) });
  }).catch(() => {});
}

function submit(item, video = false, cookieSource) {
  const url = address(item.url);
  const target = address(item.finalUrl || item.url);
  if (!target || !url) return Promise.resolve(false);
  // The same URL can redirect to a different short-lived link on every click.
  const prefix = video ? "video:" : "";
  const previous = recent.get(prefix + url.href) || recent.get(prefix + target.href);
  if (previous) return previous;
  function forget() {
    recent.delete(prefix + url.href);
    recent.delete(prefix + target.href);
  }
  const filename = video ?
    String(item.filename || "Video").replace(/[\u0000-\u001f\u007f\u202a-\u202e\u2066-\u2069]/g, " ").trim().slice(0, 220) :
    (item.filename || "").split(/[\\/]/).pop().slice(0, 512);
  connect();
  const task = (video ? sendNative({
    type: "addDownload", video: true, url: url.href, finalUrl: target.href, suggestedFilename: filename
  }) : requestDownload(item, url, target, filename, cookieSource)).catch(() => false).then(ok => {
    if (ok) {
      remember(filename || target.pathname.split("/").pop() || "İndirme", target.hostname);
      setTimeout(forget, 2000);
    } else {
      forget();
      warnOnce();
    }
    return ok;
  });
  recent.set(prefix + url.href, task);
  recent.set(prefix + target.href, task);
  return task;
}

function requestDownload(item, url, target, filename, cookieSource) {
  return sendNative({
    type: "addDownload",
    url: url.href,
    finalUrl: target.href,
    referrer: address(item.referrer)?.href || "",
    cookieHeader: "",
    userAgent: navigator.userAgent.slice(0, 1024),
    suggestedFilename: filename,
    contentType: (item.mime || "").slice(0, 256),
    totalBytes: Number.isSafeInteger(item.totalBytes) && item.totalBytes >= 0 ? item.totalBytes : -1
  }, cookieSource);
}

async function capture(item, firefox) {
  // The video extension delivers a verified file through a single-use local URL.
  if (item.byExtensionId && address(item.url)?.hostname === "127.0.0.1") return;
  if (!address(item.url) || !address(item.finalUrl || item.url) || item.paused ||
      item.incognito || (item.state && item.state !== "in_progress")) return;
  const settings = await api.storage.local.get(defaults);
  if (blocked(settings, item.url, item.finalUrl, item.referrer) ||
      !formats.matches(settings.extensions, address(item.finalUrl || item.url), item.filename)) return;

  // Chromium holds the filename until suggest(). Firefox starts writing immediately.
  // Pause only our own in-progress operation, and release it on any failed handoff.
  let paused = false;
  try {
    if (firefox) {
      // Very small downloads can finish before onCreated is handled.
      try { await api.downloads.pause(item.id); }
      catch { return; }
      paused = true;
    }
    // Only a regular download event can opt in. UI and content-script messages never can.
    const origin = formats.cookieOrigin(address(item.finalUrl || item.url));
    const cookieSource = origin && Array.isArray(settings.cookieOrigins) &&
      settings.cookieOrigins.includes(origin) ? { storeId: item.cookieStoreId } : undefined;
    if (await submit(item, false, cookieSource)) {
      await api.downloads.cancel(item.id);
      paused = false;
    }
  } finally {
    if (paused) await api.downloads.resume(item.id);
  }
}

if (api.downloads.onDeterminingFilename) {
  api.downloads.onDeterminingFilename.addListener((item, suggest) => {
    capture(item, false).catch(warnOnce).finally(() => suggest());
    return true;
  });
} else {
  api.downloads.onCreated.addListener(item => { capture(item, true).catch(warnOnce); });
}

api.runtime.onInstalled.addListener(() => {
  api.contextMenus.removeAll().then(() => {
    api.contextMenus.create({ id: "download", title: "idm-lite ile indir", contexts: ["link"],
      targetUrlPatterns: ["http://*/*", "https://*/*"] });
    api.contextMenus.create({ id: "links", title: "Sayfadaki dosyaları ve videoları göster", contexts: ["page"] });
  });
});

function showLinks(tabId) {
  return api.tabs.create({ url: api.runtime.getURL("links.html?tab=" + tabId) });
}

api.contextMenus.onClicked.addListener((info, tab) => {
  if (info.menuItemId === "download") {
    void submit({ url: info.linkUrl, referrer: info.pageUrl });
  } else if (info.menuItemId === "links") {
    void showLinks(tab.id);
  }
});

async function listDownloads() {
  const reply = await sendNative({ type: "list" });
  if (!reply || !Array.isArray(reply.downloads)) return false;
  // Never persist native IDs or return arbitrary fields supplied by the host.
  const downloads = [];
  for (const item of reply.downloads.slice(0, 5)) {
    if (!item || !validId(item.id) ||
        !states.has(item.state) || typeof item.filename !== "string") continue;
    downloads.push({
      id: item.id, state: item.state, filename: item.filename.split(/[\\/]/).pop().slice(0, 512),
      progress: Number.isFinite(item.progress) ? Math.max(0, Math.min(100, item.progress)) : 0,
      speed: Number.isFinite(item.speed) && item.speed > 0 ? item.speed : 0,
      totalBytes: Number.isSafeInteger(item.totalBytes) && item.totalBytes >= 0 ? item.totalBytes : null
    });
  }
  return { connected: true, appRunning: reply.appRunning === true, downloads };
}

async function handle(message, sender) {
  if (sender.id !== api.runtime.id) return false;
  if (message.action === "hover" && address(sender.url)) {
    const settings = await api.storage.local.get(defaults);
    return settings.hover && !blocked(settings, sender.url, message.url) &&
      formats.matches(settings.extensions, address(message.url), message.download) &&
      submit({ url: message.url, referrer: sender.url });
  }
  if (!sender.url?.startsWith(api.runtime.getURL(""))) return false;
  // Only the private popup may read the desktop list or issue a command.
  if (sender.url === api.runtime.getURL("popup.html")) {
    if (message.action === "list") return listDownloads();
    if (message.action === "action" && validId(message.id) &&
        ["pause", "resume", "cancel"].includes(message.command)) {
      return sendNative({ type: "action", id: message.id, action: message.command });
    }
  }
  switch (message.action) {
    case "status": return status;
    case "setup": await openSetup(); return true;
    case "links": await showLinks(message.tabId); return true;
    case "video":
      if (sender.url !== api.runtime.getURL("popup.html") &&
          sender.url.split("?")[0] !== api.runtime.getURL("links.html")) return false;
      if (typeof message.url !== "string" || message.url.length > 3000) return false;
      return submit({ url: message.url, filename: message.title }, true);
    case "download": return submit({ url: message.url, referrer: message.referrer });
    default: return false;
  }
}

api.runtime.onMessage.addListener((message, sender, respond) => {
  handle(message, sender).then(respond, () => respond(false));
  return true;
});

connect();

async function buildCookieHeader(url, message, storeId) {
  try {
    const list = await api.cookies.getAll(storeId ? { url, storeId } : { url });
    console.log("[idmLite] cookie count:", list?.length ?? 0);
    if (!list?.length) return { header: "", truncated: false };
    // Include metadata, requestId and JSON escapes. "false" is one byte longer than "true".
    const budget = MESSAGE_LIMIT - wireBytes({ ...message, cookieHeader: "", cookieTruncated: false });
    const parts = list.map(c => {
      if (/[\x00-\x1f\x7f-\x9f;]/.test(c.name + c.value)) throw Error();
      const part = c.name + "=" + c.value;
      return { part, bytes: wireBytes(part) - 2, expires: c.expirationDate ?? Infinity };
    });
    let bytes = parts.reduce((n, c) => n + c.bytes + 2, -2);
    let length = parts.reduce((n, c) => n + c.part.length + 2, -2);
    // Remove whole pairs by expiry but retain browser ordering for duplicate names/paths.
    if (bytes > budget || length > COOKIE_LIMIT) {
      for (const c of [...parts].sort((a, b) => a.expires - b.expires)) {
        c.omit = true;
        bytes -= c.bytes + 2;
        length -= c.part.length + 2;
        if (bytes <= budget + 1 && length <= COOKIE_LIMIT) break;
      }
    }
    const kept = parts.filter(c => !c.omit);
    return { header: kept.map(c => c.part).join("; "), truncated: kept.length !== list.length };
  } catch {
    console.warn("[idmLite] cookie read failed");
    return { header: "", truncated: false };
  }
}
