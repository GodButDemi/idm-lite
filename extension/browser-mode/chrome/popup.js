import {downloadItem, mediaDetails, scanTab} from "./page-media.mjs";

const el = id => document.getElementById(id);
const rows = new Map();
let revision = 0, retryTimer;

function makeRow(item) {
  const row = el("mediaRow").content.firstElementChild.cloneNode(true);
  const button = row.querySelector(".get");
  const message = row.querySelector(".outcome");
  row.dataset.kind = item.kind;
  row.querySelector("bdi").textContent = item.title;
  row.querySelector("bdi").title = item.title;
  row.querySelector("small").textContent = mediaDetails(item);
  function update(label, busy = false, reason = "") {
    button.disabled = busy;
    button.querySelector("span").textContent = label;
    button.querySelector("svg").toggleAttribute("hidden",busy || label !== "İndir");
    button.setAttribute("aria-label", label + " · " + item.title);
    message.textContent = reason;
    message.hidden = !reason;
  }
  update("İndir");
  let completed;
  async function monitor(id) {
    try {
      const [file] = await chrome.downloads.search({id});
      if (file?.state === "in_progress") {
        const fraction = file.totalBytes > 0 ? Math.min(99,Math.floor(100*file.bytesReceived/file.totalBytes)) : null;
        update(file.paused ? "Durdu" : fraction === null ? "İniyor" : "%" + fraction,true);
        setTimeout(() => monitor(id),800);
      } else if (file?.state === "complete" && file.exists !== false) {
        completed = id;
        update("Göster");
      } else {
        update("Tekrar",false,"İndirme kesildi.");
      }
    } catch {
      update("Başladı",true);
    }
  }
  button.addEventListener("click",async event => {
    if (!event.isTrusted || button.disabled) return;
    if (completed !== undefined) {
      chrome.downloads.show(completed);
      return;
    }
    update("Başlıyor",true);
    try {
      const job = await downloadItem(chrome,item,publisher.mediaName);
      if (job.queued) update("Gönderildi",true);
      else void monitor(job.id);
    } catch {
      update("Tekrar",false,"İndirme başlatılamadı.");
    }
  });
  return row;
}

async function refresh(attempt = 0) {
  clearTimeout(retryTimer);
  const active = ++revision;
  el("refresh").disabled = true;
  const {items,unavailable} = await scanTab(chrome).catch(()=>({items:[],unavailable:true}));
  if (revision !== active) return;
  el("refresh").disabled = false;
  const list = el("mediaList");
  const next = [];
  for (const item of items) {
    if (!rows.has(item.key)) rows.set(item.key,makeRow(item));
    const row = rows.get(item.key);
    row.querySelector("small").textContent = mediaDetails(item);
    next.push(row);
  }
  if (list.childElementCount !== next.length || next.some((row,i)=>list.children[i] !== row)) {
    list.replaceChildren(...next);
  }
  el("emptyMedia").hidden = !!items.length;
  el("scanStatus").textContent = unavailable ? "Bu sekme taranamıyor." : "İndirilebilir video veya ses bulunamadı.";
  // Pick up players created after the page opened. Never poll in the background.
  if (!unavailable && attempt < 2) {
    retryTimer = setTimeout(()=>refresh(attempt + 1),attempt === 0 ? 950 : 2400);
  }
}

function settings(open) {
  el("library").hidden = el("refresh").hidden = el("settingsButton").hidden = open;
  el("settings").hidden = el("back").hidden = !open;
  el("settingsButton").setAttribute("aria-expanded",String(open));
  document.querySelector("h1").textContent = open ? "Ayarlar" : "idmLite";
  if (open) {
    clearTimeout(retryTimer);
    ++revision;
  } else {
    el("recent").open = false;
    void refresh();
  }
  window.scrollTo(0,0);
  el(open ? "back" : "settingsButton").focus({preventScroll:true});
}

el("settingsButton").onclick = async () => {
  el("settingsButton").disabled = true;
  try {
    await Promise.all([import("./advanced.mjs"),import("./desktop-panel.mjs")]);
    settings(true);
  } finally {
    el("settingsButton").disabled = false;
  }
};
el("back").onclick = () => settings(false);
el("refresh").onclick = () => void refresh();
void chrome.action.setBadgeText({text:""});
void refresh();
