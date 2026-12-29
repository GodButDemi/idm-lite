"use strict";

// No tab-wide request log or page-wide URL scraping. Evaluate the current DOM when
// the extension is opened, including after a client-side navigation or a feed scroll.
const videoSources = (() => {
  const played = new WeakMap();
  let sequence = 0;
  document.addEventListener("playing", event => {
    if (event.target?.localName === "video") played.set(event.target, ++sequence);
  }, true);
  document.addEventListener("emptied", event => played.delete(event.target), true);

  function web(value) {
    if (!value) return;
    try {
      const url = new URL(value);
      if (!/^https?:$/.test(url.protocol) || url.username || url.password) return;
      url.hash = "";
      return url;
    } catch { /* Ignore invalid sources. */ }
  }

  function site(url) {
    const host = url.hostname;
    if (/(^|\.)(youtube\.com|youtube-nocookie\.com|youtu\.be)$/.test(host)) return "YouTube";
    if (/(^|\.)(x|twitter)\.com$/.test(host)) return "X";
    if (/(^|\.)tiktok\.com$/.test(host)) return "TikTok";
    if (/(^|\.)instagram\.com$/.test(host)) return "Instagram";
  }

  // Pass a single post, never a playlist, tracking parameters or a temporary CDN URL.
  function permalink(url) {
    if (!url) return;
    const path = url.pathname;
    switch (site(url)) {
      case "YouTube": {
        const id = path === "/watch" ? url.searchParams.get("v") :
          /(^|\.)youtu\.be$/.test(url.hostname) ? path.split("/")[1] :
          path.match(/^\/(?:shorts|embed|live)\/([\w-]+)(?:\/|$)/)?.[1];
        if (id && /^[\w-]{11}$/.test(id)) return "https://www.youtube.com/watch?v=" + id;
        break;
      }
      case "X": {
        const post = path.match(/^\/([\w]+|i\/web)\/status\/(\d+)(?:\/|$)/);
        if (post) return "https://x.com/" + post[1] + "/status/" + post[2];
        break;
      }
      case "TikTok": {
        const clip = path.match(/^\/(@[\w.-]+\/video\/\d+)(?:\/|$)/);
        if (clip) return "https://www.tiktok.com/" + clip[1];
        break;
      }
      case "Instagram": {
        const reel = path.match(/^\/(?:[\w.]+\/)?(reel|reels|p)\/([\w-]+)(?:\/|$)/);
        if (reel) return "https://www.instagram.com/" + (reel[1] === "p" ? "p" : "reel") + "/" + reel[2] + "/";
        break;
      }
    }
  }

  function visibleArea(element) {
    if (element.closest('[hidden], [aria-hidden="true"], .ad-showing, .ytp-ad-player-overlay, ' +
                        '[data-testid="placementTracking"], [data-ad-slot], ytd-video-preview, ytd-thumbnail')) return 0;
    if (element.checkVisibility && !element.checkVisibility({ opacityProperty: true, visibilityProperty: true })) return 0;
    const r = element.getBoundingClientRect();
    const width = Math.min(innerWidth, r.right) - Math.max(0, r.left);
    const height = Math.min(innerHeight, r.bottom) - Math.max(0, r.top);
    return width >= 80 && height >= 54 ? width * height : 0;
  }

  function cardLink(element, service) {
    const card = element.closest('article, [role="article"], [data-e2e="recommend-list-item-container"], ' +
      '[data-e2e="feed-video-container"], ytd-reel-video-renderer');
    if (!card) return;
    // The timestamp points to the current post, even if it quotes another one.
    const stamp = card.querySelector("time")?.closest("a[href]");
    for (const link of [stamp, ...card.querySelectorAll("a[href]")]) {
      const url = web(link?.href);
      if (!url || site(url) !== service) continue;
      const post = permalink(url);
      if (post) return post;
    }
  }

  function safeSource(url) {
    if (!url || url.href.length > 3000) return;
    for (const name of url.searchParams.keys()) {
      if (/token|signature|^sig$|auth|session|cookie|password|api[_-]?key/i.test(name)) return;
    }
    return url.href;
  }

  function directSource(video) {
    const candidates = [
      { url: safeSource(web(video.currentSrc)), height: video.videoHeight || 0 },
      { url: safeSource(web(video.src)), height: 0 }
    ];
    for (const source of video.querySelectorAll("source[src]")) {
      const hint = source.getAttribute("data-quality") || source.getAttribute("label") ||
        source.getAttribute("res") || source.getAttribute("height") || "";
      candidates.push({ url: safeSource(web(source.src)), height: Number(hint.match(/\d+/)?.[0]) || 0 });
    }
    return candidates.filter(item => item.url).sort((a, b) => b.height - a.height)[0]?.url;
  }

  function scan() {
    const page = web(location.href);
    if (!page) return [];
    const service = site(page);
    const current = permalink(page);
    const videos = [];
    const players = document.querySelectorAll("video");
    for (const video of players) {
      const area = visibleArea(video);
      if (!area || video.mediaKeys || video.srcObject || video.error) continue;
      const playing = !video.paused && !video.ended;
      const last = played.get(video) ?? 0;
      const started = playing || last > 0 || video.currentTime > 0;
      const post = service && cardLink(video, service);
      const url = service ? post || current : directSource(video) || (started && safeSource(page));
      if (!url || (!started && url !== current)) continue;
      const title = video.title ||
        video.closest("article")?.querySelector('[data-testid="tweetText"], [data-e2e="video-desc"], h1, h2')?.textContent ||
        video.getAttribute("aria-label") || document.title;
      videos.push({ url, title, playing, last, area });
    }
    // A dedicated video page can be opened before the player has been created.
    if (!players.length && current && !(service === "Instagram" && current.includes("/p/"))) {
      videos.push({ url: current, title: document.title, playing: false, last: 0, area: 0 });
    }
    if (!service && !videos.length) {
      for (const frame of document.querySelectorAll('iframe[src*="/embed/"]')) {
        const area = visibleArea(frame);
        const url = area && permalink(web(frame.src));
        if (url) videos.push({ url, title: frame.title || document.title, playing: false, last: 0, area });
      }
    }
    videos.sort((a, b) => b.playing - a.playing || b.last - a.last || b.area - a.area);
    const result = new Map();
    for (const { url, title, playing } of videos) {
      if (result.has(url)) continue;
      const target = new URL(url);
      result.set(url, {
        url, title: (title || "Video").replace(/\s+/g, " ").trim().slice(0, 220),
        source: site(target) || target.hostname, playing
      });
      if (result.size === 8) break;
    }
    return [...result.values()];
  }

  return { scan };
})();
