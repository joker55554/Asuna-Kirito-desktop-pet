'use strict';
const {app, BrowserWindow, Menu, ipcMain, screen} = require('electron');
const fs = require('node:fs');
const path = require('node:path');
const {spawn} = require('node:child_process');
const suits = [
  [['k-sao','黑色长衣'],['k-alo','影精灵'],['k-academy','上级修剑士制服'],['k-ggo','幽灵子弹']],
  [['a-sao','血盟骑士团'],['a-alo','水精灵'],['a-stacia','创世神史提西亚'],['a-casual','结城明日奈私服']]
];
const pets = [];
const width = 206, height = 290;
let settings = {}, timer, lastMeeting = 0;
app.setName('Aincrad Desktop Pets');
if (process.platform === 'linux') app.commandLine.appendSwitch('ozone-platform','x11');
function save() {
  const file = path.join(app.getPath('userData'),'wardrobe.json');
  fs.writeFileSync(file+'.tmp',JSON.stringify(settings));
  fs.renameSync(file+'.tmp',file);
}
const clamp = (v,a,b) => Math.min(Math.max(a,v),Math.max(a,b));
function render(p) {
  if (!p.win.isDestroyed()) p.win.webContents.send('pose',{key:suits[p.id][p.suit][0],pose:p.pose,right:p.right});
}
function setPose(p,pose,ms) {
  p.pose=pose; p.until=Date.now()+ms; render(p);
}
function speak(p,line) {
  line=line.trim().slice(0,120);
  if (!line || p.win.isDestroyed()) return;
  p.win.webContents.send('line',line);
  if (!p.voice) return;
  if (p.audio) p.audio.kill();
  const mac=process.platform==='darwin';
  const args=mac?['-v',p.id?'Kyoko':'Otoya',line]:['-v',p.id?'ja+f3':'ja+m2','--stdin'];
  const child=spawn(mac?'/usr/bin/say':'espeak-ng',args,{stdio:['pipe','ignore','ignore']});
  child.on('error',()=>{ if (!p.win.isDestroyed()) p.win.webContents.send('voiceError'); });
  child.on('exit',code=>{if (p.audio===child) p.audio=null; if(code && !p.win.isDestroyed())p.win.webContents.send('voiceError');});
  child.stdin.on('error',()=>{});
  child.stdin.end(mac?'':line);
  p.audio=child;
}
const pick = list => list[Math.floor(Math.random()*list.length)];
async function talk(p,meeting=false) {
  const hour=new Date().getHours();
  let line=pick(hour<10?['おはよう。','今朝は早いね。']:hour>=19?['もう夜だね。','今日もお疲れさま。']:['いい天気だね。','ちょっと一息つこう。'])+
    pick(p.id?['キリト君も一緒にどう？','少し歩いてみようか。','ここで待っているね。']:['アスナも呼ぼうか。','そろそろ出発しよう。','もう少しここにいよう。']);
  if (meeting) line=pick(p.id?['キリト君、待ってたよ。','一緒に帰ろう、キリト君。']:['アスナ、一緒に行こう。','ここにいたのか、アスナ。']);
  const request=++p.request;
  if(settings.ollama){
    try {
      const response=await fetch('http://127.0.0.1:11434/api/generate',{method:'POST',headers:{'Content-Type':'application/json'},signal:AbortSignal.timeout(16000),body:JSON.stringify({
        model:'qwen2.5:1.5b',stream:false,prompt:'君は'+(p.id?'アスナ':'キリト')+'。'+(meeting?'相棒に出会った。':'デスクトップで一休みしている。')+'自然な短い日本語の台詞を一言だけ。',options:{num_predict:64}
      })});
      if(response.ok){const answer=(await response.json()).response?.trim();if(answer && /[ぁ-ヿ]/.test(answer))line=answer;}
    }catch{}
  }
  if(request===p.request) speak(p,line);
}
function menu(p){
  Menu.buildFromTemplate([
    {label:'换装',submenu:suits[p.id].map(([key,label],i)=>({label,type:'radio',checked:p.suit===i,click(){p.suit=i;settings['suit'+p.id]=key;save();render(p);}}))},
    {label:'挥手',click:()=>setPose(p,'wave',2400)},
    {label:p.pose==='sit'?'站起来':'坐下休息',click:()=>setPose(p,p.pose==='sit'?'idle':'sit',p.pose==='sit'?3500:Infinity)},
    {label:'散步',click:()=>setPose(p,'walk',5500)},
    {label:'说一句日语',click:()=>talk(p)},
    {label:'输入日文朗读…',click:()=>p.win.webContents.send('edit')},
    {label:'朗读日语',type:'checkbox',checked:p.voice,click:item=>{p.voice=item.checked;settings['voice'+p.id]=p.voice;save();if(!p.voice && p.audio)p.audio.kill();}},
    {label:'使用本机 Ollama 生成台词',type:'checkbox',checked:!!settings.ollama,click:item=>{settings.ollama=item.checked;save();}},
    {type:'separator'},{label:'退出双人桌宠',click:()=>app.quit()}
  ]).popup({window:p.win});
}
function create(id){
  const area=screen.getPrimaryDisplay().workArea;
  const x=clamp(area.x+area.width-width-(1-id)*145,area.x,area.x+area.width-width);
  const win=new BrowserWindow({x,y:area.y+area.height-height,width,height,show:false,transparent:true,frame:false,resizable:false,hasShadow:false,alwaysOnTop:true,skipTaskbar:true,webPreferences:{preload:path.join(__dirname,'preload.js'),sandbox:true,contextIsolation:true,nodeIntegration:false,backgroundThrottling:false}});
  const p={id,win,suit:Math.max(0,suits[id].findIndex(([k])=>k===settings['suit'+id])),right:!id,pose:'idle',voice:settings['voice'+id]!==false,request:0,until:Date.now()+3500+id*1700,vy:0};
  pets.push(p);
  win.webContents.setWindowOpenHandler(()=>({action:'deny'}));
  win.webContents.on('will-navigate',e=>e.preventDefault());
  win.webContents.on('did-finish-load',()=>{render(p);win.showInactive();});
  win.on('closed',()=>{p.request++;if(p.audio)p.audio.kill();});
  win.loadFile(path.join(__dirname,'pet.html'));
}
ipcMain.on('pet-action',(e,type,arg)=>{
  const p=pets.find(p=>!p.win.isDestroyed() && p.win.webContents===e.sender);
  if(!p)return;
  if(type==='menu')menu(p);
  if(type==='speak' && typeof arg==='string' && /[ぁ-ヿ一-龯]/.test(arg)){++p.request;speak(p,arg);}
  if(type==='hold'){
    const pos=screen.getCursorScreenPoint(),[x,y]=p.win.getPosition();
    p.drag={dx:pos.x-x,dy:pos.y-y,x:pos.x,y:pos.y,moved:false};setPose(p,'idle',4000);
  }
  if(type==='drop' && p.drag){const click=!p.drag.moved;p.drag=null;p.vy=0;if(click)talk(p);}
});
function advance(){
  const now=Date.now();
  for(const p of pets){
    if(p.win.isDestroyed())continue;
    const [oldX,oldY]=p.win.getPosition();
    let x=oldX,y=oldY;
    const pos=screen.getCursorScreenPoint();
    const area=(p.drag?screen.getDisplayNearestPoint(pos):screen.getDisplayMatching(p.win.getBounds())).workArea;
    const bottom=area.y+area.height-height;
    if(p.drag){
      x=pos.x-p.drag.dx;y=pos.y-p.drag.dy;
      if(Math.hypot(pos.x-p.drag.x,pos.y-p.drag.y)>4)p.drag.moved=true;
    }else if(y<bottom){
      p.vy=Math.min(30,p.vy+1.8);y=Math.min(bottom,y+p.vy);
    }else{
      y=bottom;p.vy=0;
      if(now>p.until){
        if(p.pose==='idle'){p.right=Math.random()>.5;setPose(p,'walk',2500+Math.random()*5000);}
        else setPose(p,'idle',3500+Math.random()*4500);
      }
      if(p.pose==='walk'){
        x+=p.right?2:-2;
        if(x<=area.x || x>=area.x+area.width-width){p.right=!p.right;render(p);}
      }
    }
    x=Math.round(clamp(x,area.x,area.x+area.width-width));y=Math.round(clamp(y,area.y,bottom));
    if(x!==oldX || y!==oldY)p.win.setPosition(x,y,false);
  }
  if(pets.length===2 && pets.every(p=>!p.win.isDestroyed() && !p.drag) && now-lastMeeting>45000){
    const [a,b]=pets.map(p=>p.win.getPosition());
    if(Math.abs(a[0]-b[0])<85 && Math.abs(a[1]-b[1])<15){lastMeeting=now;const p=pets[Math.floor(Math.random()*2)];setPose(p,'wave',1600);talk(p,true);}
  }
}
if(!app.requestSingleInstanceLock())app.quit();
else app.whenReady().then(()=>{
  try{settings=JSON.parse(fs.readFileSync(path.join(app.getPath('userData'),'wardrobe.json'),'utf8'))||{};}catch{}
  app.dock?.hide();create(0);create(1);timer=setInterval(advance,36);
});
app.on('window-all-closed',()=>app.quit());
app.on('will-quit',()=>clearInterval(timer));
