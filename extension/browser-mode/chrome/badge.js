"use strict";
// Use the browser's own download state. The popup may close before completion.
chrome.downloads.onChanged.addListener(async ({id, state}) => {
  if (!["complete","interrupted"].includes(state?.current)) return;
  const [item] = await chrome.downloads.search({id});
  if (item?.byExtensionId !== chrome.runtime.id) return;
  const ok = state.current === "complete";
  await chrome.action.setBadgeBackgroundColor({ color: ok ? "#1C755B" : "#AD384B" });
  await chrome.action.setBadgeText({ text: ok ? "✓" : "!" });
});

chrome.runtime.onMessage.addListener((message,sender,reply)=>{
  if(message.type!=="openDirect" || sender.id!==chrome.runtime.id || sender.frameId!==0 ||
     !sender.tab?.active || !sender.url?.startsWith("https://www.youtube.com/watch?")) return;
  chrome.action.openPopup().then(()=>reply(true),()=>reply(false));
  return true;
});
