"use strict";
{
  // Only the extension version crosses into the form, in a fragment (never a tab URL).
  const version = chrome.runtime.getManifest().version;
  if (/^\d{1,5}(?:\.\d{1,5}){2,3}$/.test(version)) {
    const form = "https://godbutdemi.github.io/idm-lite/feedback/";
    for (const link of document.querySelectorAll("a[href]")) {
      if (link.href === form) link.href = form + "#chrome=" + version;
    }
  }
}
