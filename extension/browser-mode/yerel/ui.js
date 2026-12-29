"use strict";
const el = id => document.getElementById(id);
const token = document.querySelector('meta[name="csrf-token"]').content;
const source = /^#([A-Za-z0-9_-]{11})(?:&h=([1-9]\d{0,4}))?$/.exec(location.hash);
const height = Number(source?.[2] || 0);
const number = n => n.toLocaleString("tr-TR", {maximumFractionDigits: 1});
let started = false, submitted = false;

function status(state, text) {
  document.body.dataset.state = state;
  el("notice").hidden = false;
  el("busy").hidden = state !== "running";
  el("status").textContent = text;
}

function error(text) {
  status("error", text);
  el("scope").hidden = true;
  el("hint").hidden = !submitted;
  if (submitted) el("hint").textContent = "Sonucu Chrome'da Ctrl+J ile kontrol edin.";
}

function details(data) {
  if (data.title) el("title").textContent = data.title;
  const info = el("details");
  const rows = [
    ["Çözünürlük", data.width && data.height ? data.width + " × " + data.height : null],
    ["Süre", data.duration > 0 ? number(data.duration) + " sn" : null],
    ["Görüntü", data.video],
    ["Ses", data.audio ? data.audio + (data.channels ? " · " + data.channels + " kanal" : "") : null],
    ["Dosya boyutu", data.bytes > 0 ? number(data.bytes / 1048576) + " MiB" : null],
    ["İndirme ve birleştirme", data.transferSeconds > 0 ? number(data.transferSeconds) + " sn" : null]
  ];
  for (const [index, [key, value]] of rows.entries()) {
    if (!value) continue;
    let row = el("row-" + index);
    if (!row) {
      row = document.createElement("div");
      row.id = "row-" + index;
      const label = document.createElement("dt");
      label.textContent = key;
      row.append(label, document.createElement("dd"));
      info.append(row);
    }
    row.lastElementChild.textContent = value;
  }
  info.hidden = !info.childElementCount;
}

async function request(path, payload) {
  const headers = {"X-idmLite-CSRF": token};
  if (payload) headers["Content-Type"] = "application/json";
  const response = await fetch(path, {
    method: payload ? "POST" : "GET", headers, body: payload ? JSON.stringify(payload) : undefined,
    credentials: "omit", cache: "no-store", redirect: "error", referrerPolicy: "same-origin"
  });
  const data = await response.json();
  if (!response.ok && !data.error) throw new Error();
  return data;
}

function save() {
  submitted = true;
  const form = document.createElement("form");
  form.method = "POST";
  form.action = "/file";
  const input = document.createElement("input");
  input.type = "hidden";
  input.name = "csrf";
  input.value = token;
  form.append(input);
  document.body.append(form);
  form.submit();
}

async function poll() {
  try {
    const data = await request("/status");
    if (Number.isFinite(data.seconds)) el("elapsed").textContent = number(data.seconds) + " sn geçti";
    if (data.error || data.state === "error") return error(data.error || data.message || "Aktarım durdu.");
    if (data.state === "running") {
      status("running", data.message || "Görüntü ve ses hazırlanıyor…");
    } else if (data.state === "ready" || data.state === "sent") {
      details(data);
      const sent = data.state === "sent";
      status(data.state, sent ? "Dosya Chrome’a iletildi." : "Dosya hazır. Kaydı Chrome yönetiyor.");
      el("hint").hidden = false;
      el("hint").textContent = "Kaydın tamamlandığını Chrome’da Ctrl+J ile kontrol edin.";
      if (sent) return;
      if (!submitted) save();
    } else return error("Yerel yardımcıdan beklenmeyen yanıt geldi.");
    setTimeout(poll, 750);
  } catch {
    error("Yerel yardımcıyla bağlantı kesildi. Aktarım durumu doğrulanamadı.");
  }
}

if (!source || height < 1 || height > 16384) {
  error("Geçerli bir YouTube bağlantısı için idmLite eklentisinden yeniden başlatın.");
} else {
  el("address").textContent = "youtube.com/watch?v=" + source[1];
  if (height) el("scope").textContent += " En az " + height + "p görüntü gerekir.";
  el("start").hidden = false;
  el("start").addEventListener("click", async event => {
    if (!event.isTrusted || started) return;
    started = true;
    el("start").hidden = el("scope").hidden = true;
    history.replaceState(null, "", location.pathname);
    status("running", "Video bilgileri kontrol ediliyor…");
    try {
      const result = await request("/start", {id: source[1], height});
      if (!result.ok || result.error) return error(result.error || "İndirme başlatılamadı.");
      setTimeout(poll, 750);
    } catch {
      error("Yerel yardımcıya ulaşılamadı. Yardımcının çalıştığını kontrol edin.");
    }
  });
}
