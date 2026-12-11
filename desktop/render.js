const canvas=document.querySelector('canvas'), ctx=canvas.getContext('2d');
const bubble=document.querySelector('output'),form=document.querySelector('form'),input=form.querySelector('input');
const images=new Map();
let state, aim=0, shift=0, since=0, bubbleTimer;
window.pet.listen('pose',s=>{
 if(!state || state.pose!==s.pose)since=performance.now();
 state=s;if(!images.has(s.key)){const im=new Image();im.src='assets/'+s.key+'.png';images.set(s.key,im);}
});
function show(value){bubble.textContent=value;bubble.hidden=false;clearTimeout(bubbleTimer);bubbleTimer=setTimeout(()=>bubble.hidden=true,5000);}
window.pet.listen('line',show);window.pet.listen('voiceError',()=>{bubble.title='请安装日语系统声音，Linux 还需要 espeak-ng。';});
window.pet.listen('edit',()=>{form.hidden=false;input.focus();});
form.onsubmit=e=>{e.preventDefault();window.pet.action('speak',input.value);form.hidden=true;input.value='';};
document.querySelector('#close').onclick=()=>form.hidden=true;
canvas.onpointerdown=e=>{if(e.button===0){canvas.setPointerCapture(e.pointerId);window.pet.action('hold');}};
canvas.onlostpointercapture=()=>window.pet.action('drop');
canvas.onpointermove=e=>{aim=(e.clientX/innerWidth-.5)*2;};
canvas.onpointerleave=()=>aim=0;
document.oncontextmenu=e=>{e.preventDefault();window.pet.action('menu');};
function draw(){
 requestAnimationFrame(draw);
 if(!state)return;
 const im=images.get(state.key);if(!im?.naturalWidth)return;
 const t=performance.now(),age=t-since,blink=t%3900;
 const n=state.pose==='sit'?8:state.pose==='walk'?[3,4,5,4][Math.floor(age/160)%4]:state.pose==='wave'?6+Math.floor(age/200)%2:blink<85?2:blink<135?1:0;
 const facesRight=['k-sao','k-alo'].includes(state.key);
 shift+=(aim-shift)*.18;
 ctx.clearRect(0,0,336,400);ctx.save();
 if(facesRight!==state.right){ctx.translate(336,0);ctx.scale(-1,1);}
 const sx=n%3*336,sy=Math.floor(n/3)*400;
 for(let y=0;y<400;y+=4){const depth=(1-y/400)**1.7;ctx.drawImage(im,sx,sy+y,336,4,(facesRight===state.right?1:-1)*shift*8*depth, y,336,4);}
 ctx.restore();
}
draw();
