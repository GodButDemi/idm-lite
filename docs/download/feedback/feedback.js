"use strict";
const endpoint = "https://formsubmit.co/ajax/dd4eb762cc0619b3822a9aa042d8168f";
const element = id => document.getElementById(id);
const version = /^#chrome=(\d{1,5}(?:\.\d{1,5}){2,3})$/.exec(window.location?.hash || "")?.[1] || "";
element("source").textContent = version ? "Chrome · " + version : "Web · Sürüm bilinmiyor";
const send = element("send");
let waiting = false;
let lastAttempt = 0;
async function deliver(fields) {
  const response = await fetch(endpoint, {
    method:"POST", headers:{"Content-Type":"application/json", Accept:"application/json"},
    credentials:"omit", redirect:"error", referrerPolicy:"strict-origin-when-cross-origin",
    body:JSON.stringify(fields), signal:AbortSignal.timeout(120000)
  });
  if (!response.ok) return false;
  const {success} = await response.json();
  return success === true || success === "true";
}
function status(text, error = false) {
  element("outcome").textContent = text;
  element("outcome").className = error ? "error" : "";
}
function refresh() {
  const seconds = Math.min(30, Math.ceil((lastAttempt + 30000 - Date.now()) / 1000));
  send.disabled = waiting || seconds > 0 || !element("message").value.trim();
  send.textContent = waiting ? "Gönderiliyor…" : seconds > 0 ? "Gönder (" + seconds + " sn)" : "Gönder";
}
function fields() {
  const email = element("email").value.trim();
  return {_subject:"[idmLite] Geri bildirim · " + (version ? "Chrome" : "Web"), ...(version ? {version} : {}),
    category:element("category").value, message:element("message").value.trim(), ...(email ? {email} : {})};
}
function readCooldown() {
  try { lastAttempt = Number(localStorage.getItem("idmLiteFeedbackAttempt")) || 0; }
  catch { /* Private mode still enforces this tab's cooldown. */ }
  refresh();
}
window.addEventListener("storage", readCooldown);
readCooldown();
element("feedback").addEventListener("input", () => { status(""); refresh(); });
element("feedback").addEventListener("submit", async event => {
  event.preventDefault();
  refresh();
  if (send.disabled) return;
  const data = fields();
  waiting = element("editor").disabled = true;
  element("copy").hidden = true;
  refresh();
  status("İletim onayı bekleniyor. Bu sekmeyi açık tutun.");
  try {
    lastAttempt = Date.now();
    try { localStorage.setItem("idmLiteFeedbackAttempt", String(lastAttempt)); } catch {}
    if (!await deliver(data)) throw new Error();
    status("FormSubmit mesajınızı kabul etti. Teşekkürler.");
    element("message").value = element("email").value = "";
  } catch {
    status("Gönderim doğrulanamadı. Metniniz burada. Kopyalayabilir veya daha sonra tekrar deneyebilirsiniz.", true);
    element("copy").hidden = false;
  } finally {
    waiting = element("editor").disabled = false;
    refresh();
  }
});
element("copy").addEventListener("click", async () => {
  try {
    await navigator.clipboard.writeText(Object.values(fields()).join("\n"));
    status("Mesaj kopyalandı.");
  } catch {
    element("message").select();
    status("Metni kopyalamak için Ctrl+C kullanın.", true);
  }
});
refresh();
setInterval(refresh, 500);
