// Real MV3 download events in Chrome for Testing. The desktop side is a test
// double: this verifies capture and cancellation ONLY, not a desktop download.
// Install Playwright's Chromium build with 'playwright install chromium --no-shell'.
"use strict";
const { test } = require("node:test");
const assert = require("node:assert/strict");
const { fork } = require("node:child_process");
const { createInterface } = require("node:readline");
const fs = require("node:fs/promises");
const path = require("node:path");
const os = require("node:os");
const { setTimeout: delay } = require("node:timers/promises");
const { chromium } = require("playwright-core");
const { once } = require("node:events");
const usedProfiles = new Set();
const publicMarker = "oturum=ABC123";

async function startLocal(t) {
  const fixture = fork(path.resolve(__dirname, "../../scripts/browser-fixture.mjs"), [], {
    env: { ...process.env, IDMLITE_TEST_PORT: "0", IDMLITE_VERIFY_LOCAL_MARKER: "1" },
    silent: true, windowsHide: true
  });
  t.after(() => { if (fixture.exitCode === null) fixture.kill(); });
  const output = createInterface({ input: fixture.stdout });
  const { value: line } = await output[Symbol.asyncIterator]().next();
  output.close();
  const match = /^http:\/\/127\.0\.0\.1:(\d+)\/start /.exec(line);
  assert.ok(match, "Local fixture missing");
  return { origin: "http://127.0.0.1:" + match[1], fixture };
}

async function verifyProfile(t, session, profile) {
  // launchPersistentContext supplies this flag. Do not pass it twice.
  const result = await session.send("Browser.getBrowserCommandLine");
  const prefix = "--user-data-dir=";
  const dirs = result.arguments.filter(arg => arg.startsWith(prefix));
  assert.equal(dirs.length, 1, "Expected exactly one --user-data-dir");
  const normalize = async dir => {
    const absolute = await fs.realpath(dir);
    return process.platform === "win32" ? absolute.toLowerCase() : absolute;
  };
  const actual = await normalize(dirs[0].slice(prefix.length));
  assert.ok(actual === await normalize(profile), "Chrome did not use the temporary profile");
  assert.equal(usedProfiles.has(actual), false, "Chrome profile reused");
  usedProfiles.add(actual);
  t.diagnostic("Verified --user-data-dir (temporary): " + path.basename(path.dirname(profile)) + "/profile");
}

// Runs only in the isolated test extension, before the shipped background.js.
// There is no native host or network transport in this double. The only accepted
// download is the local fixture. Only return match flags to the test runner.
function installLocalReceiver(expectedUrl, accept, expectedMarker) {
  globalThis.observations = [];
  globalThis.pings = 0;
  chrome.runtime.connectNative = function (name) {
    if (name !== "com.idmlite.bridge") throw new Error("unexpected host");
    let listener;
    return {
      onMessage: { addListener(fn) { listener = fn; } },
      onDisconnect: { addListener() {} },
      disconnect() {},
      postMessage(message) {
        if (message.type === "ping") globalThis.pings++;
        const isTarget = message.type === "addDownload" &&
          message.url === expectedUrl && message.finalUrl === expectedUrl;
        const matches = isTarget && Object.hasOwn(message, "cookieHeader") &&
          message.cookieHeader === expectedMarker;
        if (message.type === "addDownload") {
          globalThis.observations.push({
            type: message.type, targetMatches: isTarget,
            markerMatches: matches, truncated: message.cookieTruncated ?? false,
            bytes: message.totalBytes
          });
        }
        queueMicrotask(() => listener({
          requestId: message.requestId, protocolVersion: 2, appRunning: true,
          ok: message.type === "ping" || (accept && matches)
        }));
      }
    };
  };
}

async function capture(t, route, { optIn = true, accept = true, control = false, share = true } = {}) {
  const { origin, fixture } = await startLocal(t);
  const endpoint = control ? "/no-cookie" : "/echo-cookie";
  const url = origin + endpoint;
  const browserMarker = route === "/set-httponly" ? publicMarker : "";
  const expected = share ? browserMarker : "";
  const source = path.resolve(__dirname, "../../extension/chrome");
  const temp = await fs.realpath(os.tmpdir());
  const work = await fs.mkdtemp(path.join(temp, "idmLite-capture-"));
  t.after(async () => {
    const resolved = await fs.realpath(work);
    assert.equal(path.dirname(resolved), temp);
    assert.equal(resolved, work);
    await fs.rm(resolved, { recursive: true, maxRetries: 3 });
  });
  const folder = path.join(work, "extension");
  const downloads = path.join(work, "downloads");
  const manifest = JSON.parse(await fs.readFile(path.join(source, "manifest.json"), "utf8"));
  assert.equal(manifest.background.service_worker, "background.js");
  await fs.mkdir(downloads);
  await fs.cp(source, folder, { recursive: true });
  manifest.background.service_worker = "local-test.js";
  // Restrict this throwaway extension to the loopback fixture.
  manifest.host_permissions = ["http://127.0.0.1/*"];
  for (const script of manifest.content_scripts) script.matches = manifest.host_permissions;
  await fs.writeFile(path.join(folder, "manifest.json"), JSON.stringify(manifest));
  await fs.writeFile(path.join(folder, "local-test.js"), '"use strict";\n(' +
    installLocalReceiver.toString() + ')(...' + JSON.stringify([url, accept, expected]) +
    ');\nimportScripts("background.js");\n');
  assert.deepEqual(await fs.readFile(path.join(folder, "background.js")),
                   await fs.readFile(path.join(source, "background.js")));

  const profile = path.join(work, "profile");
  await fs.mkdir(profile);
  await fs.mkdir(path.join(profile, "Default"));
  await fs.writeFile(path.join(profile, "Default", "Preferences"), JSON.stringify({
    download: { default_directory: downloads, prompt_for_download: false }
  }));
  const context = await chromium.launchPersistentContext(profile, {
    channel: "chromium", headless: true, chromiumSandbox: true,
    acceptDownloads: true, downloadsPath: downloads,
    args: ["--enable-automation", "--disable-extensions-except=" + folder, "--load-extension=" + folder]
  });
  try {
    // Use Chrome's own filename negotiation. Playwright's automatic download
    // handler otherwise names the file itself and bypasses extension selection.
    const session = await context.browser().newBrowserCDPSession();
    await verifyProfile(t, session, profile);
    await session.send("Browser.setDownloadBehavior", { behavior: "default" });
    const worker = context.serviceWorkers().find(w => w.url().endsWith("/local-test.js")) ||
      await context.waitForEvent("serviceworker", {
        predicate: w => w.url().endsWith("/local-test.js"), timeout: 12000
      });
    t.diagnostic("Chrome for Testing " + context.browser().version() + " · " + worker.url());
    const ready = await worker.evaluate(async ({enabled, origins}) => {
      // fixture.txt is outside production defaults. Only this disposable profile opts in.
      if (enabled) await chrome.storage.local.set({ extensions: ["txt"], cookieOrigins: origins });
      return { listening: chrome.downloads.onDeterminingFilename.hasListeners(), pings: globalThis.pings };
    }, { enabled: optIn, origins: share ? [origin] : [] });
    t.diagnostic("Worker ready: " + JSON.stringify(ready));
    assert.ok(ready.listening && ready.pings > 0);
    const page = await context.newPage();
    assert.equal((await page.goto(origin + route)).status(), 200);
    const [[echo]] = await Promise.all([
      once(fixture, "message", { signal: AbortSignal.timeout(12000) }),
      page.getByRole("link", {
        name: control ? "Çerezsiz dosyayı indir" : "Deneme dosyasını indir", exact: true
      }).click({ timeout: 12000 })
    ]);
    assert.deepEqual(echo, { type: "fixture-echo", path: endpoint, markerState: browserMarker ? "exact" : "absent" });
    t.diagnostic("Loopback server " + endpoint + " GET: HTTP Cookie=" +
      (browserMarker ? JSON.stringify(publicMarker) : "<absent>"));
    let state;
    for (let attempt = 0; attempt < 100; attempt++) {
      state = await worker.evaluate(async target => {
        const items = await chrome.downloads.search({ url: target });
        return {
          handoffs: globalThis.observations,
          downloads: items.map(item => ({ state: item.state, error: item.error }))
        };
      }, url);
      if (state.downloads.some(d => d.state !== "in_progress")) break;
      await delay(100);
    }
    assert.equal(state.handoffs.length, optIn ? 1 : 0);
    if (optIn) {
      const [handoff] = state.handoffs;
      assert.equal(handoff.targetMatches, true);
      assert.equal(handoff.markerMatches, true, "Missing field or unexpected fixture value [redacted]");
      assert.equal(handoff.truncated, false);
      assert.equal(handoff.bytes, Buffer.byteLength(browserMarker));
      // Display the public constant only after strict equality, never the incoming header.
      t.diagnostic("MV3 → test receiver: addDownload.cookieHeader=" + JSON.stringify(expected) +
        " (exact match, " + endpoint + ")");
    } else {
      assert.deepEqual(state.handoffs, []);
      t.diagnostic("MV3 → test receiver: no addDownload, no cookieHeader");
    }
    t.diagnostic("Chrome download: " + JSON.stringify(state.downloads));
    assert.equal(state.downloads.length, 1);
    if (!optIn || !accept) {
      assert.equal(state.downloads[0].state, "complete");
      assert.deepEqual(await fs.readdir(downloads), ["fixture.txt"]);
      assert.equal((await fs.stat(path.join(downloads, "fixture.txt"))).size, 0);
      return;
    }
    assert.equal(state.downloads[0].state, "interrupted");
    assert.equal(state.downloads[0].error, "USER_CANCELED");
    for (let i = 0; i < 25 && (await fs.readdir(downloads)).length; i++) await delay(60);
    assert.deepEqual(await fs.readdir(downloads), []);
  } finally {
    await context.close();
  }
}

for (const route of ["/set-httponly", "/start"]) {
  test("MV3 captures /echo-cookie from " + route + " and cancels after a mock native ACK",
    { timeout: 50000 }, t => capture(t, route));
}
test("MV3 sends an empty field on /no-cookie after a fresh start", { timeout: 45000 },
  t => capture(t, "/start", { control: true }));
test("MV3 leaves the HttpOnly marker in Chrome when site consent is off", { timeout: 45000 },
  t => capture(t, "/set-httponly", { share: false }));
test("MV3 skips fixture.txt with default file types", { timeout: 45000 },
  t => capture(t, "/start", { optIn: false }));
test("MV3 does not cancel after the test receiver declines the handoff", { timeout: 45000 },
  t => capture(t, "/start", { accept: false }));
