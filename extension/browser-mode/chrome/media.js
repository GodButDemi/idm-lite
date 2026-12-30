// Run once in Chrome's isolated world. Read declared media only, without
// starting playback, probing URLs or asking the site for additional data.
(() => {
  const video = new Set("mp4 webm mov m4v mkv avi ogv mpg mpeg 3gp".split(" "));
  const audio = new Set("mp3 wav m4a aac flac ogg oga opus weba m4b".split(" "));
  const mimeTypes = new Map(Object.entries({
    "video/mp4":"mp4", "video/webm":"webm", "video/quicktime":"mov",
    "video/x-m4v":"m4v", "video/x-matroska":"mkv", "video/x-msvideo":"avi",
    "video/ogg":"ogv", "video/mpeg":"mpeg", "video/3gpp":"3gp",
    "audio/mpeg":"mp3", "audio/mp3":"mp3", "audio/wav":"wav", "audio/x-wav":"wav",
    "audio/mp4":"m4a", "audio/x-m4a":"m4a", "audio/aac":"aac", "audio/flac":"flac",
    "audio/x-flac":"flac", "audio/ogg":"ogg", "audio/opus":"opus", "audio/webm":"weba"
  }));
  const youtube = new Set(["www.youtube.com","youtube.com","www.youtube-nocookie.com","youtube-nocookie.com"]);
  const files = [], embeds = [], playerSources = new Set(), listed = new Set();

  function web(raw) {
    if (!raw || raw.length > 8192 || /[\x00-\x1f\\]/.test(raw)) return;
    try {
      const url = new URL(raw,document.baseURI);
      if (!["https:","http:"].includes(url.protocol) || url.username || url.password) return;
      url.hash = "";
      if (url.href.length <= 8192) return url;
    } catch { /* Ignore invalid declarations. */ }
  }

  function clean(value) {
    return (value || "").replace(/[\x00-\x1f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/g," ")
      .replace(/\s+/g," ").trim().slice(0,160);
  }
  const label = el => clean(el.title || el.getAttribute("aria-label"));
  function visible(el) {
    if (el.closest('[hidden],[aria-hidden="true"],[data-ad-slot]')) return false;
    // Custom audio players frequently render their own controls. A native
    // audio element without 'controls' has no layout box even when available.
    if (el.localName === "audio" && !el.controls) return true;
    return el.paused === false || !el.checkVisibility ||
      el.checkVisibility({opacityProperty:true,visibilityProperty:true});
  }

  function source(raw, element, player) {
    const url = web(raw);
    if (!url) return;
    let leaf;
    try { leaf = decodeURIComponent(url.pathname.split("/").pop()); }
    catch { return; }
    if (/[/\\\x00-\x1f]/.test(leaf)) return;
    const mime = (element.getAttribute("type") || "").split(";")[0].trim().toLowerCase();
    if (mime && !mimeTypes.has(mime) && mime !== "application/octet-stream") return;
    // A declared media MIME can describe an extensionless URL. It must not
    // turn a script, playlist, chunk or executable into a download candidate.
    const type = leaf.includes(".") ? leaf.split(".").pop().toLowerCase() : mimeTypes.get(mime);
    if (!video.has(type) && !audio.has(type)) return;
    let kind = audio.has(type) ? "audio" : "video";
    if (["mp4","webm","ogg"].includes(type)) {
      kind = player?.localName || (mimeTypes.has(mime) ? mime.split("/")[0] : kind);
    }
    const title = leaf.includes(".") ? clean(leaf.slice(0,leaf.lastIndexOf("."))) : "";
    return {url:url.href,kind,type,title,width:0,height:0,seconds:0};
  }

  function dimensions(file, element) {
    for (const key of ["data-quality","label","res","height"]) {
      const text = element.getAttribute(key);
      if (!text) continue;
      if (/\b[48]k\b/i.test(text)) {
        file.height = /\b8k\b/i.test(text) ? 4320 : 2160;
        return;
      }
      const match = text.match(/\b(?:(\d{2,5})\s*[x×]\s*)?(\d{2,5})(?:p\d*)?\b/i);
      if (match) {
        file.height = Number(match[2]);
        file.width = Number(match[1]) || 0;
        return;
      }
    }
  }
  function addPlayer(player) {
    const candidates = [];
    function add(raw, element) {
      const file = source(raw,element,player);
      if (!file) return;
      playerSources.add(file.url);
      if (raw === player.currentSrc && player.videoHeight) {
        file.height = player.videoHeight;
        file.width = player.videoWidth || 0;
      } else if (element !== player) dimensions(file,element);
      candidates.push(file);
    }
    add(player.currentSrc,player);
    add(player.src,player);
    for (const child of player.querySelectorAll("source[src]")) add(child.src,child);

    if (!candidates.length || player.srcObject || player.mediaKeys || player.duration === Infinity || player.error) return;
    const file = candidates.sort((a,b)=>b.height-a.height || b.width-a.width)[0];
    if (listed.has(file.url)) return;
    file.title = label(player) || file.title || clean(document.title);
    if (Number.isFinite(player.duration) && player.duration>0) file.seconds = player.duration;
    files.push(file);
    listed.add(file.url);
  }

  function addLink(link) {
    const file = source(link.href,link);
    if (!file || listed.has(file.url) || playerSources.has(file.url) || !visible(link)) return;
    const text = clean(link.textContent?.slice(0,512));
    const descriptive = !/^(?:indir|download|https?:\/\/.*)$/i.test(text);
    file.title = label(link) || (descriptive && text) || file.title || clean(document.title);
    files.push(file);
    listed.add(file.url);
  }

  function addEmbed(frame) {
    const url = web(frame.src);
    if (url?.protocol !== "https:" || url.port || !youtube.has(url.hostname)) return;
    const id = /^\/embed\/([A-Za-z0-9_-]{11})\/?$/.exec(url.pathname)?.[1];
    if (!id || listed.has(id) || !visible(frame)) return;
    const bounds = frame.getBoundingClientRect();
    if (bounds.width<80 || bounds.height<54) return;
    embeds.push({id,title:label(frame)});
    listed.add(id);
  }

  // A player below the fold may be the one the user came for. Prefer the
  // playing item first, while keeping DOM order among the remaining items.
  // Native players inside open web components are not returned by a document
  // query. Walk the accessible roots in one pass, including nested components.
  const roots = [document];
  for (const root of roots) {
    for (const element of root.querySelectorAll("*")) {
      if (element.shadowRoot && visible(element)) roots.push(element.shadowRoot);
    }
  }
  const all = selector => roots.flatMap(root => [...root.querySelectorAll(selector)]);
  const players = all("video, audio").filter(visible);
  players.sort((a,b)=>Number(b.paused===false)-Number(a.paused===false));
  for (const player of players) addPlayer(player);
  for (const frame of all("iframe[src]")) addEmbed(frame);
  for (const link of all("a[href]")) addLink(link);
  return {page:location.origin,files,embeds};
})()
