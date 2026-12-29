"use strict";

// A single rule set shared by the popup, isolated content scripts and background.
const formats = (() => {
  const defaults = Object.freeze([
    "7z", "avi", "apk", "bz2", "csv", "doc", "docx", "epub", "exe", "flac", "gz", "iso", "m4a",
    "mkv", "mov", "mp3", "mp4", "msi", "msix", "ogg", "pdf", "ppt", "pptx", "rar", "tar", "tgz",
    "wav", "webm", "wmv", "xls", "xlsx", "xz", "zip"
  ]);

  function parse(text) {
    const entries = text.split(/[\s,;]+/).filter(Boolean)
      .map(part => part.toLowerCase().replace(/^\*?\./, ""));
    const unique = [...new Set(entries)];
    if (!unique.length || unique.length > 128 ||
        unique.some(part => !/^[a-z0-9][a-z0-9_-]{0,15}(?:\.[a-z0-9][a-z0-9_-]{0,15}){0,2}$/.test(part))) return null;
    return unique;
  }

  function matches(list, url, filename) {
    const target = typeof filename === "string" && filename ? filename : url?.pathname;
    if (!target || !Array.isArray(list)) return false;
    let leaf = target.split(/[\\/]/).pop();
    if (!filename) {
      try { leaf = decodeURIComponent(leaf); }
      catch { return false; }
    }
    leaf = leaf.toLowerCase();
    return list.some(ext => leaf.endsWith("." + ext));
  }
  function cookieOrigin(url) {
    if (!url || url.username || url.password) return null;
    if (url.protocol === "https:" || (url.protocol === "http:" &&
        ["localhost", "127.0.0.1", "[::1]"].includes(url.hostname))) return url.origin;
    return null;
  }
  return { defaults, parse, matches, cookieOrigin };
})();
