import { defaultExtensions, parseExtensions, sitePermission } from "./desktop.mjs";
import { checkVersion } from "./version.mjs";

const el = id => document.getElementById(id);
const states = {
  queued:"Sırada", probing:"Kontrol ediliyor", scheduled:"Zamanlandı", downloading:"İndiriliyor",
  merging:"Birleştiriliyor", paused:"Duraklatıldı", completed:"Tamamlandı", failed:"Başarısız", cancelled:"İptal edildi"
};
let site, origin, settings, poll, revision = 0, busy = false;

function message(id, text) {
  el(id).textContent = text;
  el(id).hidden = !text;
}

function paintSettings() {
  const {enabled, excluded, extensions} = settings;
  el("enabled").disabled = false;
  el("enabled").checked = enabled;
  el("scope").hidden = !site;
  const parent = site && excluded.find(host => site.endsWith("." + host));
  el("hostname").textContent = parent ? parent + " hariç" : site;
  el("hostname").title = el("hostname").textContent;
  el("site").disabled = !enabled || !site || !!parent;
  el("site").checked = enabled && !!site && !parent && !excluded.includes(site);
  el("allowSession").hidden = !origin;
  el("noSession").hidden = !!origin;
  el("sessionSite").textContent = origin || "";
  el("includeSession").checked = settings.sessionOrigins.includes(origin);
  el("includeSession").disabled = !el("site").checked && !el("includeSession").checked;
  el("allowedSites").replaceChildren(...settings.sessionOrigins.map(value => {
    const row = document.createElement("li");
    const remove = document.createElement("button");
    remove.textContent = "İzni kaldır";
    remove.onclick = () => changeSession(value, false);
    row.append(value,remove);
    return row;
  }));
  el("exclusions").hidden = !excluded.length;
  el("excluded").replaceChildren(...excluded.map(host => {
    const row = document.createElement("li");
    const button = document.createElement("button");
    button.textContent = "Kaldır";
    button.className = "plain";
    button.onclick = () => save({excluded:settings.excluded.filter(s => s !== host)});
    row.append(host, button);
    return row;
  }));
  el("formats").querySelector("summary").textContent =
    "Dosya türleri (" + extensions.length + ") · Hariç tutulan siteler (" + excluded.length + ")";
}

async function changeSession(value, enabled) {
  const permission = sitePermission(value);
  if (!permission) return;
  try {
    if (enabled) {
      if (value !== origin || !await chrome.permissions.request(permission)) {
        message("desktopError","İzin verilmedi. Çerezler paylaşılmayacak.");
        return;
      }
      await save({sessionOrigins:[...new Set([...settings.sessionOrigins,value])]});
    } else {
      const others = settings.sessionOrigins.filter(s=>s!==value);
      await save({sessionOrigins:others});
      // YouTube access also supports ordinary video detection.
      if (value !== "https://www.youtube.com") await chrome.permissions.remove({origins:permission.origins});
      if (!others.length) await chrome.permissions.remove({permissions:["cookies"]});
    }
  } catch {
    message("desktopError","İzinler güncellenemedi. Chrome’un eklenti ayarlarını kontrol edin.");
  } finally { paintSettings(); }
}

async function save(patch) {
  try {
    await chrome.storage.local.set(patch);
    Object.assign(settings, patch);
    message("desktopError", "");
    if (patch.extensions) {
      el("extensions").value = patch.extensions.join(", ");
      message("formatResult", patch.extensions.length + " dosya türü kaydedildi.");
    }
  } catch {
    message("desktopError", "Yakalama ayarları kaydedilemedi.");
  }
  paintSettings();
}

function bytes(n) {
  const units = ["B","KB","MB","GB","TB"];
  let i = 0;
  while (n >= 1024 && i < units.length-1) { n /= 1024; i++; }
  return n.toLocaleString("tr-TR", {maximumFractionDigits:1}) + " " + units[i];
}

async function issue(item, action) {
  if (busy || (action === "cancel" && !confirm(item.filename + " indirmesi iptal edilsin mi?"))) return;
  if (action==="pause" && !confirm(item.isVideo
    ? "Videoyu duraklatırsanız indirilen bölüm silinir. Devam ettiğinizde video baştan indirilir. Duraklatılsın mı?"
    : "İndirme duraklatılsın mı? Video işlerinde devam edince aktarım baştan başlar.")) return;
  busy = true;
  revision++;
  clearTimeout(poll);
  for (const button of el("history").querySelectorAll("button")) button.disabled = true;
  const ok = await chrome.runtime.sendMessage({type:"desktopAction", id:item.id, action}).catch(() => false);
  message("actionError", ok ? "" : "İşlem uygulanamadı. Uygulamayı kontrol edin.");
  busy = false;
  void refresh();
}

function transfer(item) {
  const row = document.createElement("li");
  row.className = "transfer";
  const name = document.createElement("bdi");
  name.textContent = name.title = item.filename || "İndirme";
  const controls = document.createElement("div");
  function command(action, label) {
    const button = document.createElement("button");
    button.className = "plain " + action;
    button.id = action + "-" + item.id;
    button.title = label + " · " + name.textContent;
    button.textContent = label;
    button.onclick = event => { if (event.isTrusted) void issue(item, action); };
    controls.append(button);
  }
  const state = item.state;
  if (["queued","probing","downloading","merging","scheduled"].includes(state)) command("pause", "Duraklat");
  if (["paused","failed","cancelled","scheduled"].includes(state)) {
    command("resume", state === "scheduled" ? "Başlat" : state === "paused" ? (item.isVideo ? "Baştan indir" : "Devam") : "Yeniden dene");
  }
  if (!["completed","cancelled"].includes(state)) command("cancel", "İptal");
  const parts = [states[state], "%" + Math.floor(item.progress)];
  if (item.totalBytes > 0) parts.push(bytes(item.totalBytes));
  if (state === "downloading" && item.speed > 0) parts.push(bytes(item.speed) + "/sn");
  const detail = document.createElement("small");
  detail.textContent = parts.join(" · ");
  const bar = document.createElement("progress");
  bar.setAttribute("aria-label", name.textContent);
  bar.max = 100;
  bar.value = item.progress;
  row.append(name, controls, detail, bar);
  return row;
}

async function refresh() {
  if (busy) return;
  clearTimeout(poll);
  const request = ++revision;
  const info = await chrome.runtime.sendMessage({type:"desktopStatus"}).catch(() => null);
  if (request !== revision) return;
  const live = info?.connected && info.appRunning;
  const status = el("desktopStatus");
  status.className = "status " + (live ? "online" : info?.connected ? "ready" : "offline");
  status.textContent = live ? "Masaüstü bağlı" : info?.connected ? "Masaüstü hazır" : "Masaüstü bağlı değil";
  el("desktopNotice").className = info?.connected ? "" : "offline";
  message("desktopNotice", !info?.connected ?
    "Dosyalar Chrome’da kalır. KUR.cmd ile bağlantıyı onarın. Windows engelliyorsa güvenliği açık tutun. Video yardımcısı bağımsız çalışabilir." :
    live || !settings.enabled ? "" : "Desteklenen bir dosya indirirken idmLite açılır ve onayınızı bekler.");
  el("recent").hidden = !live;
  if (!live || !el("recent").open) return;
  const rows = info.items.slice(0,5);
  const focused = document.activeElement?.id;
  el("history").replaceChildren(...rows.map(transfer));
  if (focused && !document.activeElement?.id) el(focused)?.focus({preventScroll:true});
  el("noJobs").hidden = !!rows.length;
  poll = setTimeout(refresh, 2500);
}

async function init() {
  const [tab] = await chrome.tabs.query({active:true,currentWindow:true});
  if (tab?.incognito || chrome.extension?.inIncognitoContext || !chrome.storage?.local) {
    el("desktop").hidden = true;
    el("checkUpdate").hidden = true;
    el("desktopStatus").textContent = tab?.incognito ? "Gizli sekme" : "Eklentiyi yenileyin";
    return;
  }
  site = /^https?:\/\//.test(tab?.url) ? new URL(tab.url).hostname : "";
  const current = site ? new URL(tab.url).origin : "";
  origin = sitePermission(current) ? current : "";
  settings = await chrome.storage.local.get({enabled:true, excluded:[], extensions:defaultExtensions, sessionOrigins:[]});
  el("includeSession").onchange = e => {
    if (e.isTrusted) void changeSession(origin,e.target.checked);
    else paintSettings();
  };
  paintSettings();
  el("extensions").value = settings.extensions.join(", ");
  el("enabled").onchange = async e => { await save({enabled:e.target.checked}); void refresh(); };
  el("site").onchange = e => save({excluded:e.target.checked
    ? settings.excluded.filter(s => s !== site) : [...new Set([...settings.excluded,site])]});
  el("extensions").oninput = () => message("formatResult", "");
  el("saveFormats").onclick = () => {
    const list = parseExtensions(el("extensions").value);
    if (!list) return message("formatResult", "1–128 geçerli uzantı girin.");
    void save({extensions:list});
  };
  el("resetFormats").onclick = () => save({extensions:defaultExtensions});
  el("recent").ontoggle = () => { if (el("recent").open) void refresh(); else clearTimeout(poll); };
  void refresh();
  const check = el("checkUpdate");
  async function update(manual) {
    check.disabled = true;
    try {
      const newer = await checkVersion(chrome,manual);
      if (newer) {
        const link = el("updateLink");
        link.textContent = newer + " sürümüne git";
        link.hidden = false;
        check.hidden = true;
      }
      message("updateResult",manual && !newer ? "Eklenti güncel." : "");
    } catch {
      if (manual) message("updateResult","Sürüm bilgisine ulaşılamadı. Daha sonra tekrar deneyin.");
    } finally { check.disabled = false; }
  }
  check.onclick = () => update(true);
  void update(false);
}

void init().catch(() => {
  el("desktopStatus").textContent = "Bağlantı kurulamadı";
  el("desktopStatus").className = "status offline";
  message("desktopError", "Eklentiyi yenileyip tekrar açın.");
});
