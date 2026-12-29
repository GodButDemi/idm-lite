// Loopback only. Run in a clean test profile. No external requests or browser data.
import http from "node:http";
import { createHash } from "node:crypto";
import assert from "node:assert/strict";

const checking = process.argv.includes("--check");
let port = checking ? 0 : Number(process.env.IDMLITE_TEST_PORT || 18763);
let page;
const contents = Buffer.from("index,description\r\n" + "1,idmLite-browser-test\r\n".repeat(131072));
const digest = createHash("sha256").update(contents).digest("hex");
const marker = "idmLiteFixture=1; Path=/session.csv; Max-Age=60; HttpOnly; SameSite=Strict";
const synthetic = "oturum=ABC123";
const echoLink = '<p><a href="/echo-cookie" download="fixture.txt">Deneme dosyasını indir</a></p>';
const server = http.createServer((req, res) => {
  const stop = code => { res.writeHead(code); res.end(); };
  if (req.headers.host !== "127.0.0.1:" + port || !["GET","HEAD"].includes(req.method)) return stop(400);
  const path = req.url.split("?")[0];
  if (path === "/set-httponly") {
    res.setHeader("Set-Cookie", synthetic + "; HttpOnly; Path=/; Max-Age=60; SameSite=Strict");
    res.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" });
    res.end('<!doctype html><meta charset="utf-8"><title>idmLite · HttpOnly</title>' + echoLink);
    return;
  }
  if (path === "/echo-cookie" || path === "/no-cookie") {
    // Cookies on loopback can belong to unrelated services on other ports.
    // Only return the known non-secret test constant or an empty attachment.
    if (req.method === "GET" && process.send && process.env.IDMLITE_VERIFY_LOCAL_MARKER === "1") {
      // Report ONLY an exact match with the public fixture constant or an empty request.
      // Never send the request header itself, even when a test fails.
      const markerState = req.headers.cookie === synthetic ? "exact" :
        req.headers.cookie == null ? "absent" : "unexpected";
      process.send({ type: "fixture-echo", path, markerState });
    }
    const matched = path === "/echo-cookie" && req.headers.cookie?.split(/;\s*/).includes(synthetic);
    const body = matched ? synthetic : "";
    res.writeHead(200, {
      "Content-Type": "text/plain; charset=utf-8", "Cache-Control": "no-store",
      "Content-Disposition": 'attachment; filename="fixture.txt"',
      "Content-Length": Buffer.byteLength(body)
    });
    res.end(req.method === "HEAD" ? undefined : body);
    return;
  }
  if (path === "/start") {
    res.setHeader("Set-Cookie", marker);
    res.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" });
    res.end('<!doctype html><meta charset="utf-8"><title>idmLite</title><h1>idmLite · Yerel sınama</h1>' +
      '<p><a href="/normal.csv">Normal CSV</a></p><p><a href="/source.csv">Referer zorunlu CSV</a></p>' +
      '<p><a href="/redirect.csv">Yönlendirme</a></p>' +
      '<p><a href="/set-httponly">HttpOnly deneme sayfasını aç</a></p>' + echoLink +
      '<p><a href="/no-cookie" download="fixture.txt">Çerezsiz dosyayı indir</a></p>' +
      '<p><a href="/session.csv">Referer ve yerel deneme çerezi</a></p><p>SHA-256 &nbsp; <code>' + digest + '</code></p>');
    return;
  }
  if (path === "/redirect.csv") { res.setHeader("Location", "/normal.csv"); return stop(302); }
  if (!["/source.csv", "/normal.csv", "/session.csv"].includes(path)) return stop(404);
  if (path !== "/normal.csv" && req.headers.referer !== page) return stop(403);
  // Disposable loopback fixture only. Each client acquires its own non-secret cookie.
  if (path === "/session.csv" && !req.headers.cookie?.split(/;\s*/).includes("idmLiteFixture=1")) {
    res.setHeader("Set-Cookie", marker);
    return stop(403);
  }

  const range = req.headers.range?.match(/^bytes=(\d+)-(\d*)$/);
  const start = range ? Number(range[1]) : 0;
  const end = range?.[2] ? Math.min(Number(range[2]), contents.length - 1) : contents.length - 1;
  if (start > end || (req.headers.range && !range)) return stop(416);
  if (range) res.setHeader("Content-Range", "bytes " + start + "-" + end + "/" + contents.length);
  res.writeHead(range ? 206 : 200, {
    "Content-Type": "text/csv", "Cache-Control": "no-store", "Accept-Ranges": "bytes",
    "Content-Disposition": 'attachment; filename="idmLite-' + path.slice(1) + '"',
    "Content-Length": end - start + 1
  });
  if (req.method === "HEAD") return res.end();
  // Leave time for the Firefox onCreated event before completing the download.
  let offset = start;
  const timer = setInterval(() => {
    const next = Math.min(offset + 65536, end + 1);
    res.write(contents.subarray(offset, next));
    offset = next;
    if (offset > end) { clearInterval(timer); res.end(); }
  }, 40);
  res.once("close", () => clearInterval(timer));
});

server.listen(port, "127.0.0.1", async () => {
  port = server.address().port;
  const origin = 'http://127.0.0.1:' + port;
  page = origin + "/start";
  console.log(page, contents.length + " bytes", "SHA-256", digest);
  if (!checking) return;
  try {
    const set = await fetch(origin + "/set-httponly");
    assert.equal(set.status, 200);
    assert.match(set.headers.get("set-cookie"), /^oturum=ABC123; HttpOnly; Path=\/;/);
    for (const [cookie, expected] of [
      ["", ""], ["unrelated=demo", ""], ["oturum=ABC1234", ""],
      [synthetic, synthetic], ["unrelated=demo; oturum=ABC123; other=dummy", synthetic]
    ]) {
      const headers = cookie ? { Cookie: cookie } : {};
      const echo = origin + "/echo-cookie";
      const meta = await fetch(echo, { method: "HEAD", headers });
      assert.equal(meta.status, 200);
      assert.equal(meta.headers.get("content-length"), String(Buffer.byteLength(expected)));
      const attachment = await fetch(echo, { headers });
      assert.equal(attachment.status, 200);
      assert.equal(attachment.headers.get("content-disposition"), 'attachment; filename="fixture.txt"');
      assert.equal(await attachment.text(), expected);
    }
    for (const method of ["HEAD", "GET"]) {
      const control = await fetch(origin + "/no-cookie", { method });
      assert.equal(control.status, 200);
      assert.equal(control.headers.get("content-length"), "0");
      assert.equal(control.headers.get("set-cookie"), null);
      assert.equal(await control.text(), "");
    }
    console.log("PASS HttpOnly fixture, /no-cookie, empty and unrelated inputs, HEAD/GET sizes and marker-only output");
    const url = origin + "/source.csv";
    assert.equal((await fetch(url)).status, 403);
    const headers = { Referer: page };
    const session = origin + "/session.csv";
    const denied = await fetch(session, { headers });
    assert.equal(denied.status, 403);
    assert.match(denied.headers.get("set-cookie"), /HttpOnly/);
    assert.equal((await fetch(session, { method: "HEAD", headers: { Cookie: "idmLiteFixture=1" } })).status, 403);
    const fixture = await fetch(session, { headers: { ...headers, Cookie: "idmLiteFixture=1" } });
    assert.equal(fixture.status, 200);
    assert.equal(createHash("sha256").update(Buffer.from(await fixture.arrayBuffer())).digest("hex"), digest);
    const head = await fetch(url, { method: "HEAD", headers });
    assert.equal(head.status, 200);
    assert.equal(head.headers.get("Content-Disposition"), 'attachment; filename="idmLite-source.csv"');
    const part = await fetch(url, { headers: { ...headers, Range: "bytes=32-799" } });
    assert.equal(part.status, 206);
    assert.deepEqual(Buffer.from(await part.arrayBuffer()), contents.subarray(32, 800));
    const file = await fetch(url, { headers });
    assert.equal(createHash("sha256").update(Buffer.from(await file.arrayBuffer())).digest("hex"), digest);
    console.log("PASS 403, HEAD 200, Range 206, GET SHA-256, local Referer and fixture cookie");
  } finally { server.close(); }
});
