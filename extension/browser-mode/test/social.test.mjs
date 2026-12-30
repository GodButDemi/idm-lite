import test from "node:test";
import assert from "node:assert/strict";
import {socialVideo} from "../chrome/social.mjs";

test("X and Twitter links identify one post without leaking parameters",()=>{
  for(const host of ["x.com","www.x.com","twitter.com","mobile.twitter.com"]) {
    assert.deepEqual(socialVideo("https://"+host+"/USER_1/status/18446744073709551615/video/1?ref=x#token"),{
      platform:"x",label:"X",id:"18446744073709551615",url:"https://x.com/USER_1/status/18446744073709551615"
    });
  }
  assert.equal(socialVideo("https://x.com/i/web/status/123").url,"https://x.com/i/status/123");
});

test("Reels and TikTok links are canonical and preserve mixed-case IDs",()=>{
  for(const path of ["reel","reels"]) {
    assert.deepEqual(socialVideo("https://instagram.com/"+path+"/Test_1-Az/?igsh=share"),{
      platform:"instagram",label:"Instagram Reels",id:"Test_1-Az",url:"https://www.instagram.com/reel/Test_1-Az/"
    });
  }
  assert.deepEqual(socialVideo("https://M.tiktok.com/@some.user_1/video/1234567890123456789/?sender=example#abc"),{
    platform:"tiktok",label:"TikTok",id:"1234567890123456789",
    url:"https://www.tiktok.com/@some.user_1/video/1234567890123456789"
  });
});

test("unsupported post variants, deceptive hostnames and non-HTTPS links are rejected",()=>{
  for(const raw of [
    null, 12, {}, "", "https://x.com/", "https://x.com/name/status/123/video/2", "https://x.com/name/status/123/photo/1",
    "https://x.com/user/status/123456789012345678901","https://x.com/abcdefghijklmnop/status/1",
    "https://www.instagram.com/reels/", "https://instagram.com/p/ABCD", "https://instagram.com/reel/"+"a".repeat(33),
    "https://instagram.com/reel/a%2Fb/", "https://instagram.com/irrelevant/../reel/abc/",
    "https://www.tiktok.com/@a/live", "https://tiktok.com/@a/video/aa", "https://www.tiktok.com/@a/video/1/extra",
    "http://x.com/a/status/1", "https://x.com:443/a/status/1", "https://fake.tiktok.com/@name/video/1",
    "https://www.tiktok.com.evil.test/@name/video/1", "https://badinstagram.com/reel/abc",
    "https://x.com@evil.test/name/status/1", "https://evil.test@x.com/name/status/1",
    "https://www.instagram.com\\@evil.test/reel/abc", "https://x.com/a/status/123\n"
  ]) assert.equal(socialVideo(raw),undefined,String(raw));
});
