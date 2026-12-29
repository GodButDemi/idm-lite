"use strict";
const api = globalThis.browser ?? chrome;
const get = id => document.getElementById(id);

async function list() {
  const id = Number(new URL(location.href).searchParams.get("tab"));
  const { referrer, links } = await api.tabs.sendMessage(id, { action: "collect" });
  const source = new URL(referrer).hostname;
  const rows = links.map(({ url, label, file }) => {
    const row = document.createElement("li");
    const name = document.createElement("span");
    const address = document.createElement("small");
    address.textContent = address.title = url;
    name.append(label || new URL(url).hostname, address);
    const button = document.createElement("button");
    button.textContent = "+ Ekle";
    button.onclick = async () => {
      button.disabled = true;
      button.textContent = "Aktarılıyor…";
      const ok = await api.runtime.sendMessage({ action: "download", url, referrer }).catch(() => false);
      button.textContent = ok ? "Eklendi" : "Tekrar dene";
      button.disabled = !!ok;
    };
    row.append(name, button);
    return { row, file, text: (url + " " + label).toLocaleLowerCase("tr") };
  });

  function render() {
    const query = get("search").value.trim().toLocaleLowerCase("tr");
    const files = get("files").checked;
    const matches = rows.filter(item => (!files || item.file) && item.text.includes(query));
    get("count").textContent = source + " · " + matches.length + " bağlantı" +
      (links.length >= 500 ? " · İlk 500 bağlantı listelendi." : "");
    get("results").replaceChildren(...matches.map(item => item.row));
  }
  get("search").oninput = get("files").onchange = render;
  render();
}

list().catch(() => {
  get("count").textContent = "Sayfaya erişilemiyor. Site iznini kontrol et ve kaynak sekmeyi yenile.";
});
