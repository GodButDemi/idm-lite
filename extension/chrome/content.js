(() => {
  "use strict";
  const api = globalThis.browser ?? chrome;
  const defaults = { enabled: true, hover: true, excluded: [], extensions: formats.defaults };
  let settings, active, timer;

  function address(href) {
    try {
      const url = new URL(href);
      if (/^https?:$/.test(url.protocol) && !url.username && !url.password) return url;
    } catch { /* Skip malformed links. */ }
  }

  function excluded(hostname) {
    return settings.excluded.some(host => host === hostname || hostname.endsWith("." + host));
  }

  // Collect links only after the user asks for the current page. Never fetch linked pages.
  api.runtime.onMessage.addListener((message, sender, respond) => {
    if (sender.id !== api.runtime.id) return;
    if (message.action === "videos") {
      respond(videoSources.scan());
      return;
    }
    if (message.action !== "collect") return;
    const videos = videoSources.scan();
    const shown = new Set(videos.map(item => item.url));
    const links = new Map();
    for (const link of document.links) {
      const url = address(link.href);
      if (!url || url.href.length > 4000 ||
          !formats.matches(settings?.extensions ?? formats.defaults, url, link.download)) continue;
      url.hash = "";
      if (links.has(url.href) || shown.has(url.href)) continue;
      links.set(url.href, {
        url: url.href,
        label: (link.download || link.textContent.trim() || url.pathname.split("/").pop()).slice(0, 150)
      });
      if (links.size === 500) break;
    }
    respond({ referrer: location.href, videos, links: [...links.values()] });
  });

  const container = document.createElement("div");
  const shadow = container.attachShadow({ mode: "closed" });
  const button = document.createElement("button");
  shadow.append(button);
  container.style.cssText = "all:initial!important;position:fixed!important;z-index:2147483647!important";
  button.style.cssText = "font:600 13px 'Segoe UI',sans-serif;color:#091b26;background:#68d8ff;" +
    "border:1px solid #285067;border-radius:8px;cursor:pointer;padding:6px 11px;box-shadow:0 2px 12px #00152545";
  button.title = "idmLite ile indir";
  button.type = "button";

  function hide() {
    clearTimeout(timer);
    container.remove();
    active = undefined;
  }

  async function refresh() {
    hide();
    settings = await api.storage.local.get(defaults);
  }
  api.storage.onChanged.addListener((changes, area) => {
    if (area === "local" && Object.keys(defaults).some(key => key in changes)) void refresh();
  });
  void refresh();

  function delayHide() {
    clearTimeout(timer);
    timer = setTimeout(hide, 320);
  }

  document.addEventListener("pointerover", event => {
    if (!event.isTrusted || !settings?.enabled || !settings.hover || excluded(location.hostname)) return;
    const link = event.target.closest?.("a[href]");
    const url = link && address(link.href);
    if (!url || excluded(url.hostname) || !formats.matches(settings.extensions, url, link.download)) return;
    clearTimeout(timer);
    const rect = link.getBoundingClientRect();
    active = { url: url.href, download: link.download };
    button.textContent = "+ Ekle";
    button.disabled = false;
    container.style.setProperty("left", Math.max(4, Math.min(innerWidth - 88, rect.right + 4)) + "px", "important");
    container.style.setProperty("top", Math.max(4, Math.min(innerHeight - 42, rect.top - 6)) + "px", "important");
    document.documentElement.append(container);
    link.addEventListener("pointerleave", delayHide, { once: true });
  }, true);
  container.addEventListener("pointerenter", () => clearTimeout(timer));
  container.addEventListener("pointerleave", delayHide);
  window.addEventListener("scroll", hide, true);
  window.addEventListener("resize", hide);

  button.addEventListener("click", async event => {
    if (!event.isTrusted || !active) return;
    event.preventDefault();
    event.stopPropagation();
    const selected = active;
    button.disabled = true;
    const ok = await api.runtime.sendMessage({ action: "hover", ...selected }).catch(() => false);
    if (selected !== active) return;
    button.textContent = ok ? "Eklendi" : "Bağlantı yok";
    clearTimeout(timer);
    timer = setTimeout(hide, 1800);
  });
})();
