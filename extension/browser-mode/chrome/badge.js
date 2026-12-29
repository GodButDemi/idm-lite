"use strict";
// Only the extension's popup can authorize one session lookup in the progress tab.
// A bookmarked URL, content script or repeated use must not enable a session.
const tickets=new Map();
chrome.runtime.onMessage.addListener((m,sender,reply)=>{
  if (sender.id!==chrome.runtime.id || sender.tab?.incognito ||
      !/^[\w-]{11}$/.test(m?.id ?? "") || !/^(pair|stream)-\d+-\d+$/.test(m?.quality ?? "")) return;
  const key=m.id+"/"+m.quality;
  if (m.type==="prepareSession" && sender.url===chrome.runtime.getURL("popup.html")) {
    const ticket=crypto.randomUUID();
    tickets.set(ticket,{key,expires:Date.now()+30000});
    setTimeout(()=>tickets.delete(ticket),30000);
    reply(ticket);
  } else if (m.type==="consumeSession" && sender.url?.startsWith(chrome.runtime.getURL("save.html?"))) {
    const entry=tickets.get(m.ticket);
    tickets.delete(m.ticket);
    reply(entry?.key===key && entry.expires>Date.now());
  }
});

// Use the browser's own download state. The popup may close before completion.
chrome.downloads.onChanged.addListener(async ({id, state}) => {
  if (!["complete","interrupted"].includes(state?.current)) return;
  const [item] = await chrome.downloads.search({id});
  if (item?.byExtensionId !== chrome.runtime.id) return;
  const ok = state.current === "complete";
  await chrome.action.setBadgeBackgroundColor({ color: ok ? "#1C755B" : "#AD384B" });
  await chrome.action.setBadgeText({ text: ok ? "✓" : "!" });
});
