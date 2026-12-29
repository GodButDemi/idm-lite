"use strict";
const publisher = (() => {
  function link(value) {
    try {
      const url = new URL(value);
      if (url.protocol === "https:" && !url.username && !url.password && !url.port) return url;
    } catch { /* Invalid link in a description. */ }
  }
  function direct(value, page) {
    const url = link(value);
    const source = link(page);
    if (!url || !source || url.origin !== source.origin || url.search ||
        !/\.(mp4|webm|mov)$/i.test(url.pathname)) return;
    url.hash = "";
    return url.href;
  }
  function filename(title, href) {
    const ext = link(href)?.pathname.match(/\.(mp4|webm|mov)$/i)?.[0];
    if (!ext) throw new Error("Video biçimi desteklenmiyor.");
    const part = String(title).replace(/ - YouTube$/i, "").replace(/\.(mp4|webm|mov)$/i, "")
      .replace(/[\x00-\x1F\u007f\u202a-\u202e\u2066-\u2069<>:"/\\|?*]/g, " ")
      .replace(/\s+/g, " ").trim().slice(0,110).replace(/^[. ]+|[. ]+$/g, "");
    return ("idmLite - " + (part || "Video") + ext.toLowerCase());
  }
  return {direct, filename};
})();
if (typeof module !== "undefined") module.exports = publisher;
