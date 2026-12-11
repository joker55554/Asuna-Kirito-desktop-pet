/* Verify both packaged pet renderers through a loopback-only test debugging port. */
const assert = require('node:assert/strict');
const sleep = ms => new Promise(resolve=>setTimeout(resolve,ms));
async function test(tab){
 const ws=new WebSocket(tab.webSocketDebuggerUrl);
 await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject;});
 try{
  const result=new Promise((resolve,reject)=>{ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id===1){if(m.error||m.result?.exceptionDetails)reject(Error(JSON.stringify(m)));else resolve(m.result.result.value);}};});
  ws.send(JSON.stringify({id:1,method:'Runtime.evaluate',params:{awaitPromise:true,returnByValue:true,expression:`(async()=>{
    for(let i=0;i<200&&(typeof state==='undefined'||!state);i++)await new Promise(r=>setTimeout(r,50));
    if(typeof state==='undefined'||!state)return false;
    const initial=state;
    for(const key of ['k-sao','k-alo','k-academy','k-ggo','a-sao','a-alo','a-stacia','a-casual']){
      const image=new Image();image.src='assets/'+key+'.png';await image.decode();
      if(image.naturalWidth!==1008||image.naturalHeight!==1200)return false;
    }
    for(let j=0;j<30;j++){
      if(ctx.getImageData(0,0,336,400).data.some((x,i)=>i%4===3&&x>100))return initial.key;
      await new Promise(r=>setTimeout(r,100));
    }return false;
  })()`}}));
  return await result;
 }finally{ws.close();}
}
(async()=>{
 for(let i=0;i<60;i++){
   let tabs;try{tabs=await(await fetch('http://127.0.0.1:19287/json/list')).json();}catch{await sleep(500);continue;}
   const pets=tabs.filter(t=>t.type==='page'&&t.url.endsWith('/pet.html'));
   if(pets.length===2){
     try {
       assert.deepEqual((await Promise.all(pets.map(test))).sort(),['a-sao','k-sao']);
       console.log('Both pet windows rendered; eight costume sheets decoded.');return;
     } catch(error) {
       if(!error.message.includes('context was destroyed'))throw error;
     }
   }
   await sleep(500);
 }throw Error('Both pet windows did not open');
})().catch(e=>{console.error(e);process.exitCode=1;});
