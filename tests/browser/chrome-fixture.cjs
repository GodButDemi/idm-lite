// Optional integration test: install playwright-core locally and run
// node --test tests/browser/chrome-fixture.cjs with Google Chrome installed.
// Only the browser uses the fixture's disposable HttpOnly marker.
"use strict";
const { test } = require("node:test");
const assert = require("node:assert/strict");
const { fork } = require("node:child_process");
const { createHash } = require("node:crypto");
const fs = require("node:fs/promises");
const { createInterface } = require("node:readline");
const path = require("node:path");
const { chromium } = require("playwright-core");

async function launchFixture(t) {
  const fixture = fork(path.resolve(__dirname, "../../scripts/browser-fixture.mjs"), [], {
    env: { ...process.env, IDMLITE_TEST_PORT: "0" }, silent: true, windowsHide: true
  });
  t.after(() => { if (fixture.exitCode === null) fixture.kill(); });
  const output = createInterface({ input: fixture.stdout });
  const { value: line } = await output[Symbol.asyncIterator]().next();
  output.close();
  const match = /^http:\/\/127\.0\.0\.1:(\d+)\/start (\d+) bytes SHA-256 ([a-f0-9]{64})$/.exec(line);
  assert.ok(match, "Expected the local test fixture to start");
  const origin = "http://127.0.0.1:" + match[1];
  const browser = await chromium.launch({ channel: "chrome", headless: true, chromiumSandbox: true });
  t.after(() => browser.close());
  t.diagnostic("Chrome " + browser.version());
  return { origin, browser, csvBytes: Number(match[2]), csvDigest: match[3] };
}

test("Chrome downloads the local protected CSV in a fresh browser context", { timeout: 60000 }, async t => {
  const { origin, browser, csvBytes, csvDigest } = await launchFixture(t);
  const start = origin + "/start";
  const file = origin + "/session.csv";
  // The negative control must have its own session because even a denied request
  // to this fixture can set a new marker for subsequent retries.
  const fresh = await browser.newContext();
  const negative = await fresh.newPage();
  const [denied] = await Promise.all([
    negative.waitForResponse(file, { timeout: 5000 }),
    negative.goto(file, { referer: start }).catch(error => {
      // Chrome treats a navigation to a bodyless 403 as a navigation error.
      if (!error.message.includes("net::ERR_HTTP_RESPONSE_CODE_FAILURE")) throw error;
    })
  ]);
  assert.equal(denied.status(), 403);
  await fresh.close();
  const context = await browser.newContext({ acceptDownloads: true });
  const page = await context.newPage();
  assert.equal((await page.goto(start)).status(), 200);
  const [download] = await Promise.all([
    page.waitForEvent("download"),
    page.getByRole("link", { name: "Referer ve yerel deneme çerezi" }).click()
  ]);
  assert.equal(download.url(), file);
  assert.equal(download.suggestedFilename(), "idmLite-session.csv");
  const digest = createHash("sha256");
  let count = 0;
  for await (const chunk of await download.createReadStream()) {
    count += chunk.length;
    digest.update(chunk);
  }
  assert.equal(await download.failure(), null);
  assert.equal(count, csvBytes);
  const sha256 = digest.digest("hex");
  assert.equal(sha256, csvDigest);
  t.diagnostic("Without marker 403, browser-managed download " + count + " bytes SHA-256 " + sha256);
  await context.close();
});

for (const [route, expected] of [["/set-httponly", "oturum=ABC123"], ["/start", ""]]) {
  test("Chrome downloads fixture.txt from " + route + " with " + expected.length + " bytes",
    { timeout: 45000 }, async t => {
      const { origin, browser } = await launchFixture(t);
      const context = await browser.newContext({ acceptDownloads: true });
      const page = await context.newPage();
      assert.equal((await page.goto(origin + route)).status(), 200);
      const [file] = await Promise.all([
        page.waitForEvent("download"),
        page.getByRole("link", { name: "Deneme dosyasını indir" }).click()
      ]);
      assert.equal(file.url(), origin + "/echo-cookie");
      assert.equal(file.suggestedFilename(), "fixture.txt");
      // Keep the actual Chrome attachment, even after closing this isolated context.
      const results = path.resolve(__dirname, "../../TestResults/chrome-fixture");
      await fs.mkdir(results, { recursive: true });
      const folder = await fs.mkdtemp(path.join(results, expected ? "marker-" : "empty-"));
      const saved = path.join(folder, "fixture.txt");
      await file.saveAs(saved);
      assert.equal(await file.failure(), null);
      const bytes = await fs.readFile(saved);
      assert.deepEqual(bytes, Buffer.from(expected));
      t.diagnostic("Chrome file " + path.relative(results, saved) + " = " + JSON.stringify(bytes.toString("utf8")));
      t.diagnostic("Chrome-managed only. SHA-256 " + createHash("sha256").update(bytes).digest("hex"));
      await context.close();
    });
}
