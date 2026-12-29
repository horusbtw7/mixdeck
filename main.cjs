const {app,BrowserWindow,Menu,dialog,ipcMain,protocol,shell}=require('electron')
const fs=require('node:fs'), path=require('node:path')
const {spawn}=require('node:child_process')
const {createInterface}=require('node:readline')
const {Readable}=require('node:stream')
const {randomUUID}=require('node:crypto')

const testing=!app.isPackaged && process.env.DECK_TEST_HOME
const home=testing||path.join(process.env.LOCALAPPDATA,'Mixdeck')
const root=app.isPackaged?path.dirname(process.execPath):__dirname
const covers=path.join(home,'Covers')
const profile=path.join(home,'Interface')
fs.mkdirSync(profile,{recursive:true})
fs.mkdirSync(covers,{recursive:true})
app.setPath('userData',profile)
app.setAppUserModelId('Horus.AudioDeck')
protocol.registerSchemesAsPrivileged([{scheme:'deck',privileges:{corsEnabled:true,standard:true,secure:true,stream:true,supportFetchAPI:true}}])
let win,engine,sequence=0,stopping=false
const pending=new Map()
const media=new Map()

function startEngine(){
  engine=spawn(path.join(root,'Engine.exe'),[home],{windowsHide:true})
  let issue=''
  engine.stderr.on('data',s=>issue+=s)
  createInterface({input:engine.stdout}).on('line',line=>{
    const reply=JSON.parse(line)
    if(reply.progress!==undefined){
      if(win&&!win.isDestroyed())win.webContents.send('progress',reply)
      return
    }
    const job=pending.get(reply.id)
    if(!job)return
    pending.delete(reply.id)
    if(reply.error)job.reject(Error(reply.error))
    else job.resolve(reply.result)
  })
  function failed(error){
    engine=null
    for(const job of pending.values())job.reject(error)
    pending.clear()
    if(!stopping){
      dialog.showErrorBox('Audio Deck',error.message)
      app.quit()
    }
  }
  engine.once('error',failed)
  engine.once('exit',()=>{if(engine)failed(Error(issue||'The audio engine closed.'))})
}
function send(op,body={}){
  return new Promise((resolve,reject)=>{
    const id=++sequence
    pending.set(id,{resolve,reject,op})
    engine.stdin.write(JSON.stringify({...body,op,id})+'\n')
  })
}
function cancel(){
  for(const [id,job] of pending){
    if(['import','refresh','listen','preview','export'].includes(job.op))
      engine.stdin.write(JSON.stringify({op:'cancel',id})+'\n')
  }
}
function stream(request){
  const url=new URL(request.url),name=url.pathname.slice(1)
  if(!/^[\da-f-]+\.(jpg|wav)$/.test(name))return new Response(null,{status:404})
  const file=url.host==='cover'&&name.endsWith('.jpg')?path.join(covers,name):media.get(name)
  if(!file||!fs.existsSync(file))return new Response(null,{status:404})
  const size=fs.statSync(file).size
  const range=request.headers.get('Range')?.match(/^bytes=(\d+)-(\d*)/)
  const start=range?Number(range[1]):0,end=range?.[2]?Math.min(size-1,Number(range[2])):size-1
  if(start>end)return new Response(null,{status:416})
  const headers={'Access-Control-Allow-Origin':'*','Content-Type':name.endsWith('.jpg')?'image/jpeg':'audio/wav','Accept-Ranges':'bytes','Content-Length':String(end-start+1)}
  if(range)headers['Content-Range']='bytes '+start+'-'+end+'/'+size
  const input=fs.createReadStream(file,{start,end})
  request.signal.addEventListener('abort',()=>input.destroy(),{once:true})
  return new Response(Readable.toWeb(input),{status:range?206:200,headers})
}
async function dispatch(op,body){
  switch(op){
    case 'theme':{
      const light=body==='light'
      win.setTitleBarOverlay({color:light?'#ffffff':'#151617',symbolColor:light?'#484e55':'#a1a4a6',height:69})
      return
    }
    case 'pick':{
      const filters=[{name:'Audio files',extensions:'mp3 wav flac m4a ogg opus aac aiff aif wma mp2 alac mka weba caf ac3 oga wv ape webm mp4'.split(' ')}]
      const result=await dialog.showOpenDialog(win,body.directory?
        {properties:['openDirectory','multiSelections']}:{filters,properties:['openFile','multiSelections']})
      return result.filePaths
    }
    case 'export':{
      const clean=body.name.replace(/[<>:"/\\|?*]/g,'-')
      const defaultPath=path.join(body.directory||app.getPath('music'),clean+' - '+new Date().toISOString().replace(/[:.]/g,'-')+'.wav')
      const choice=testing?{filePath:path.join(home,'test.wav')}:await dialog.showSaveDialog(win,{defaultPath,filters:[{name:'Wave audio',extensions:['wav']}]})
      if(!choice.filePath)return null
      return send(op,{output:choice.filePath})
    }
    case 'folder':{
      if(body.cover){
        if(!body.cover.startsWith('data:image/jpeg;base64,'))throw Error('Invalid cover')
        const file=randomUUID()+'.jpg'
        fs.writeFileSync(path.join(covers,file),Buffer.from(body.cover.split(',')[1],'base64'))
        body.cover=file
      }
      return send(op,body)
    }
    case 'listen':case 'preview':{
      const result=await send(op,body)
      for(const [key,file] of media)if(!fs.existsSync(file))media.delete(key)
      const key=path.basename(result.file)
      media.set(key,result.file)
      return {url:'deck://audio/'+key,peaks:result.peaks}
    }
    case 'openOutput':{
      const info=await send('info')
      if(info.Output && fs.statSync(info.Output).isDirectory())return shell.openPath(info.Output)
      return
    }
    case 'cancel':return cancel()
    case 'info':case 'select':case 'settings':case 'cue':case 'delete':case 'remove':
    case 'import':case 'refresh':case 'shuffle':return send(op,body)
    default:throw Error('Unsupported operation')
  }
}
if(!app.requestSingleInstanceLock())app.quit()
else {
  app.on('second-instance',()=>{if(win){win.restore();win.focus()}})
  app.whenReady().then(()=>{
    Menu.setApplicationMenu(null)
    protocol.handle('deck',stream)
    startEngine()
    ipcMain.handle('command',async(event,op,body)=>{
      if(event.sender!==win.webContents)return
      try{return {data:await dispatch(op,body)}}catch(error){return {error:error.message}}
    })
    win=new BrowserWindow({
      width:1350,height:890,minWidth:925,minHeight:650,show:false,backgroundColor:'#101112',
      icon:path.join(__dirname,'assets','ad.png'),title:'Audio Deck',titleBarStyle:'hidden',
      titleBarOverlay:{color:'#151617',symbolColor:'#a1a4a6',height:69},
      webPreferences:{preload:path.join(__dirname,'preload.cjs'),contextIsolation:true,sandbox:true,nodeIntegration:false}
    })
    win.webContents.setWindowOpenHandler(()=>({action:'deny'}))
    win.webContents.on('will-navigate',e=>e.preventDefault())
    win.once('ready-to-show',()=>win.show())
    win.on('close',event=>{
      if([...pending.values()].some(job=>['export','import','refresh'].includes(job.op))){
        const answer=dialog.showMessageBoxSync(win,{type:'question',message:'Cancel the current task and exit?',buttons:['Keep working','Cancel task and exit'],defaultId:0,cancelId:0})
        if(answer===0){event.preventDefault();return}
      }
      stopping=true
      if(engine && !engine.stdin.writableEnded){cancel();engine.stdin.end()}
    })
    win.loadFile(path.join(__dirname,'ui','index.html'))
  })
  app.on('window-all-closed',()=>app.quit())
}



