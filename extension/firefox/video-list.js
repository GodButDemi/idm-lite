"use strict";

// Shared by the popup and the dedicated tab. Send the URL only on an explicit click.
function videoRow({ title, url, source, playing }) {
  const row = document.createElement("li");
  row.className = "video";
  const summary = document.createElement("span");
  const meta = document.createElement("small");
  meta.title = url;
  meta.textContent = [source, playing ? "Şimdi oynatılıyor" : "Video"].join(" · ");
  const name = document.createElement("bdi");
  name.title = name.textContent = title;
  summary.append(meta, name);
  const button = document.createElement("button");
  button.className = "primary";
  button.textContent = "En iyi kalitede indir";
  button.title = "Kullanılabilir en yüksek kaliteyi idmLite seçer.";
  button.onclick = async () => {
    button.disabled = true;
    button.textContent = "Aktarılıyor…";
    const ok = await api.runtime.sendMessage({ action: "video", url, title }).catch(() => false);
    button.textContent = ok ? "idmLite’a aktarıldı" : "Aktarılamadı · Tekrar dene";
    button.disabled = !!ok;
  };
  row.append(summary, button);
  return row;
}
