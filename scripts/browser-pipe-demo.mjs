// Negative test only. Protocol v2 must not trust a regular Node process.
import { createConnection } from "node:net";
import { randomUUID } from "node:crypto";
import { once } from "node:events";
import assert from "node:assert/strict";
import { createInterface } from "node:readline";

assert.equal(process.platform, "win32");
const requestId = randomUUID();
const pipe = createConnection("\\\\.\\pipe\\idmLite");
pipe.setTimeout(5500, () => pipe.destroy(new Error("Pipe timeout")));
try {
  await once(pipe, "connect");
  const response = once(createInterface({ input: pipe }), "line");
  pipe.write(JSON.stringify({ type: "list", requestId, protocolVersion: 2 }) + "\n");
  const [data] = await response;
  const reply = JSON.parse(data);
  assert.equal(reply.requestId, requestId);
  assert.equal(reply.protocolVersion, 2);
  assert.equal(reply.ok, false);
  assert.equal(reply.downloads, undefined);
  console.log("PASS: untrusted direct pipe client rejected.");
} finally { pipe.destroy(); }