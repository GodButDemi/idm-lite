// OPFS only for split media. Single files go straight to Chrome.
export async function temporary(work) {
  const root = await (await navigator.storage.getDirectory()).getDirectoryHandle("idmLite-v1",{create:true});
  for await (const [name,entry] of root.entries()) {
    if(entry.kind==="directory" && /^save-[a-f0-9-]{36}$/.test(name))
      await navigator.locks.request("idmLite:"+name,{ifAvailable:true}, async lock=>{
        if(lock) await root.removeEntry(name,{recursive:true}).catch(()=>{});
      });
  }
  const key="save-"+crypto.randomUUID();
  return navigator.locks.request("idmLite:"+key,async()=>{
    const folder=await root.getDirectoryHandle(key,{create:true});
    try { return await work(folder); }
    finally { await root.removeEntry(key,{recursive:true}).catch(()=>{}); }
  });
}

export async function transfer(track,file,signal,report,get=fetch) {
  if (!Number.isSafeInteger(track.size) || track.size<=0) throw Error("Kaynak boyutu belirsiz.");
  const writer=await file.createWritable();
  let pos=0;
  try {
    for (let attempt=0;pos<track.size;attempt++) {
      const cancel=new AbortController();
      let timer;
      const awake=()=>{
        clearTimeout(timer);
        timer=setTimeout(()=>cancel.abort(),30000);
      };
      try {
        awake();
        const r=await get(track.url,{credentials:"omit",redirect:"error",referrerPolicy:"no-referrer",
          headers:pos?{Range:"bytes="+pos+"-"}:{},signal:AbortSignal.any([signal,cancel.signal])});
        if (r.status!==200 && r.status!==206) throw Error("Sunucu yanıtı HTTP "+r.status+".");
        if (r.status===206 && r.headers.get("content-range")!=="bytes "+pos+"-"+(track.size-1)+"/"+track.size)
          throw Error("Sunucu yanlış byte aralığı döndürdü.");
        if (pos && r.status===200) throw Error("Sunucu kalan bölümü göndermedi.");
        if (!r.body || (r.headers.has("content-length") && Number(r.headers.get("content-length"))!==track.size-pos))
          throw Error("Dosya boyutu doğrulanamadı.");
        const reader=r.body.getReader();
        for(;;) {
          awake();
          const {value,done}=await reader.read();
          if(done) break;
          if (pos+value.byteLength>track.size) throw Error("Akış uzunluğu değişti.");
          await writer.write(value);
          pos+=value.byteLength; report(pos);
        }
      } catch(e) {
        if (signal.aborted || attempt>=2 || (!cancel.signal.aborted && !(e instanceof TypeError))) throw e;
      } finally {clearTimeout(timer);cancel.abort();}
      if (attempt>=2 && pos!==track.size) throw Error("Kaynak eksik veri gönderdi.");
    }
    signal.throwIfAborted();
    await writer.close();
    const result=await file.getFile();
    if(result.size!==track.size) throw Error("Eksik akış.");
    return result;
  } catch(e) { await writer.abort().catch(()=>{}); throw e; }
}
