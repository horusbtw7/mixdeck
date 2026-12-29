const {contextBridge,ipcRenderer,webUtils}=require('electron')
contextBridge.exposeInMainWorld('deck',{
  run:(op,args)=>ipcRenderer.invoke('command',op,args),
  onProgress:callback=>ipcRenderer.on('progress',(_,data)=>callback(data)),
  pathFor:file=>webUtils.getPathForFile(file)
})
