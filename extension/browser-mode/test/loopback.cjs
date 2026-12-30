// Integration test. Only a temporary copy of the extension is wired to loopback.
// No access to an installed profile, no external media, and no actual accounts.
const {chromium}=require("playwright-core");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const path=require("node:path");
const os=require("node:os");
const http=require("node:http");
const {execFileSync}=require("node:child_process");

async function test() {
  const dir=fs.mkdtempSync(path.join(os.tmpdir(),"idmLite-fixture-"));
  const ext=path.join(dir,"extension");
  const downloads=path.join(dir,"downloads");
  const id="A1s_B2t-C3u", watch="https://www.youtube.com/watch?v="+id;
  const cdn="https://media.example.googlevideo.com/videoplayback?track=";
  const records=[], direct=[];
  const server=http.createServer();
  let ctx;
  try {
    const make=(file,args)=>{
      execFileSync("ffmpeg",["-loglevel","error","-f","lavfi","-i",...args,"-t","2",path.join(dir,file)],{windowsHide:true});
      return fs.readFileSync(path.join(dir,file));
    };
    const media={
      video:make("test.mp4",["testsrc2=size=640x360:rate=25","-c:v","libx264","-bf","0"]),
      audio:make("test.m4a",["sine=frequency=440:sample_rate=48000","-ac","2","-c:a","aac"])
    };
    const details={
      videoDetails:{videoId:id,title:"Local fixture",lengthSeconds:"2"},
      microformat:{playerMicroformatRenderer:{}},playabilityStatus:{status:"OK"},
      streamingData:{adaptiveFormats:[
        {itag:134,url:cdn+"video",mimeType:'video/mp4; codecs="avc1.4D401E"',width:640,height:360,
          contentLength:String(media.video.length),approxDurationMs:"2000"},
        {itag:140,url:cdn+"audio",mimeType:'audio/mp4; codecs="mp4a.40.2"',bitrate:128000,
          contentLength:String(media.audio.length),approxDurationMs:"2000"}
      ]}
    };
    server.on("request",(req,res)=>{
      const where=req.url.slice(1);
      if (where==="empty") {
        res.setHeader("Content-Type","text/html; charset=utf-8");
        return res.end('<title>Boş</title><a href="/about">Hakkında</a>');
      }
      if (where==="library") {
        res.setHeader("Content-Type","text/html; charset=utf-8");
        return res.end(`<!doctype html><title>Medya testi</title>
          <video controls preload="none" title="Renk testi">
            <source src="/small.mp4" type="video/mp4" data-quality="144p">
            <source src="/colors.mp4" type="video/mp4" data-quality="640x360">
          </video>
          <audio controls preload="none" title="Test tonu" src="/tone.m4a"></audio>
          <a href="/colors.mp4#t=1">Aynı video</a>
          <a href="/about">Hakkında</a><a href="/list.m3u8">Akış</a>`);
      }
      if (where==="colors.mp4" || where==="tone.m4a" || where==="small.mp4") {
        direct.push(where);
        res.setHeader("Content-Type",where==="tone.m4a" ? "audio/mp4" : "video/mp4");
        return res.end(media[where==="tone.m4a" ? "audio" : "video"]);
      }
      if (where==="set-httponly") {
        res.setHeader("Set-Cookie",["oturum=ABC123; Path=/watch; HttpOnly","track=fixture; Path=/media; HttpOnly"]);
        return res.end("Ready");
      }
      if (!["watch","media/video","media/audio"].includes(where)) {res.writeHead(404);return res.end();}
      const value=req.headers.cookie||"";
      const right=value===(where==="watch"?"oturum=ABC123":"track=fixture");
      records.push([where,right?"match":value?"unexpected":"empty"]);
      if(where==="watch")return res.end("var ytInitialPlayerResponse = "+JSON.stringify(details)+";");
      if(!right) {res.writeHead(403);return res.end();}
      res.end(media[where.split("/")[1]]);
    });
    await new Promise(resolve=>server.listen(0,"127.0.0.1",resolve));
    const origin="http://127.0.0.1:"+server.address().port;
    fs.cpSync(path.join(__dirname,"../chrome"),ext,{recursive:true});
    fs.mkdirSync(downloads);
    const manifestPath=path.join(ext,"manifest.json");
    const manifest=JSON.parse(fs.readFileSync(manifestPath));
    manifest.host_permissions=["http://127.0.0.1/*"];
    delete manifest.content_scripts;
    delete manifest.optional_host_permissions;
    fs.writeFileSync(manifestPath,JSON.stringify(manifest));
    // Preserve the production fetch options. Substitute only the transport addresses.
    fs.writeFileSync(path.join(ext,"fixture.js"),`{
      const send=globalThis.fetch.bind(globalThis);
      const base=`+JSON.stringify(origin)+`;
      const urls=new Map(`+JSON.stringify([[watch,"/watch"],[cdn+"video","/media/video"],[cdn+"audio","/media/audio"]])+`);
      globalThis.fetch=(url,options)=>{
        if(url===chrome.runtime.getURL("manifest.json"))return send(url,options);
        if(!urls.has(url))throw Error("Unexpected fixture request");
        return send(base+urls.get(url),options);
      };
      chrome.permissions.contains=async p=>p.origins.length===1&&p.origins[0]==="https://media.example.googlevideo.com/*";
    }`);
    for(const f of ["popup.html","save.html"]){
      const filename=path.join(ext,f);
      fs.writeFileSync(filename,fs.readFileSync(filename,"utf8").replace("<head>",'<head><script src="fixture.js"></script>'));
    }
    ctx=await chromium.launchPersistentContext(path.join(dir,"profile"),{
      channel:"chromium",headless:true,chromiumSandbox:true,downloadsPath:downloads,
      args:["--disable-extensions-except="+ext,"--load-extension="+ext]
    });
    const worker=ctx.serviceWorkers()[0]||await ctx.waitForEvent("serviceworker");
    const page=await ctx.newPage();
    const url=new URL("popup.html",worker.url()).href;
    // A popup opened as a test document must stay behind the tab it scans.
    const fixture=await ctx.newPage();
    await fixture.goto(origin+"/library");
    await fixture.bringToFront();
    await page.goto(url);
    const rows=page.locator("#mediaList .entry");
    await rows.nth(1).waitFor({timeout:5000});
    assert.deepEqual(await rows.locator("bdi").allTextContents(),["Renk testi","Test tonu"]);
    assert.deepEqual(await rows.locator("small").allTextContents(),["Video · MP4 · 640 × 360","Ses · M4A"]);
    assert.equal(await page.locator("#settings").isVisible(),false);
    assert.deepEqual(direct,[]);
    async function proof(name) {
      const out=process.env.IDMLITE_MEDIA_PROOF;
      if (!out) return;
      fs.mkdirSync(out,{recursive:true});
      await page.locator("body").screenshot({path:path.join(out,name+".png")});
    }
    await proof("medya");
    for (const index of [0,1]) {
      const button=rows.nth(index).locator(".get");
      await button.click();
      await button.filter({hasText:"Göster"}).waitFor({timeout:7000});
    }
    assert.deepEqual(direct,["colors.mp4","tone.m4a"]);
    await proof("indirildi");
    const hash=bytes=>require("node:crypto").createHash("sha256").update(bytes).digest("hex");
    const first=fs.readdirSync(downloads);
    assert.equal(first.length,2);
    for (const [kind,data] of Object.entries(media)) {
      const item=first.find(file=>hash(fs.readFileSync(path.join(downloads,file)))===hash(data));
      assert.ok(item,kind+" download content differs");
      console.log(kind,"SHA-256 match",hash(data),data.length,"bytes");
    }
    await page.locator("#settingsButton").click();
    await page.locator("#back").click();
    await rows.nth(1).waitFor({timeout:5000});
    assert.equal(await page.locator("#settings").isVisible(),false);
    assert.deepEqual(await rows.locator(".get").allTextContents(),["Göster","Göster"]);
    await fixture.goto(origin+"/empty");
    await page.locator("#refresh").click();
    await page.getByText("İndirilebilir video veya ses bulunamadı.").waitFor({timeout:5000});
    assert.equal(await rows.count(),0);
    assert.equal(await page.locator("#settings").isVisible(),false);
    await proof("bos");
    console.log("Media popup PASS. No playback, two downloads, no duplicate or navigation links. Empty state PASS.");
    await fixture.close();
    await page.bringToFront();
    async function lookup(button) {
      await page.goto(url);
      await page.locator("#settingsButton").click();
      await page.locator("#advanced summary").first().click();
      await page.locator("#url").fill(watch);
      await page.locator(button).click();
      await page.locator("#video").waitFor({timeout:5000});
    }
    await lookup("#sessionFind");
    assert.deepEqual(records.splice(0),[["watch","empty"],["watch","empty"]]);
    await page.goto(origin+"/set-httponly");
    await lookup("#find");
    assert.deepEqual(records.splice(0),[["watch","empty"]]);
    await lookup("#sessionFind");
    assert.deepEqual(records.splice(0),[["watch","empty"],["watch","match"]]);
    await page.locator("#rights").check();
    const [progress]=await Promise.all([ctx.waitForEvent("page"),page.locator("#download").click()]);
    await progress.waitForSelector("body[data-state=done],body[data-state=error]",{timeout:15000});
    const state=await progress.locator("#state").innerText();
    assert.equal(await progress.locator("body").getAttribute("data-state"),"done",state);
    assert.equal(new URL(progress.url()).hash,"");
    assert.deepEqual(records.slice(0,2),[["watch","empty"],["watch","match"]]);
    assert.deepEqual(records.slice(2).sort(),[["media/audio","match"],["media/video","match"]]);
    const files=fs.readdirSync(downloads).filter(f=>!first.includes(f));
    assert.equal(files.length,1);
    const output=path.join(downloads,files[0]);
    const {streams}=JSON.parse(execFileSync("ffprobe",["-v","error","-show_streams","-of","json",output],
      {windowsHide:true,encoding:"utf8"}));
    assert.equal(streams.length,2);
    const video=streams.find(s=>s.codec_type==="video"),audio=streams.find(s=>s.codec_type==="audio");
    assert.deepEqual([video.width,video.height,video.codec_name,audio.codec_name,audio.channels],[640,360,"h264","aac",2]);
    for(const track of streams) assert.ok(Math.abs(Number(track.duration)-2)<.1);
    execFileSync("ffmpeg",["-v","error","-xerror","-i",output,"-f","null","-"],{windowsHide:true});
    console.log("Chrome",ctx.browser().version(),"loopback PASS. Empty, anonymous, HttpOnly and scoped audio/video requests verified.");
    console.log(state,await progress.locator("#resolution").innerText(),await progress.locator("#format").innerText());
    console.log("Synthetic local MP4 decoded. H.264",video.duration,"s, AAC stereo",audio.duration,"s,",fs.statSync(output).size,"bytes.");
  } finally {
    try {await ctx?.close();} finally {
      server.close();
      fs.rmSync(dir,{recursive:true,force:true,maxRetries:3,retryDelay:200});
    }
  }
}
test().catch(err=>{console.error(err);process.exitCode=1;});
