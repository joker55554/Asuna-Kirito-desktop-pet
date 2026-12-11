const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('pet',{
  action:(action,arg)=>ipcRenderer.send('pet-action',action,arg),
  listen:(event,callback)=>{if(['pose','line','edit','voiceError'].includes(event))ipcRenderer.on(event,(_,value)=>callback(value));}
});
