import {test} from "node:test";
import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import vm from "node:vm";

const source = readFileSync(new URL("../../../docs/download/feedback/feedback.js", import.meta.url),"utf8");
const core = readFileSync(new URL("../../../src/IdmLite.Core/Feedback.cs", import.meta.url),"utf8");

test("Chrome and desktop use one anonymous form and distinguish the two subjects", () => {
  const endpoints = item => item.match(/https:\/\/formsubmit\.co\/ajax\/[a-f0-9]{32}/)?.[0];
  assert.ok(endpoints(source));
  assert.equal(endpoints(source), endpoints(core));
  assert.doesNotMatch(source + core, /@|mailto:/);
  assert.match(core, /\[idmLite\].*Windows/);
  for (const name of ["popup","result"]) {
    const page = readFileSync(new URL("../chrome/" + name + ".html", import.meta.url),"utf8");
    assert.match(page, /href="https:\/\/godbutdemi.github.io\/idm-lite\/feedback\/"/);
  }
});

for (const success of [true, false]) test("feedback requires explicit acceptance, protects the text and limits submits " + success,async () => {
  let count = 0;
  const fields = new Map();
  function getElementById(id) {
    if (!fields.has(id)) fields.set(id,{value:"",addEventListener(name, fn) {this[name] = fn;}});
    return fields.get(id);
  }
  vm.runInNewContext(source, {
    window:{location:{hash:"#chrome=0.13.2"},addEventListener(){}},document:{getElementById}, setInterval(){},AbortSignal,
    localStorage:{getItem(){return null;},setItem(){}},
    async fetch(url, options) {
      count++;
      assert.equal(options.credentials,"omit");
      assert.equal(options.redirect,"error");
      const message=JSON.parse(options.body);
      assert.deepEqual(Object.keys(message).sort(),["_subject","category","message","version"]);
      assert.equal(message.version,"0.13.2");
      assert.match(message._subject,/\[idmLite\].*Chrome/);
      return {ok:true, json:async()=>({success:String(success)})};
    }
  });
  getElementById("message").value="test";
  const submit = () => getElementById("feedback").submit({preventDefault(){}});
  await submit();
  assert.equal(getElementById("message").value,success?"":"test");
  assert.equal(getElementById("copy").hidden,success);
  getElementById("message").value="test again";
  await submit();
  assert.equal(count,1);
});

test("extension identifies its installed version, not the website build", () => {
  const link = {href:"https://godbutdemi.github.io/idm-lite/feedback/"};
  const other = {href:"https://example.invalid/"};
  const script = readFileSync(new URL("../chrome/feedback-version.js", import.meta.url),"utf8");
  vm.runInNewContext(script,{chrome:{runtime:{getManifest:()=>({version:"0.14.7"})}},
    document:{querySelectorAll:()=>[link,other]}});
  assert.equal(link.href,"https://godbutdemi.github.io/idm-lite/feedback/#chrome=0.14.7");
  assert.equal(other.href,"https://example.invalid/");
  for (const hash of ["","#chrome=0.14.7&url=private","#chrome=malformed"]) {
    const fields = {};
    const getElementById = id => fields[id] ??= {value:"",addEventListener(){}};
    vm.runInNewContext(source,{window:{location:{hash},addEventListener(){}},document:{getElementById},
      setInterval(){},localStorage:{getItem:()=>null}});
    assert.equal(fields.source.textContent,"Web · Sürüm bilinmiyor");
  }
});
