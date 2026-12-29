'use strict'
const audio=$('audio')
let mix=null, solo=null, clip=null, mixPosition=0, working=false
const clock=n=>{
  const seconds=Math.round(n||0)
  return [Math.floor(seconds/3600)||null,Math.floor(seconds/60)%60,seconds%60]
    .filter(v=>v!==null).map((v,i)=>i?String(v).padStart(2,'0'):v).join(':')
}
const current=()=>db.folders[db.Selected]
const switchButton=(act,label,on,key='')=>`<button class="toggle" role="switch" aria-label="${esc(label)}" aria-checked="${on}" data-act="${act}" data-id="${key}"><span></span></button>`
const total=s=>(+s.Minutes*60)+(+s.Seconds)+(+s.Extra)
function mixer(){
  const aside=$('aside')
  aside.hidden=!prefs.panel||view==='settings'
  const s=current().settings
  const field=(key,units,max=5)=>`<label class="number"><input aria-label="${key}" maxlength="${max}" data-mix="${key}" value="${esc(s[key])}" placeholder="${key==='Count'?'Auto':'0'}"><span>${units}</span></label>`
  const item=(text,control)=>`<div class="mixitem"><span>${text}</span>${control}</div>`
  aside.innerHTML=`<div class="spread"><h2>Mix settings</h2>${ib('panel','Collapse mix settings','PanelRightClose')}</div>
    <div class="mixfields">
    <label class="field" for="source">Source folder</label>
    <select id="source">${db.folders.map(f=>`<option value="${f.id}" ${f.id===db.Selected?'selected':''}>${esc(f.name)}</option>`).join('')}</select>
    <div class="field">Video length</div>
    <div class="row times">${field('Minutes','min',3)}<b>:</b>${field('Seconds','sec',2)}</div>
    ${item('Extra time',field('Extra','sec',4))}
    ${item('Mix length','<b id="duration"></b>')}
    <hr>
    ${item('Track count',field('Count','',4))}
    ${item('Crossfade',field('Fade','sec'))}
    ${item('Repeat if needed',switchButton('mixswitch','Repeat if needed',s.Repeat,'Repeat'))}
    <hr>
    ${item('Match loudness',switchButton('mixswitch','Match loudness',s.Match,'Match'))}
    ${item('Target level',field('Level','LUFS'))}
    </div>
    ${btn('shuffle',mix?'Reshuffle mix':'Shuffle mix','Shuffle','btn primary shuffle')}`
  updateTotal()
}
function updateTotal(){
  const s=current().settings
  $('#duration').textContent=Number.isInteger(total(s))&&total(s)>0?clock(total(s)):'—'
  $('[data-mix="Level"]').disabled=!s.Match
}
function saveMix(){
  updateTotal()
  call('settings',{folder:db.Selected,settings:current().settings}).catch(handle)
}
$('aside').addEventListener('input',e=>{
  const key=e.target.dataset.mix
  if(!key)return
  current().settings[key]=e.target.value.trim()
  saveMix()
})
$('aside').addEventListener('change',e=>{
  if(e.target.id==='source')chooseFolder(Number(e.target.value))
})
$('aside').addEventListener('focusin',e=>{if(e.target.dataset.mix)e.target.select()})
function setBusy(on,label=''){
  working=on
  for(const node of [$('header'),$('#workspace'),$('footer')])node.inert=on
  if(on){
    modal('busy',label,'<p id="task"></p><div class="progress"><div></div></div><div class="modalfoot">'+btn('cancel','Cancel')+'</div>')
    $('.modalhead .bare').hidden=true
  }else if(mode==='busy')closeModal()
}
bridge.onProgress(({progress,message})=>{
  if(mode!=='busy')return
  $('#task').textContent=message
  $('.progress div').style.width=progress+'%'
})
async function job(title,op,args){
  if(working)throw Error('Another task is running.')
  setBusy(true,title)
  try{return await call(op,args)}finally{setBusy(false)}
}
async function shuffle(skipMissing=false){
  const s=current().settings
  if(![s.Minutes,s.Seconds,s.Extra].every(v=>/^\d*$/.test(v)))return toast('Enter whole minutes and seconds.')
  $('#toast').textContent=''
  const result=await job('Shuffling tracks','shuffle',{folder:db.Selected,settings:s,skipMissing})
  if(result.missing)return confirmAction('Skip unavailable tracks?',result.missing+' files have moved or changed. Shuffle the remaining tracks?','Shuffle',()=>shuffle(true))
  stopAudio()
  solo=null
  mix=result
  mixPosition=0
  go('queue')
}
function stopAudio(){
  audio.pause()
  audio.removeAttribute('src')
  audio.load()
  clip=null
}
function returnToMix(){
  if(!solo)return
  stopAudio()
  solo=null
  transport()
}
async function startAudio(item,offset=0,autoplay=true){
  try{
    if(!item.url){
      Object.assign(item,await job(item===mix?'Preparing mix':'Loading track',item===mix?'preview':'listen',{song:item.path}))
    }
    clip=item
    audio.src=item.url
    audio.currentTime=offset
    transport()
    if(autoplay)await audio.play()
  }catch(e){
    stopAudio()
    if(item===solo)solo=null
    transport()
    throw e
  }
}
async function playTrack(song){
  if(clip && clip===mix)mixPosition=audio.currentTime
  stopAudio()
  solo={...song}
  await startAudio(solo)
}
async function jump(seconds){
  returnToMix()
  if(!mix)return
  mixPosition=seconds
  if(clip!==mix)return startAudio(mix,seconds)
  audio.currentTime=seconds
  await audio.play()
}
async function playPause(){
  if(!clip)return mix?jump(mixPosition):null
  if(audio.paused)await audio.play()
  else audio.pause()
}
async function exportMix(){
  if(!mix)return
  const result=await job('Exporting mix','export',{name:mix.name+' - '+clock(mix.seconds).replaceAll(':','-'),directory:db.Output})
  if(!result)return
  db.Output=result.Output
  if(view==='settings')settingsPage()
  toast(result.warning||'WAV saved to '+result.Output)
}
function transport(){
  const item=solo||mix
  $('footer').innerHTML=`<button id="play" title="Play or pause (Space)" aria-label="Play or pause" data-act="play" ${item?'':'disabled'}></button>
    <div class="now"><strong class="ell"></strong><small></small></div>
    <canvas id="wave" tabindex="0" role="slider" aria-label="Playback position" aria-valuemin="0" aria-valuemax="${Math.round(item?.seconds||0)}"></canvas>
    ${solo && mix?ib('return','Return to mix','ListMusic'):''}
    <button class="btn" data-act="panel" aria-pressed="${prefs.panel&&view!=='settings'}">${icon('SlidersHorizontal',17)}<span>Mix settings</span></button>
    <button class="btn primary" data-act="${mix?'export':'shuffle'}">${mix?icon('Download',17)+'Export WAV':icon('Shuffle',17)+'Shuffle mix'}</button>
    ${ib('exportmenu','Export options','Ellipsis')}`
  $('#wave').onpointerdown=e=>{
    if(!item)return
    const canvas=e.currentTarget
    canvas.setPointerCapture(e.pointerId)
    const seek=evt=>{
      const pos=Math.min(item.seconds,Math.max(0,evt.offsetX/canvas.clientWidth*item.seconds))
      if(clip)audio.currentTime=pos
      else mixPosition=pos
      tick()
    }
    seek(e)
    canvas.onpointermove=seek
    canvas.onlostpointercapture=()=>canvas.onpointermove=null
  }
  $('#wave').onkeydown=e=>{
    if(!item||!['ArrowRight','ArrowLeft'].includes(e.key))return
    e.preventDefault()
    const t=Math.min(item.seconds,Math.max(0,(clip?audio.currentTime:mixPosition)+(e.key==='ArrowRight'?5:-5)))
    if(clip)audio.currentTime=t
    else mixPosition=t
    tick()
  }
  updatePlayback()
}
function updatePlayback(){
  if(!$('#play'))return
  $('#play').innerHTML=icon(audio.paused?'Play':'Pause',19)
  tick()
}
function tick(){
  const item=solo||mix
  const time=clip?audio.currentTime:mixPosition
  const name=solo?.title||mix?.parts.findLast(p=>p.start<=time)?.title||'Mix preview'
  const label=$('.now strong')
  if(!label)return
  label.textContent=name
  label.title=name
  $('.now small').textContent=clock(time)+'  /  '+clock(item?.seconds)
  const canvas=$('#wave')
  canvas.setAttribute('aria-valuenow',Math.round(time))
  const d=devicePixelRatio,w=canvas.clientWidth,h=canvas.clientHeight
  canvas.width=w*d;canvas.height=h*d
  const ctx=canvas.getContext('2d')
  ctx.scale(d,d)
  const style=getComputedStyle(document.documentElement)
  const accent=style.getPropertyValue('--green-edge').trim()
  const subdued=style.getPropertyValue('--muted').trim()
  for(let x=1;x<w;x+=3){
    const peak=item?.peaks?.[Math.floor(x/w*item.peaks.length)]
    const height=peak==null?(item?6:2):Math.max(2,peak*h)
    ctx.fillStyle=x/w<time/item?.seconds?accent:subdued
    ctx.globalAlpha=item?.peaks?1:.54
    ctx.fillRect(x,(h-height)/2,1.6,height)
  }
  ctx.globalAlpha=1
  if(item===mix&&mix){
    ctx.fillStyle=subdued
    for(const part of mix.parts.slice(1))ctx.fillRect(w*part.start/mix.seconds,5,1,h-10)
  }
  if(item){
    ctx.fillStyle=accent
    ctx.fillRect(w*time/item.seconds,0,2,h)
  }
}
audio.onplay=audio.onpause=updatePlayback
audio.ontimeupdate=tick
audio.onended=()=>{audio.currentTime=0;mixPosition=solo?mixPosition:0;updatePlayback()}
window.addEventListener('resize',tick)


