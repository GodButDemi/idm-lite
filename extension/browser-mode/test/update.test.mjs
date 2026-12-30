import test from "node:test";
import assert from "node:assert/strict";
import {checkVersion,isNewer} from "../chrome/version.mjs";
import {rowStatus} from "../chrome/video-queue.mjs";

test("update check is anonymous, caches only the version, ignores server links and never auto-downloads",async()=>{
  const local={get:async()=>cache,set:async v=>Object.assign(cache,v)};
  const cache={};
  const api={storage:{local},runtime:{getManifest:()=>({version:"0.13.0"})}};
  let calls=0;
  async function get(url,options) {
    calls++;
    assert.equal(url,"https://godbutdemi.github.io/idm-lite/version.json");
    assert.equal(options.credentials,"omit");
    assert.equal(options.redirect,"error");
    assert.equal(options.referrerPolicy,"no-referrer");
    return {ok:true,json:async()=>({extensionVersion:"0.13.1",url:"https://another.invalid/"})};
  }
  assert.equal(await checkVersion(api,false,get),"0.13.1");
  assert.equal(await checkVersion(api,false,get),"0.13.1");
  assert.equal(calls,1);
  assert.equal(await checkVersion(api,true,get),"0.13.1");
  assert.equal(calls,2);
  assert.doesNotMatch(JSON.stringify(cache),/another\.invalid/);
  assert.equal(isNewer("0.9.1","0.13.0"),false);
  assert.equal(isNewer("0.13.0","0.13.0"),false);
  assert.throws(()=>isNewer("not a version","0.13.0"));
});

test("completed rows must have a verified file, audio and resolution, error messages drop URLs",()=>{
  const row={state:"completed",sha256:"e".repeat(64),width:1920,height:1080,channels:2,
    audio:"aac",video:"vp9",totalBytes:1234,filename:"demo.webm"};
  for (const change of [{channels:0},{sha256:null},{height:720},{audio:""},{totalBytes:0}]) {
    assert.equal(rowStatus({...row,...change},1080).state,"error");
  }
  assert.equal(rowStatus(row,1080).state,"complete");
  assert.doesNotMatch(rowStatus({state:"failed",error:"Failed https://host.example/?hidden=1"}).message,/hidden/);
});
