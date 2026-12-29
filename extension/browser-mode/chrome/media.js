// Only inspect visible players and their declared sources, never page links.
(() => {
  const visible=[...document.querySelectorAll("video")].map(v=>{
    const r=v.getBoundingClientRect();
    const w=Math.min(r.right,innerWidth)-Math.max(r.left,0);
    const h=Math.min(r.bottom,innerHeight)-Math.max(r.top,0);
    return {v,area:w>80 && h>54 ? w*h : 0};
  }).filter(({v,area})=>area && !v.closest('[hidden],[aria-hidden="true"],[data-ad-slot]') &&
    (!v.checkVisibility || v.checkVisibility({opacityProperty:true,visibilityProperty:true})))
    .sort((a,b)=>Number(a.v.paused)-Number(b.v.paused)||b.area-a.area);
  const v=visible[0]?.v;
  if(!v || v.srcObject || v.mediaKeys || v.duration===Infinity || v.error) return {files:[]};
  const queue = [{url:v.currentSrc,height:v.videoHeight||0},{url:v.src,height:0}];
  for(const s of v.querySelectorAll("source[src]")){
    const label=s.getAttribute("data-quality")||s.getAttribute("label")||s.getAttribute("res")||s.getAttribute("height")||"";
    queue.push({url:s.src,height:Number(label.match(/\d+/)?.[0])||0});
  }
  const files=[];
  for(const f of queue.sort((a,b)=>b.height-a.height)) {
    try {
      const u=new URL(f.url);
      if(u.protocol!=="https:"||u.origin!==location.origin||u.search||u.username||u.password||!/\.(mp4|mov|webm)$/i.test(u.pathname)) continue;
      u.hash="";
      if (!files.some(x=>x.url===u.href)) files.push({url:u.href,height:f.height});
    } catch { /* Missing source. */ }
  }
  return {files,page:location.origin,title:v.title||document.title};
})()
