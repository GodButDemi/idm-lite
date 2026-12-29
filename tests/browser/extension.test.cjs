"use strict";
const test = require("node:test");
const assert = require("node:assert/strict");
const crypto = require("node:crypto");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.resolve(__dirname, "../../extension");
const read = (browser, file) => fs.readFileSync(path.join(root, browser, file), "utf8");
const formatScript = read("chrome", "formats.js");
const manifest = JSON.parse(read("chrome", "manifest.json"));
const firefoxManifest = JSON.parse(read("firefox", "manifest.json"));

test("stable Chromium key, Gecko ID, host access and matching portable files", () => {
  const key = Buffer.from(manifest.key, "base64");
  assert.equal(crypto.createPublicKey({ key, format: "der", type: "spki" }).asymmetricKeyType, "rsa");
  const id = crypto.createHash("sha256").update(key).digest("hex").slice(0, 32)
    .replace(/./g, digit => "abcdefghijklmnop"[parseInt(digit, 16)]);
  assert.equal(id, "dedgkbcnjbhkjanolgffmdmjlamefpnc");
  assert.equal(firefoxManifest.browser_specific_settings.gecko.id, "idmlite@idmlite.local");
  assert.equal(manifest.background.service_worker, "background.js");
  assert.deepEqual(firefoxManifest.background.scripts, ["formats.js", "background.js"]);
  assert.equal(manifest.version, "0.12.1");
  const common = ["contextMenus", "downloads", "nativeMessaging", "storage", "activeTab", "notifications"];
  for (const m of [manifest, firefoxManifest]) {
    assert.equal(m.manifest_version, 3);
    assert.equal(m.version, manifest.version);
    assert.deepEqual(m.content_scripts[0].js, ["formats.js", "media.js", "content.js"]);
    assert.deepEqual(m.host_permissions, ["<all_urls>"]);
    const permissions = [...common, "cookies"];
    assert.deepEqual([...m.permissions].sort(), permissions.sort());
    assert.deepEqual(m.optional_permissions ?? [], []);
    assert.deepEqual(m.optional_host_permissions ?? [], []);
  }
  const files = browser => fs.readdirSync(path.join(root, browser)).sort();
  assert.deepEqual(files("chrome"), files("firefox"));
  for (const name of files("chrome")) {
    // Both browser-specific entry points must parse. Shared assets must be identical.
    if (name.endsWith(".js")) {
      for (const browser of ["chrome", "firefox"]) new vm.Script(read(browser, name));
    }
    if (name !== "manifest.json") {
      assert.deepEqual(...["chrome", "firefox"].map(b => fs.readFileSync(path.join(root, b, name))), name);
    }
  }
});

function event() {
  const listeners = [];
  return {
    addListener: fn => listeners.push(fn),
    emit(...args) { return listeners.map(fn => fn(...args))[0]; }
  };
}

const flush = () => new Promise(resolve => setImmediate(resolve));
const base = "test-extension://id/";
const sample = {
  id: 1, state: "in_progress", filename: "C:\\Downloads\\ödev.zip",
  url: "https://example.org/download", finalUrl: "https://cdn.example.org/ödev.zip?token=hidden",
  referrer: "https://example.org/source", totalBytes: 8734, mime: "application/zip"
};

// Feed real background listeners reproducible native/browser events without a browser profile.
function start({ firefox = false, local = {}, missing = false, syntheticRows = [], cookieError = false } = {}) {
  const reads = [], logs = [];
  const requests = [], actions = [], warnings = [], tabs = [], icons = [], ports = [];
  const messages = [], cleared = [];
  const timers = new Map();
  const downloads = {
    [firefox ? "onCreated" : "onDeterminingFilename"]: event(),
    pause: async id => actions.push("pause:" + id),
    resume: async id => actions.push("resume:" + id),
    cancel: async id => actions.push("cancel:" + id)
  };
  const api = {
    runtime: {
      id: "id", getURL: name => base + name, getManifest: () => manifest,
      onMessage: event(), onInstalled: event(),
      connectNative(host) {
        assert.equal(host, "com.idmlite.bridge");
        if (missing) throw Error("host unavailable");
        const port = {
          onMessage: event(), onDisconnect: event(),
          postMessage: message => requests.push(message),
          disconnect() { port.onDisconnect.emit(); }
        };
        ports.push(port);
        return port;
      }
    },
    notifications: {
      onClicked: event(),
      create: async (id, details) => { warnings.push(id); messages.push(details.message); },
      clear: async id => cleared.push(id)
    },
    action: { setTitle() {}, setIcon: icon => icons.push(icon) },
    storage: { local: {
      get: async defaults => ({ ...defaults, ...local }),
      set: async values => Object.assign(local, values)
    } },
    downloads, tabs: { create: async ({ url }) => tabs.push(url) },
    contextMenus: { onClicked: event() }
  };

  // In-memory fixtures only. The VM has no browser profile or native process.
  api.cookies = { getAll: async query => {
    reads.push(structuredClone(query));
    if (cookieError) throw Error("test-only-private-error");
    return [...syntheticRows];
  } };
  const background = vm.createContext({
    console: { log: (...args) => logs.push(args.join(" ")), warn: (...args) => logs.push(args.join(" ")) },
    [firefox ? "browser" : "chrome"]: api,
    URL, TextEncoder, navigator: { userAgent: "browser-agent" },
    setTimeout(fn, ms) { timers.set(fn, ms); return fn; },
    clearTimeout: key => timers.delete(key),
    OffscreenCanvas: class {
      getContext() {
        return { beginPath() {}, arc() {}, fill() {}, fillRect() {}, getImageData: () => "red" };
      }
    }
  });

  if (firefox) {
    for (const script of firefoxManifest.background.scripts) vm.runInContext(read("firefox", script), background);
  } else {
    background.importScripts = script => vm.runInContext(read("chrome", script), background);
    vm.runInContext(read("chrome", manifest.background.service_worker), background);
  }
  return {
    local, actions, requests, warnings, messages, cleared, tabs, icons, ports, reads, logs,
    reply(request, ok = true, appRunning = true, extra = {}) {
      ports.at(-1).onMessage.emit({ requestId: request.requestId, protocolVersion: 2, ok, appRunning, ...extra });
    },
    download(extra = {}) {
      const item = { ...sample, ...extra };
      if (firefox) downloads.onCreated.emit(item);
      else assert.equal(downloads.onDeterminingFilename.emit(item, () => actions.push("suggest:" + item.id)), true);
    },
    clickWarning() { api.notifications.onClicked.emit(warnings[0]); },
    contextClick(linkUrl) {
      api.contextMenus.onClicked.emit({ menuItemId: "download", pageUrl: sample.referrer, linkUrl });
    },
    async tick(ms) {
      const timer = [...timers].find(([, delay]) => delay === ms)?.[0];
      assert.ok(timer, "expected timer " + ms);
      timers.delete(timer);
      timer();
      await flush();
    },
    message(data, url = base + "popup.html") {
      return new Promise(resolve => api.runtime.onMessage.emit(data, { id: "id", url }, resolve));
    }
  };
}

test("passive startup ping, 5s heartbeat and acknowledgement before Chromium cancel", async () => {
  const x = start();
  assert.equal(x.requests[0].type, "ping");
  assert.equal(x.requests[0].protocolVersion, 2);
  x.reply(x.requests[0], true, false);
  await flush();
  assert.equal((await x.message({ action: "status" })).appRunning, false);
  await x.tick(5000);
  x.reply(x.requests[1], true, false);
  x.download();
  await flush();
  const message = x.requests.at(-1);
  assert.equal(message.type, "addDownload");
  assert.equal(message.url, sample.url);
  assert.equal(message.finalUrl, new URL(sample.finalUrl).href);
  assert.equal(message.suggestedFilename, "ödev.zip");
  assert.equal(message.referrer, sample.referrer);
  assert.equal(message.cookieHeader, "");
  assert.equal(message.userAgent, "browser-agent");
  assert.equal(message.contentType, "application/zip");
  assert.equal(message.totalBytes, sample.totalBytes);
  assert.deepEqual(x.actions, []);
  x.reply(message);
  await flush();
  assert.deepEqual(x.actions, ["cancel:1", "suggest:1"]);
  assert.equal(x.local.history[0].name, "ödev.zip");
  assert.ok(!JSON.stringify(x.local).includes("hidden"));
});

test("an empty cookie field is present on both browser handoffs, including after redirects", async () => {
  for (const firefox of [false, true]) {
    const x = start({ firefox });
    x.reply(x.requests[0]);
    x.download();
    await flush();
    const sent = x.requests.filter(request => request.type === "addDownload");
    assert.equal(sent.length, 1);
    assert.equal(sent[0].cookieHeader, "");
    assert.equal(sent[0].finalUrl, new URL(sample.finalUrl).href);
    x.reply(sent[0]);
    await flush();
    assert.ok(x.actions.includes("cancel:1"));
  }
});

const targetOrigin = new URL(sample.finalUrl).origin;
const syntheticRows = [{ name: "oturum", value: "ABC123", httpOnly: true },
  { name: "b", value: "2" }, { name: "c", value: "3" }];

test("video extension loopback delivery is not captured again by either desktop extension", async () => {
  for (const firefox of [false, true]) {
    const x = start({ firefox });
    x.reply(x.requests[0]);
    const url = "http://127.0.0.1:54321/" + "a".repeat(64);
    x.download({ url, finalUrl:url, byExtensionId:"video", filename:"Video.mp4" });
    await flush();
    assert.equal(x.requests.filter(r => r.type === "addDownload").length,0);
    assert.ok(!x.actions.some(a=>/^(pause|cancel):/.test(a)));
  }
});

for (const firefox of [false, true]) {
  const browserName = firefox ? "Firefox" : "Chromium";
  test(browserName + " reads only the opted-in final URL and keeps HttpOnly pairs out of storage and logs", async () => {
    const x = start({ firefox, local: { cookieOrigins: [targetOrigin] }, syntheticRows });
    x.reply(x.requests[0]);
    const store = firefox ? { cookieStoreId: "firefox-container-3" } : {};
    x.download({ ...store, cookieHeader: "injected=1", cookieTruncated: true });
    await flush();
    assert.deepEqual(x.reads, [{ url: new URL(sample.finalUrl).href,
      ...(firefox ? { storeId: store.cookieStoreId } : {}) }]);
    const sent = x.requests.at(-1);
    assert.equal(sent.cookieHeader, "oturum=ABC123; b=2; c=3");
    assert.equal(sent.cookieTruncated, false);
    assert.deepEqual(x.logs, ["[idmLite] cookie count: 3"]);
    x.reply(sent);
    await flush();
    assert.doesNotMatch(JSON.stringify([x.local, x.messages, x.logs]), /ABC123|injected/);
  });

  test(browserName + " retains capture when cookies are empty or the API fails", async () => {
    for (const cookieError of [false, true]) {
      const x = start({ firefox, cookieError, local: { cookieOrigins: [targetOrigin] } });
      x.reply(x.requests[0]);
      x.download();
      await flush();
      const sent = x.requests.at(-1);
      assert.equal(x.reads.length, 1);
      assert.equal(sent.cookieHeader, "");
      assert.equal(sent.cookieTruncated ?? false, false);
      assert.doesNotMatch(JSON.stringify(x.logs), /test-only-private-error/);
      x.reply(sent);
      await flush();
      assert.ok(x.actions.includes("cancel:1"));
    }
  });
}

test("no cookie reads without matching consent, on private/excluded downloads or for UI messages", async () => {
  for (const [local, item] of [
    [{}, {}], [{ cookieOrigins: ["https://example.org"] }, {}],
    [{ cookieOrigins: [targetOrigin + ":1234"] }, {}],
    [{ cookieOrigins: [targetOrigin] }, { incognito: true }],
    [{ cookieOrigins: [targetOrigin], enabled: false }, {}],
    [{ cookieOrigins: [targetOrigin], excluded: ["example.org"] }, {}],
    [{ cookieOrigins: ["http://cdn.example.org"] }, { finalUrl: "http://cdn.example.org/file.zip" }]
  ]) {
    const x = start({ local, syntheticRows });
    x.download({ ...item, cookieHeader: "injected=1" });
    await flush();
    assert.deepEqual(x.reads, []);
    assert.ok(!x.requests.some(m => m.cookieHeader));
  }
  const x = start({ local: { cookieOrigins: [targetOrigin] }, syntheticRows });
  const pending = x.message({ action: "download", url: sample.finalUrl, cookieHeader: "injected=1" });
  await flush();
  assert.deepEqual(x.reads, []);
  const req = x.requests.at(-1);
  assert.equal(req.cookieHeader, "");
  x.reply(req);
  assert.ok(await pending);
});

test("the full UTF-8 frame, not just header length, limits multibyte and escaped content", async () => {
  const rows = [{ name: "short", value: '"'.repeat(510), expirationDate: 1 },
    { name: "keep", value: "a".repeat(6350) }];
  const x = start({ local: { cookieOrigins: [targetOrigin] }, syntheticRows: rows });
  x.download({ filename: "測".repeat(400) + ".zip" });
  await flush();
  const sent = x.requests.at(-1);
  assert.equal(sent.type, "addDownload");
  assert.equal(sent.cookieTruncated, true);
  assert.equal(sent.cookieHeader, "keep=" + rows[1].value);
  assert.ok(Buffer.byteLength(JSON.stringify(sent)) <= 8192);
  const y = start({ local: { cookieOrigins: [targetOrigin] },
    syntheticRows: [{ name: "huge", value: "x".repeat(8000) }] });
  y.download();
  await flush();
  assert.equal(y.requests.at(-1).cookieHeader, "");
  assert.equal(y.requests.at(-1).cookieTruncated, true);
});

test("an oversized synthetic list flags truncation and omits the earliest expiry", async () => {
  const rows = [
    { name: "short", value: "x".repeat(1000), expirationDate: 100 },
    { name: "long", value: "y".repeat(3700), expirationDate: 300 },
    { name: "middle", value: "z".repeat(3700), expirationDate: 200 }
  ];
  const pair = row => row.name + "=" + row.value;
  assert.ok(Buffer.byteLength(rows.map(pair).join("; ")) > 8192);
  const x = start({ syntheticRows: rows, local: { cookieOrigins: ["http://127.0.0.1"] } });
  x.reply(x.requests[0]);
  x.download({ url: "http://127.0.0.1/test.zip", finalUrl: "" });
  await flush();
  const sent = x.requests.at(-1);
  assert.equal(sent.type, "addDownload");
  assert.equal(sent.cookieTruncated, true);
  assert.ok(!sent.cookieHeader.includes("short="));
  assert.ok(sent.cookieHeader === rows.slice(1).map(pair).join("; "));
  assert.ok(Buffer.byteLength(JSON.stringify(sent)) <= 8192);
  x.reply(sent);
  await flush();
  assert.deepEqual(x.actions, ["cancel:1", "suggest:1"]);
});

test("disabled, excluded by source or target, private, completed and unsupported downloads pass through", async () => {
  for (const [local, item] of [
    [{ enabled: false }, {}], [{ excluded: ["example.org"] }, {}],
    [{ excluded: ["cdn.example.org"] }, {}], [{ excluded: ["source.org"] }, { referrer: "https://sub.source.org" }],
    [{}, { url: "blob:https://example.org/foo" }], [{}, { finalUrl: "data:application/octet-stream,x" }],
    [{}, { state: "complete" }], [{}, { incognito: true }], [{}, { paused: true }],
    [{}, { url: "https://user:pass@example.org/file" }]
  ]) {
    const x = start({ local });
    x.download(item);
    await flush();
    assert.equal(x.requests.length, 1);
    assert.deepEqual(x.actions, ["suggest:1"]);
  }
});

test("two simultaneous downloads share one result for two seconds", async () => {
  const x = start();
  x.download();
  x.download({ id: 2, finalUrl: sample.finalUrl + "-rotated" });
  await flush();
  assert.equal(x.requests.length, 2);
  x.reply(x.requests[1]);
  await flush();
  x.download({ id: 3 });
  await flush();
  assert.equal(x.requests.length, 2);
  assert.deepEqual(x.actions.filter(a => a.startsWith("cancel")), ["cancel:1", "cancel:2", "cancel:3"]);
  await x.tick(2000);
  x.download({ id: 4 });
  await flush();
  assert.equal(x.requests.length, 3);
});

test("rejected duplicate requests leave both downloads intact and allow immediate retry", async () => {
  const x = start();
  x.reply(x.requests[0]);
  x.download();
  x.download({ id: 2 });
  await flush();
  assert.equal(x.requests.length, 2);
  x.reply(x.requests[1], false);
  await flush();
  assert.deepEqual(x.actions.sort(), ["suggest:1", "suggest:2"]);
  x.download({ id: 3 });
  await flush();
  assert.equal(x.requests.length, 3);
  x.reply(x.requests[2]);
  await flush();
  assert.deepEqual(x.actions.slice(2), ["cancel:3", "suggest:3"]);
});

test("Firefox pauses until the handoff, resumes on failure and cancels on success", async () => {
  for (const accepted of [true, false]) {
    const x = start({ firefox: true });
    x.download();
    await flush();
    assert.deepEqual(x.actions, ["pause:1"]);
    x.reply(x.requests[1], accepted);
    await flush();
    assert.deepEqual(x.actions, ["pause:1", accepted ? "cancel:1" : "resume:1"]);
    assert.equal(x.warnings.length, accepted ? 0 : 1);
  }
});

test("timeout leaves Chromium download intact, reconnects and warning opens native setup", async () => {
  const x = start();
  x.reply(x.requests[0]);
  x.download();
  await flush();
  await x.tick(8000);
  assert.deepEqual(x.actions, ["suggest:1"]);
  assert.equal(x.warnings.length, 1);
  await x.tick(3000);
  x.ports.at(-1).disconnect();
  await x.tick(3000);
  x.ports.at(-1).disconnect();
  assert.equal(x.icons[0].imageData, "red");
  assert.equal(x.warnings.length, 1);
  x.clickWarning();
  const setup = x.requests.at(-1);
  assert.equal(setup.type, "ping");
  assert.equal(setup.openSetup, true);
  x.reply(setup);
  await flush();
  assert.equal(x.icons.at(-1).path, manifest.icons);
  assert.equal(x.tabs.length, 0);
});

test("host launch failures warn once across retries and clear on recovery even with the app closed", async () => {
  for (const firefox of [false, true]) {
    const x = start({ firefox });
    // Native Messaging may return a port first, then fail before the first ping response.
    for (let i = 0; i < 3; i++) {
      x.ports.at(-1).disconnect();
      assert.equal((await x.message({ action: "status" })).connected, false);
      assert.equal(await x.message({ action: "list" }), false);
      await x.tick(3000);
    }
    assert.equal(x.warnings.length, 1);
    assert.match(x.messages[0], /başlatılamadı.*Eklenti kurulumu/);
    x.reply(x.requests.at(-1), true, false);
    assert.equal((await x.message({ action: "status" })).connected, true);
    assert.deepEqual(x.cleared, [x.warnings[0]]);
    x.ports.at(-1).disconnect();
    assert.equal(x.warnings.length, 2);
  }
});

test("missing host routes a warning click to local instructions and a setup link", async () => {
  const x = start({ missing: true });
  x.download();
  await flush();
  x.clickWarning();
  await flush();
  assert.equal(x.warnings.length, 1);
  assert.deepEqual(x.actions, ["suggest:1"]);
  assert.deepEqual(x.tabs, [base + "setup.html?open=1"]);
  assert.match(x.messages[0], /başlatılamadı.*Eklenti kurulumu/);
  assert.match(read("chrome", "setup.html"), /Akıllı Uygulama Denetimi/);
  assert.match(read("chrome", "setup.html"), /href="idmlite:\/\/setup"/);
  for (const search of ["", "?open=1", "?open=some-other-url"]) {
    let clicks = 0;
    vm.runInNewContext(read("chrome", "setup.js"), {
      location: { search },
      document: {
        getElementById(id) {
          assert.equal(id, "setup");
          return { click() { clicks++; } };
        }
      }
    });
    assert.equal(clicks, search === "?open=1" ? 1 : 0);
  }
});

test("large native messages are not sent and do not interrupt the download", async () => {
  const x = start();
  x.download({ url: "https://example.org/" + "a".repeat(8200) });
  await flush();
  assert.equal(x.requests.length, 1);
  assert.deepEqual(x.actions, ["suggest:1"]);
});

test("content scripts cannot request setup or bypass hover settings", async () => {
  const x = start({ local: { hover: false } });
  assert.equal(await x.message({ action: "setup" }, sample.referrer), false);
  assert.equal(await x.message({ action: "hover", url: sample.url }, sample.referrer), false);
  assert.equal(x.requests.length, 1);
});

test("popup history keeps the five latest accepted transfers", async () => {
  const x = start();
  for (let i = 0; i < 6; i++) {
    x.download({ id: i, url: sample.url + i, finalUrl: sample.finalUrl + i, filename: i + ".zip" });
    await flush();
    x.reply(x.requests.at(-1));
    await flush();
  }
  assert.equal(x.local.history.length, 5);
  assert.equal(x.local.history[0].name, "5.zip");
  assert.equal(x.local.history[4].name, "1.zip");
});

test("hover uses the sender as referrer and ignores page fragments and spoofed fields", async () => {
  const x = start();
  const result = x.message({
    action: "hover", url: sample.url + ".zip#skip", referrer: "https://spoof.example/",
    userAgent: "spoof", filename: "spoof"
  }, sample.referrer + "#private");
  await flush();
  const transfer = x.requests.at(-1);
  assert.equal(transfer.url, sample.url + ".zip");
  assert.equal(transfer.referrer, sample.referrer);
  assert.equal(transfer.userAgent, "browser-agent");
  assert.equal(transfer.suggestedFilename, "");
  x.reply(transfer);
  assert.equal(await result, true);
});

test("interleaved replies match only the requested download, including a rejected handoff", async () => {
  const x = start();
  x.download();
  x.download({ id: 2, url: sample.url + "2", finalUrl: sample.finalUrl + "2" });
  await flush();
  x.reply(x.requests[2], false, false);
  x.reply(x.requests[1]);
  await flush();
  assert.deepEqual(x.actions.filter(a => a.startsWith("cancel")), ["cancel:1"]);
  assert.equal(x.actions.filter(a => a.startsWith("suggest")).length, 2);
});

const fileId = "12345678-1234-4234-9234-123456789000";
const transfer = {
  id: fileId, filename: "örnek.zip", state: "downloading", progress: 42,
  speed: 2097152, totalBytes: 3145728
};

test("list returns at most five public fields-only entries and does not save them to storage", async () => {
  const x = start();
  const result = x.message({ action: "list" });
  const request = x.requests.at(-1);
  assert.equal(request.type, "list");
  assert.equal(request.protocolVersion, 2);
  const downloads = Array.from({ length: 7 }, (_, index) => ({
    ...transfer, id: fileId.slice(0, -1) + index, filename: "C:\\Downloads\\" + transfer.filename,
    url: "https://example.org/private", referrer: sample.referrer, privateField: "private"
  }));
  x.reply(request, true, true, { downloads });
  const reply = await result;
  assert.equal(reply.downloads.length, 5);
  assert.deepEqual({ ...reply.downloads[0] }, transfer);
  assert.deepEqual(x.local, {});
});

test("only our popup can list and issue the three supported desktop commands", async () => {
  const x = start();
  const list = { action: "list" };
  const cmd = { action: "action", id: fileId, command: "pause" };
  for (const sender of [sample.referrer, base + "links.html", base + "setup.html", base + "popup.html-other"]) {
    assert.equal(await x.message(list, sender), false);
    assert.equal(await x.message(cmd, sender), false);
  }
  assert.equal(await x.message({ ...cmd, id: "../file" }), false);
  assert.equal(await x.message({ ...cmd, id: "00000000-0000-0000-0000-000000000000" }), false);
  assert.equal(await x.message({ ...cmd, command: "remove" }), false);
  assert.equal(x.requests.length, 1);
  for (const command of ["pause", "resume", "cancel"]) {
    const result = x.message({ ...cmd, command, extra: "ignored" });
    const req = x.requests.at(-1);
    assert.equal(req.type, "action");
    assert.equal(req.action, command);
    assert.equal(req.id, fileId);
    assert.equal(req.protocolVersion, 2);
    assert.equal(req.extra, undefined);
    x.reply(req);
    assert.equal(await result, true);
  }
});

test("v1 replies fail closed and stale list results are not exposed", async () => {
  const x = start();
  const result = x.message({ action: "list" });
  x.reply(x.requests.at(-1), true, true, { protocolVersion: 1, downloads: [transfer] });
  assert.equal(await result, false);
});

test("custom extensions apply to automatic interception and hover, not manual requests", async () => {
  const x = start({ local: { extensions: ["pdf"] } });
  x.download();
  await flush();
  assert.deepEqual(x.actions, ["suggest:1"]);
  assert.equal(await x.message({ action: "hover", url: sample.finalUrl }, sample.referrer), false);
  assert.equal(x.requests.length, 1);
  x.contextClick(sample.finalUrl);
  await flush();
  assert.equal(x.requests.at(-1).type, "addDownload");
  assert.deepEqual(x.actions, ["suggest:1"]);
  x.reply(x.requests.at(-1));
  x.download({ id: 2, filename: "REPORT.PDF", finalUrl: "https://cdn.example.org/2" });
  await flush();
  assert.equal(x.requests.at(-1).suggestedFilename, "REPORT.PDF");
  x.reply(x.requests.at(-1));
  await flush();
  assert.ok(x.actions.includes("cancel:2"));
  const hover = x.message({ action: "hover", url: "https://example.org/report.PDF?x=1" }, sample.referrer);
  await flush();
  x.reply(x.requests.at(-1));
  assert.equal(await hover, true);
});

test("format settings normalize, deduplicate and reject invalid suffixes", () => {
  const formats = vm.runInNewContext(formatScript + "\nformats");
  assert.deepEqual([...formats.parse(" .ZIP; *.pdf,zip tar.GZ ")], ["zip", "pdf", "tar.gz"]);
  for (const bad of ["", "???", "zip,.*", "../pdf", "mp4.exe/", "zip,p*"]) assert.equal(formats.parse(bad), null);
  assert.equal(formats.matches(["tar.gz"], new URL("https://a.test/report%2Etar.gz?q=1")), true);
  assert.equal(formats.matches(["zip"], new URL("https://a.test/file.zip"), "file.zip.html"), false);
});

test("popup renders live progress, refreshes after a command and saves or resets formats", async () => {
  const elements = new Map();
  function element(tag) {
    return {
      tag, children: [], append(...nodes) { this.children.push(...nodes); },
      replaceChildren(...nodes) { this.children = nodes; },
      querySelectorAll(selector) { return this.children.flatMap(c => c.tag === selector ? [c] : c.querySelectorAll(selector)); },
      setAttribute(key, value) { this[key] = value; }
    };
  }
  function get(id) {
    if (!elements.has(id)) elements.set(id, element("div"));
    return elements.get(id);
  }
  const requests = [], local = {};
  let consent = false;
  let state = "downloading", refresh;
  const chrome = {
    runtime: {
      getManifest: () => manifest,
      sendMessage: async msg => {
        requests.push(msg);
        if (msg.action === "list") {
          if (state === "unavailable") return false;
          if (state === "closed") return { connected: true, appRunning: false, downloads: [] };
          return { connected: true, appRunning: true, downloads: [{ ...transfer, state }] };
        }
        state = "paused";
        return true;
      }
    },
    tabs: {
      query: async () => [{ id: 1, url: sample.referrer }],
      sendMessage: async (tab, message) => {
        assert.equal(tab, 1);
        assert.equal(message.action, "videos");
        return [{ title: "Klip", url: sample.url, source: "example.org", playing: true }];
      }
    },
    storage: {
      onChanged: event(),
      local: {
        get: async defaults => ({ ...defaults, ...local }),
        set: async changes => Object.assign(local, changes)
      }
    }
  };
  vm.runInNewContext(formatScript + "\n" + read("chrome", "video-list.js") + "\n" + read("chrome", "popup.js"), {
    chrome, URL, confirm: () => consent, document: { getElementById: get, createElement: element },
    setTimeout(fn) { refresh = fn; }, clearTimeout() {}
  });
  await flush();
  assert.equal(get("cookies").checked, false);
  get("cookies").checked = true;
  await get("cookies").onchange();
  assert.equal(get("cookies").checked, false);
  assert.equal(local.cookieOrigins, undefined);
  consent = true;
  get("cookies").checked = true;
  await get("cookies").onchange();
  assert.deepEqual([...local.cookieOrigins], ["https://example.org"]);
  get("cookies").checked = false;
  await get("cookies").onchange();
  assert.deepEqual([...local.cookieOrigins], []);
  const row = get("history").children[0];
  assert.equal(row.children[0].textContent, transfer.filename);
  assert.equal(row.children[3].value, transfer.progress);
  assert.match(row.children[2].textContent, /2 MB\/sn/);
  await row.querySelectorAll("button")[0].onclick();
  assert.deepEqual(requests.map(req => req.action), ["list", "action", "list"]);
  assert.equal(requests[1].command, "pause");
  assert.equal(get("history").querySelectorAll("button")[0].textContent, "Sürdür");
  get("extensions").value = "pdf; zip; csv";
  get("formats").onsubmit({ preventDefault() {} });
  await flush();
  assert.deepEqual([...local.extensions], ["pdf", "zip", "csv"]);
  await get("reset").onclick();
  assert.ok(local.extensions.includes("mp4"));
  assert.match(read("chrome", "popup.html"), /id="hostWarning"[^>]*hidden/);
  assert.equal(get("hostWarning").hidden, true);
  state = "unavailable";
  await refresh();
  assert.equal(get("hostWarning").hidden, false);
  assert.equal(get("status").className, "status offline");
  await get("hostSetup").onclick();
  assert.equal(requests.at(-1).action, "setup");
  state = "closed";
  await refresh();
  assert.equal(get("hostWarning").hidden, true);
  assert.equal(get("status").textContent, "Uygulama kapalı");
  const [videoButton] = get("videos").querySelectorAll("button");
  assert.equal(videoButton.textContent, "En iyi kalitede indir");
  assert.equal(requests.some(item => item.action === "video"), false);
  await videoButton.onclick();
  assert.deepEqual(structuredClone(requests.at(-1)), { action: "video", url: sample.url, title: "Klip" });
  assert.equal(videoButton.disabled, true);
});

// Exercise the manifest's actual content scripts, including their isolated message listener.
async function pageFixture(href, { links = [], players = [], extensions = undefined } = {}) {
  const events = {};
  const node = () => ({
    style: {}, remove() {}, addEventListener() {}, attachShadow: () => ({ append() {} })
  });
  const document = {
    title: "Örnek klip", links, createElement: node,
    addEventListener(name, handler) { events[name] = handler; },
    querySelectorAll(selector) { return selector === "video" ? players : []; }
  };
  const runtime = { id: "id", onMessage: event() };
  const context = vm.createContext({
    URL, document, location: new URL(href), innerWidth: 1024, innerHeight: 768,
    window: { addEventListener() {} }, clearTimeout, setTimeout,
    chrome: {
      runtime, storage: { onChanged: event(), local: {
        get: async defaults => ({ ...defaults, extensions: extensions ?? defaults.extensions })
      } }
    }
  });
  for (const script of manifest.content_scripts[0].js) vm.runInContext(read("chrome", script), context);
  await flush();
  return {
    location: context.location,
    play(target) { events.playing({ target }); },
    collect(action = "collect") {
      let response;
      runtime.onMessage.emit({ action }, { id: "id" }, value => response = structuredClone(value));
      return response;
    }
  };
}

function player({ url = "blob:https://example.org/temp", top = 0, paused = false, post, title } = {}) {
  const card = {
    querySelector: selector => selector === "time" ? { closest: () => ({ href: post }) } : null,
    querySelectorAll: () => [{ href: "https://x.com/other/status/567" }]
  };
  return {
    localName: "video", currentSrc: url, title, paused, top, currentTime: 0,
    getBoundingClientRect() { return { left: 0, right: 640, top: this.top, bottom: this.top + 360 }; },
    getAttribute: () => null, querySelectorAll: () => [],
    closest: selector => post && selector.startsWith("article") ? card : null
  };
}

test("file selection removes navigation, recommendation URLs, fragments and duplicates before the cap", async () => {
  const link = (href, download = "") => ({ href, textContent: "Bağlantı", download });
  const links = Array.from({ length: 620 }, (_, i) => link("https://youtube.com/watch?v=" + i));
  links.push(link("https://example.org/terms"), link("javascript:alert(0)"),
    link("https://example.org/a.zip#first"), link("https://example.org/a.zip#second"),
    link("https://example.org/fetch?id=7", "Örnek.pdf"), link("https://name:password@example.org/skip.zip"));
  const page = await pageFixture("https://www.youtube.com/", { links });
  assert.deepEqual(page.collect().links.map(l => l.url), ["https://example.org/a.zip", "https://example.org/fetch?id=7"]);
  assert.deepEqual(page.collect().videos, []);
  const custom = await pageFixture("https://example.org/", { links, extensions: ["pdf"] });
  assert.deepEqual(custom.collect().links.map(l => l.label), ["Örnek.pdf"]);
});

test("SPA navigation resolves the current public clip and strips tracking, playlist and temporary blob URLs", async () => {
  const page = await pageFixture("https://www.youtube.com/watch?v=AbCdEF01234&list=playlist", { players: [player()] });
  const target = "https://www.youtube.com/watch?v=AbCdEF01234";
  assert.deepEqual(page.collect("videos"), [{ url: target, title: "Örnek klip", source: "YouTube", playing: true }]);
  for (const [input, expected] of [
    ["https://m.youtube.com/shorts/123456789_a?si=test", "https://www.youtube.com/watch?v=123456789_a"],
    ["https://youtu.be/AbCdEF01234?t=50", target],
    ["https://twitter.com/Example/status/987/video/1?ref=test", "https://x.com/Example/status/987"],
    ["https://www.instagram.com/reels/Example_1/?share=123", "https://www.instagram.com/reel/Example_1/"],
    ["https://www.tiktok.com/@someone/video/123456789?lang=tr", "https://www.tiktok.com/@someone/video/123456789"]
  ]) {
    page.location.href = input;
    assert.equal(page.collect("videos")[0].url, expected);
  }
});

test("feed clips follow visible playback, timestamps and most recently played paused video", async () => {
  const a = player({ post: "https://x.com/author/status/100", top: -600 });
  const b = player({ post: "https://x.com/author/status/200", top: 100 });
  const page = await pageFixture("https://x.com/home", { players: [a, b] });
  assert.deepEqual(page.collect("videos").map(v => v.url), ["https://x.com/author/status/200"]);
  a.top = 0;
  page.play(b);
  page.play(a);
  a.paused = true;
  assert.equal(page.collect("videos")[0].url, "https://x.com/author/status/200");
  b.paused = true;
  assert.equal(page.collect("videos")[0].url, "https://x.com/author/status/100");
  b.top = 1200;
  assert.equal(page.collect("videos").length, 1);
});

test("direct video picks a labelled high-quality source once and skips protected, hidden or unplayed players", async () => {
  const clip = player({ url: "https://cdn.example.org/low.mp4" });
  clip.querySelectorAll = () => [480, 1080, 720].map(n => ({
    src: "https://cdn.example.org/" + n + ".mp4", getAttribute: () => n + "p"
  }));
  const protectedClip = player();
  protectedClip.mediaKeys = {};
  const hidden = player({ url: "https://cdn.example.org/hidden.mp4" });
  hidden.checkVisibility = () => false;
  const url = "https://cdn.example.org/1080.mp4";
  const page = await pageFixture("https://example.org/article", {
    players: [clip, clip, player({ paused: true }), protectedClip, hidden],
    links: [{ href: url, textContent: "duplicate" }]
  });
  const result = page.collect();
  assert.deepEqual(result.videos.map(v => v.url), [url]);
  assert.deepEqual(result.links, []);
});

test("unrecognized feeds and authentication-bearing source URLs are never emitted as clips", async () => {
  const clip = player({ url: "https://cdn.example.org/clip?token=private" });
  const page = await pageFixture("https://x.com/home", { players: [clip] });
  assert.deepEqual(page.collect("videos"), []);
  page.location.href = "https://example.org/watch?session=private";
  assert.deepEqual(page.collect("videos"), []);
  page.location.href = "https://example.org/watch";
  assert.equal(page.collect("videos")[0].url, page.location.href);
});

test("video handoff accepts only extension UIs and does not include private fields on either browser", async () => {
  const request = {
    action: "video", url: "https://x.com/author/status/100#tracking", title: "Başlık",
    referrer: "https://example.org/watch", userAgent: "fake", cookieHeader: "secret"
  };
  for (const firefox of [false, true]) {
    const x = start({ firefox });
    x.reply(x.requests[0], true, false);
    for (const sender of [sample.referrer, base + "setup.html", base + "links.html-fake"]) {
      assert.equal(await x.message(request, sender), false);
    }
    for (const url of ["blob:opaque", "data:video/mp4,a", "https://u:p@example.org/a.mp4"]) {
      assert.equal(await x.message({ ...request, url }), false);
    }
    assert.equal(x.requests.length, 1);
    const pending = x.message(request, base + (firefox ? "links.html?tab=3" : "popup.html"));
    await flush();
    const msg = x.requests.at(-1);
    const url = "https://x.com/author/status/100";
    assert.deepEqual(structuredClone(msg), {
      type: "addDownload", url, finalUrl: url, video: true, suggestedFilename: "Başlık",
      protocolVersion: 2, requestId: msg.requestId
    });
    x.reply(msg);
    assert.equal(await pending, true);
    assert.equal(x.actions.length, 0);
    assert.equal(JSON.stringify(x.local).includes("secret"), false);
  }
});
