"use strict";
const publisher = (() => {
  const formats = new Set(("mp4 webm mov m4v mkv avi ogv mpg mpeg 3gp " +
    "mp3 wav m4a aac flac ogg oga opus weba m4b").split(" "));
  function mediaName(title, type) {
    if (!formats.has(type)) throw new Error("Medya biçimi desteklenmiyor.");
    const text = String(title || "").replace(/ - YouTube$/i, "")
      .replace(/\.(\w+)$/i,(part,ext)=>formats.has(ext.toLowerCase()) ? "" : part)
      .replace(/[\x00-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069<>:"/\\|?*]/g," ")
      .replace(/\s+/g," ").trim();
    const name = [...text].slice(0,105).join("").replace(/^[. ]+|[. ]+$/g,"");
    return "idmLite - " + (name || "Medya") + "." + type;
  }
  return {mediaName};
})();
if (typeof module !== "undefined") module.exports = publisher;
