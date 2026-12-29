// Optional MV3 integration test. Run with playwright-core and Playwright Chromium.
"use strict";
const { test } = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const os = require("node:os");
const { createServer } = require("node:http");
const { once } = require("node:events");
const path = require("node:path");
const { chromium } = require("playwright-core");

// Installed only in the temporary extension. No desktop host or browser session is used.
function receiver() {
  globalThis.received = [];
  chrome.runtime.connectNative = () => {
    let reply;
    return {
      onMessage: { addListener(fn) { reply = fn; } },
      onDisconnect: { addListener() {} }, disconnect() {},
      postMessage(msg) {
        if (msg.type === "addDownload") globalThis.received.push(msg);
        queueMicrotask(() => reply({ requestId: msg.requestId, protocolVersion: 2,
          ok: true, appRunning: true, downloads: [] }));
      }
    };
  };
}

function makeVideo() {
  // Generate a seekable, known-duration VP8 fixture without any external media.
  return require("node:child_process").execFileSync(process.env.IDMLITE_TEST_FFMPEG || "ffmpeg", [
    "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc2=size=320x180:rate=16",
    "-t", "3", "-an", "-c:v", "libvpx", "-deadline", "realtime", "-f", "webm", "pipe:1"
  ], { windowsHide: true, timeout: 10000 });
}

test("Chromium MV3 hands off the playing video and lists only distinct files", { timeout: 45000 }, async t => {
  const temp = await fs.realpath(os.tmpdir());
  const work = await fs.mkdtemp(path.join(temp, "idmLite-video-"));
  const folder = path.join(work, "extension");
  let context;
  t.after(async () => {
    await context?.close();
    assert.equal(path.dirname(await fs.realpath(work)), temp);
    await fs.rm(work, { recursive: true, maxRetries: 3 });
  });
  await fs.cp(path.resolve(__dirname, "../../extension/chrome"), folder, { recursive: true });
  const file = path.join(folder, "manifest.json");
  const manifest = JSON.parse(await fs.readFile(file, "utf8"));
  manifest.background.service_worker = "local-test.js";
  manifest.host_permissions = ["http://127.0.0.1/*"];
  for (const script of manifest.content_scripts) script.matches = manifest.host_permissions;
  await fs.writeFile(file, JSON.stringify(manifest));
  await fs.writeFile(path.join(folder, "local-test.js"), "(" + receiver + ')();\nimportScripts("background.js");');
  context = await chromium.launchPersistentContext(path.join(work, "profile"), {
    channel: "chromium", headless: true, chromiumSandbox: true,
    args: ["--disable-extensions-except=" + folder, "--load-extension=" + folder]
  });
  context.setDefaultTimeout(8000);
  const worker = context.serviceWorkers()[0] || await context.waitForEvent("serviceworker");
  const page = await context.newPage();
  const nav = Array.from({ length: 620 }, (_, n) => '<a href="/watch?v=' + n + '">Menu</a>').join("");
  let bytes;
  const server = createServer((req, res) => {
    if (req.url === "/fixture") {
      res.writeHead(200, { "Content-Type": "text/html; charset=utf-8" });
      return res.end('<title>Yerel video denemesi</title><video muted loop width="320" height="180"></video>' + nav +
        '<a href="/book.pdf">Kullanım rehberi</a><a href="/book.pdf#1">Copy</a><a href="/clip.webm">Clip</a>');
    }
    if (!bytes || req.url !== "/clip.webm") return res.writeHead(404).end();
    const range = /^bytes=(\d+)-(\d*)$/.exec(req.headers.range);
    const start = range ? Number(range[1]) : 0;
    const end = range?.[2] ? Math.min(Number(range[2]), bytes.length - 1) : bytes.length - 1;
    if (start > end) return res.writeHead(416).end();
    if (range) res.setHeader("Content-Range", "bytes " + start + "-" + end + "/" + bytes.length);
    res.writeHead(range ? 206 : 200, {
      "Content-Type": "video/webm", "Content-Length": end - start + 1, "Accept-Ranges": "bytes"
    });
    res.end(bytes.subarray(start, end + 1));
  });
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(() => server.close());
  const base = "http://127.0.0.1:" + server.address().port + "/";
  const clip = base + "clip.webm";
  await page.goto(base + "fixture");
  bytes = makeVideo();
  assert.ok(bytes.length);
  await page.evaluate(url => {
    const video = document.querySelector("video");
    video.src = url;
    return video.play();
  }, clip);
  await page.waitForFunction(() => document.querySelector("video").currentTime > 0);
  t.diagnostic("Chromium " + context.browser().version() + " · playing synthetic WebM, " + bytes.length + " bytes");

  // Headless Chromium does not always expose toolbar bubbles as Playwright pages.
  // In that case open the unmodified popup document in an inactive tab so it
  // queries the same active fixture tab as a toolbar click.
  const bubble = context.waitForEvent("page", { timeout: 2500 }).catch(() => null);
  await worker.evaluate(() => chrome.action.openPopup?.()).catch(() => {});
  let popup = await bubble;
  if (!popup) {
    const next = context.waitForEvent("page");
    await worker.evaluate(() => chrome.tabs.create({ active: false, url: chrome.runtime.getURL("popup.html") }));
    popup = await next;
    t.diagnostic("Toolbar bubble unavailable; loaded the packaged popup.html in an inactive tab");
  }
  await popup.waitForURL("**/popup.html");
  await popup.getByText(/Şimdi oynatılıyor/).waitFor();
  if (process.env.IDMLITE_TEST_SCREENSHOTS === "1") {
    await fs.mkdir("TestResults", { recursive: true });
    await popup.locator("body").screenshot({ path: "TestResults/video-popup.png" });
  }
  await popup.getByRole("button", { name: "En iyi kalitede indir" }).click();
  await popup.getByText("idmLite’a aktarıldı").waitFor();
  const messages = await worker.evaluate(() => globalThis.received);
  assert.equal(messages.length, 1);
  const [message] = messages;
  assert.equal(message.type, "addDownload");
  assert.equal(message.video, true);
  assert.equal(message.url, clip);
  assert.equal(message.finalUrl, clip);
  assert.equal(message.suggestedFilename, "Yerel video denemesi");
  assert.equal(Object.hasOwn(message, "cookieHeader"), false);
  t.diagnostic("MV3 → test receiver: video=true " + clip);
  const next = context.waitForEvent("page");
  await popup.locator("#links").click();
  const files = await next;
  await files.waitForURL("**/links.html?tab=*");
  await files.locator("#results li").first().waitFor();
  assert.deepEqual(await files.locator("#results small").allTextContents(), [base + "book.pdf"]);
  assert.equal(await files.locator("#videos li").count(), 1);
  if (process.env.IDMLITE_TEST_SCREENSHOTS === "1") {
    await files.setViewportSize({ width: 860, height: 440 });
    await files.screenshot({ path: "TestResults/video-files.png" });
  }
  t.diagnostic("620 navigation links excluded, one unique PDF and one separate video");
});
