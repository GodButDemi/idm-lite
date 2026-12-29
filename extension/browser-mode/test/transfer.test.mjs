import {test} from "node:test";
import assert from "node:assert/strict";
import {transfer} from "../chrome/disk.mjs";
const track={size:6,url:"https://example.org/file.mp4"};
function fixture(){
 const parts=[];
 let aborted=false;
 const file={
   createWritable:async()=>({
     write:async chunk=>parts.push(chunk),close:async()=>{},abort:async()=>{aborted=true;}
   }),
   getFile:async()=>new Blob(parts),
 };
 return {file,aborted:()=>aborted};
}
test("restarts an incomplete track at the next exact byte, no cookies",async()=>{
 const {file}=fixture();
 const progress=[];
 const out=await transfer(track,file,new AbortController().signal,n=>progress.push(n),async(url,init)=>{
   assert.equal(init.credentials,"omit");
   assert.equal(init.redirect,"error");
   if(!progress.length)return new Response("abc");
   assert.equal(init.headers.Range,"bytes=3-");
   return new Response("def",{status:206,headers:{"Content-Range":"bytes 3-5/6","Content-Length":"3"}});
 });
 assert.equal(await out.text(),"abcdef");
 assert.deepEqual(progress,[3,6]);
});
for(const [title,second] of [
  ["rejected range",()=>new Response("abcdef")],
  ["wrong offset",()=>new Response("def",{status:206,headers:{"Content-Range":"bytes 1-3/6"}})],
  ["access denied",()=>new Response(null,{status:403})],
  ["overrun",()=>new Response("defg",{status:206,headers:{"Content-Range":"bytes 3-5/6"}})]
]){
 test(title+" aborts without commit",async()=>{
  const f=fixture();
  let n=0;
  await assert.rejects(transfer(track,f.file,new AbortController().signal,()=>{},async()=>n++?second():new Response("abc")));
  assert.equal(n,2);
  assert.equal(f.aborted(),true);
 });
}
test("user cancellation never commits an incomplete file",async()=>{
 const f=fixture(),ctl=new AbortController();
 await assert.rejects(transfer(track,f.file,ctl.signal,()=>ctl.abort(),async()=>new Response("abcdef")));
 assert.equal(f.aborted(),true);
});
