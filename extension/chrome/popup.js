"use strict";
const api = globalThis.browser ?? chrome;
const get = id => document.getElementById(id);
const send = action => api.runtime.sendMessage({ action });
let tabId, hostname;
let offlineHistory = [], poll, revision = 0, busy = false;
const labels = {
  queued: "Kuyrukta", probing: "Kontrol ediliyor", scheduled: "Zamanlandı",
  downloading: "İndiriliyor", merging: "Birleştiriliyor", paused: "Duraklatıldı",
  completed: "Tamamlandı", failed: "Başarısız", cancelled: "İptal edildi"
};
const commands = { pause: "Duraklat", resume: "Sürdür", cancel: "İptal" };

function bytes(value) {
  const units = ["B", "KB", "MB", "GB", "TB"];
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    unit++;
    value /= 1024;
  }
  return value.toLocaleString("tr", { maximumFractionDigits: 1 }) + " " + units[unit];
}

function controls(state) {
  switch (state) {
    case "queued": case "probing": case "downloading": case "merging": return ["pause", "cancel"];
    case "scheduled": return ["pause", "resume", "cancel"];
    case "paused": case "failed": return ["resume", "cancel"];
    case "cancelled": return ["resume"];
    default: return [];
  }
}

async function runCommand(item, command) {
  if (busy) return;
  if (command === "cancel" && !confirm(item.filename + " indirmesi iptal edilsin mi?")) return;
  busy = true;
  revision++;
  clearTimeout(poll);
  for (const button of get("history").querySelectorAll("button")) button.disabled = true;
  const ok = await api.runtime.sendMessage({ action: "action", id: item.id, command }).catch(() => false);
  get("actionError").hidden = !!ok;
  get("actionError").textContent = ok ? "" : "İşlem uygulanamadı. İndirme durumunu kontrol edin.";
  busy = false;
  await refresh();
}

function liveRow(item) {
  const row = document.createElement("li");
  row.className = "transfer";
  const name = document.createElement("bdi");
  name.textContent = name.title = item.filename || "İndirme";
  const actions = document.createElement("div");
  for (const command of controls(item.state)) {
    const button = document.createElement("button");
    button.className = "plain " + command;
    button.id = command + "-" + item.id;
    button.textContent = command === "resume" && ["failed", "cancelled"].includes(item.state) ?
      "Yeniden dene" : command === "resume" && item.state === "scheduled" ? "Başlat" : commands[command];
    button.title = button.textContent + " · " + name.textContent;
    button.onclick = () => runCommand(item, command);
    actions.append(button);
  }
  const details = document.createElement("small");
  const summary = [labels[item.state], "%" + Math.floor(item.progress)];
  if (item.totalBytes != null) summary.push(bytes(item.totalBytes));
  if (item.state === "downloading") summary.push(bytes(item.speed) + "/sn");
  details.textContent = summary.join(" · ");
  const progress = document.createElement("progress");
  progress.max = 100;
  progress.value = item.progress;
  progress.setAttribute("aria-label", name.textContent);
  row.append(name, actions, details, progress);
  return row;
}

function offlineRow(item) {
  const row = document.createElement("li");
  const name = document.createElement("bdi");
  name.textContent = name.title = item.name;
  const source = document.createElement("small");
  source.textContent = source.title = item.hostname;
  row.append(name, source);
  return row;
}

async function refresh() {
  // One poll at a time. Ignore a delayed list response after a command starts.
  clearTimeout(poll);
  const ticket = ++revision;
  const state = await send("list").catch(() => false);
  if (ticket !== revision) return;
  const status = get("status");
  const live = state?.appRunning;
  status.textContent = !state?.connected ? "Bağlantı yok" : live ? "Bağlı" : "Uygulama kapalı";
  status.className = "status " + (!state?.connected ? "offline" : live ? "online" : "ready");
  status.title = state?.connected && !live ? "İndirme aktarılınca idmLite açılacak." : "";
  get("hostWarning").hidden = !!state?.connected;
  get("heading").textContent = live ? "Son 5 indirme" : "Son aktarılanlar · Çevrimdışı";
  const rows = live ? state.downloads.map(liveRow) : offlineHistory.map(offlineRow);
  const focused = document.activeElement?.id;
  get("history").replaceChildren(...rows);
  if (focused && focused !== document.activeElement?.id) get(focused)?.focus({ preventScroll: true });
  get("empty").hidden = rows.length > 0;
  get("empty").textContent = live ? "Henüz indirme yok." : "Henüz indirme aktarılmadı.";
  poll = setTimeout(refresh, 1500);
}

async function render() {
  const { enabled, hover, excluded, history } = await api.storage.local.get({
    enabled: true, hover: true, excluded: [], history: []
  });
  get("enabled").checked = enabled;
  get("hover").checked = hover;
  get("hover").disabled = !enabled;
  const inherited = hostname && excluded.find(site => hostname.endsWith("." + site));
  get("site").checked = !!hostname && !inherited && !excluded.includes(hostname);
  get("site").disabled = !enabled || !hostname || !!inherited;
  get("hostname").textContent = inherited ? inherited + " hariç tutuldu" : hostname || "Bu sayfa desteklenmiyor";
  get("links").disabled = !hostname;
  get("exclusions").hidden = !excluded.length;
  get("excluded").replaceChildren();
  for (const site of excluded) {
    const row = document.createElement("li");
    const remove = document.createElement("button");
    remove.className = "plain";
    remove.textContent = "Kaldır";
    remove.addEventListener("click", () => api.storage.local.set({ excluded: excluded.filter(s => s !== site) }));
    row.append(site, remove);
    get("excluded").append(row);
  }

  offlineHistory = history;
}

async function saveExtensions(list) {
  const message = get("formatResult");
  if (!list) {
    message.textContent = "1–128 geçerli dosya uzantısı girin.";
    return;
  }
  try {
    await api.storage.local.set({ extensions: list });
    get("extensions").value = list.join(", ");
    message.textContent = list.length + " uzantı kaydedildi.";
  } catch {
    message.textContent = "Uzantılar kaydedilemedi.";
  }
}

async function scanVideos() {
  get("rescan").disabled = true;
  try {
    const videos = await api.tabs.sendMessage(tabId, { action: "videos" });
    get("videoHeading").textContent = videos.length ?
      "Bu sekmedeki videolar · " + videos.length : "Video bulunamadı. Oynatıp yenileyin.";
    get("videos").replaceChildren(...videos.map(videoRow));
  } catch {
    get("videoHeading").textContent = "Videolar için sayfayı yeniden yükleyin.";
    get("videos").replaceChildren();
  } finally {
    get("rescan").disabled = false;
  }
}

async function init() {
  const [tab] = await api.tabs.query({ active: true, currentWindow: true });
  tabId = tab?.id;
  if (/^https?:\/\//i.test(tab?.url)) hostname = new URL(tab.url).hostname;
  if (hostname) {
    get("media").hidden = false;
    get("rescan").onclick = scanVideos;
    void scanVideos();
  }
  get("version").textContent = "v" + api.runtime.getManifest().version;
  const { extensions } = await api.storage.local.get({ extensions: formats.defaults });
  get("extensions").value = extensions.join(", ");
  get("extensions").oninput = () => { get("formatResult").textContent = ""; };
  get("formats").onsubmit = event => {
    event.preventDefault();
    void saveExtensions(formats.parse(get("extensions").value));
  };
  get("reset").onclick = () => saveExtensions(formats.defaults);
  await render();
  api.storage.onChanged.addListener((_, area) => { if (area === "local") void render(); });
  for (const key of ["enabled", "hover"]) {
    get(key).onchange = () => api.storage.local.set({ [key]: get(key).checked });
  }
  get("site").onchange = async () => {
    const { excluded } = await api.storage.local.get({ excluded: [] });
    const next = get("site").checked ?
      excluded.filter(site => hostname !== site) : [...excluded, hostname];
    await api.storage.local.set({ excluded: next });
  };
  get("links").onclick = () => api.runtime.sendMessage({ action: "links", tabId });
  get("hostSetup").onclick = get("setup").onclick = () => send("setup");
  void refresh();
}

void init();
