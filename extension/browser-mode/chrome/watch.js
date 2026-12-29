// Keep the control next to the watch title across single-page navigations.
(() => {
  const key="idmLite-download-action";
  function mount() {
    const parent=document.querySelector("ytd-watch-metadata #top-level-buttons-computed") ||
      document.querySelector("ytd-watch-metadata #actions");
    const old=document.getElementById(key);
    if (location.pathname!=="/watch" || !parent) { old?.remove();return; }
    if (old && parent.contains(old)) return;
    old?.remove();
    const button=document.createElement("button");
    button.id=key;
    button.type="button";
    button.textContent="↓  İndir";
    button.title="idmLite · Doğrudan video kaynaklarını göster";
    button.style.cssText="flex:none;background:#60ddc6;color:#0d2724;font:600 14px Arial;border:0;border-radius:18px;cursor:pointer;height:36px;margin-inline-end:8px;padding:0 16px;white-space:nowrap";
    button.onclick=async e=>{
      if (!e.isTrusted) return;
      try {if (await chrome.runtime.sendMessage({type:"openDirect"})) return;} catch {}
      button.textContent="Araç çubuğundan idmLite’ı aç";
    };
    parent.prepend(button);
  }
  function refresh(){
    mount();
    setTimeout(mount,800);
    setTimeout(mount,2700);
  }
  document.addEventListener("yt-navigate-finish",refresh);
  refresh();
})();
