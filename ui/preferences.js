'use strict'
const PREF_KEY='deck:preferences:1'
const defaults=Object.freeze({
  theme:'dark',accent:null,start:'folders',folders:2,recent:true,recentLimit:6,
  sortFolders:'name',sortTracks:'name',panel:false
})
const options={theme:['dark','light','system'],start:['folders','all','queue'],folders:[0,1,2,3,4]}
const isColor=value=>typeof value==='string'&&/^#[0-9a-f]{6}$/i.test(value)
const validLimit=value=>Number.isSafeInteger(value)&&value>=0
let prefs={...defaults}
try{Object.assign(prefs,JSON.parse(localStorage.getItem(PREF_KEY)))}catch{}
const prefersLight=matchMedia('(prefers-color-scheme: light)')
const sizes=['Smallest','Small','Medium','Large','Largest']
function brightness(hex){
  const [r,g,b]=hex.slice(1).match(/../g).map(x=>parseInt(x,16)/255)
    .map(c=>c<=.04045?c/12.92:((c+.055)/1.055)**2.4)
  return r*.2126+g*.7152+b*.0722
}
function applyAccent(root,light){
  const color=currentAccent()
  root.toggleAttribute('data-custom',true)
  const rgb=color.slice(1).match(/../g).map(x=>parseInt(x,16))
  let detail=color
  // Keep small text and thin indicators readable on the current surface.
  for(let step=1;step<=20&&(light?brightness(detail)>.13:brightness(detail)<.36);step++){
    detail='#'+rgb.map(v=>Math.round(v+((light?0:255)-v)*step/20).toString(16).padStart(2,'0')).join('')
  }
  root.style.setProperty('--accent',color)
  root.style.setProperty('--accent-ink',brightness(color)>.179?'#000':'#fff')
  root.style.setProperty('--green',detail)
  root.style.setProperty('--green-edge',detail)
  root.style.setProperty('--green-wash','color-mix(in srgb,var(--green) 10%,var(--panel))')
}
function currentAccent(){
  return prefs.accent||'#cdb1ff'
}
function applySettings(){
  const light=prefs.theme==='light'||(prefs.theme==='system'&&prefersLight.matches)
  const root=document.documentElement
  const theme=light?'light':'dark'
  if(theme!==root.dataset.theme) {
    root.dataset.theme=theme
    call('theme',theme).catch(handle)
  }
  applyAccent(root,light)
  if($('#accent-picker')){
    $('#accent-picker').value=currentAccent()
    if(document.activeElement!==$('#accent-hex'))$('#accent-hex').value=currentAccent()
    $('#reset-accent').disabled=!prefs.accent
  }
  root.dataset.folders=prefs.folders
}
function remember(changes){
  Object.assign(prefs,changes)
  try{localStorage.setItem(PREF_KEY,JSON.stringify(prefs))}catch{toast('Could not save preferences on this PC.')}
  applySettings()
  if($('#theme-list'))markThemes()
}
prefersLight.addEventListener('change',applySettings)
view=prefs.start
applySettings()
function sizing(key){
  const name='Folder size'
  return `<div class="resizer" data-key="${key}">
    <button data-act="smaller" data-id="${key}" aria-label="Decrease ${name.toLowerCase()}" ${prefs[key]===0?'disabled':''}>${icon('Minus',15)}</button>
    <input type="range" aria-label="${name}" aria-valuetext="${sizes[prefs[key]]}" data-scale="${key}" min="0" max="4" value="${prefs[key]}" step="1">
    <button data-act="larger" data-id="${key}" aria-label="Increase ${name.toLowerCase()}" ${prefs[key]===4?'disabled':''}>${icon('Plus',15)}</button>
    <output>${sizes[prefs[key]]}</output></div>`
}
function adjust(key,level){
  if(key!=='folders'||!options[key].includes(level))return

  remember({[key]:level})
  for(const box of document.querySelectorAll('.resizer[data-key="'+key+'"]')){
    const input=box.querySelector('input')
    input.value=level
    input.setAttribute('aria-valuetext',sizes[level])
    box.querySelector('output').textContent=sizes[level]
    box.querySelector('[data-act=smaller]').disabled=level===0
    box.querySelector('[data-act=larger]').disabled=level===4
  }
}
function settingsPage(){
  const row=(name,text,control)=>`<div class="setting"><div class="grow"><strong>${name}</strong>${text?`<p>${text}</p>`:''}</div>${control}</div>`
  const toggle=(key,name,help)=>row(name,help,`<button class="toggle" type="button" role="switch" aria-label="${name}" aria-checked="${prefs[key]}" data-act="toggle" data-id="${key}"><span></span></button>`)
  const themes=[['dark','Dark','Moon'],['light','Light','Sun'],['system','System','Monitor']]

  $('#head').innerHTML=`<div class="hero"><div class="title"><h1>Settings</h1></div>${btn('resetprefs','Reset preferences','RotateCcw','text')}</div>`
  $('#body').innerHTML=`<div class="settings-columns">
    <section><h2>Appearance</h2>
    <div class="saved-themes">
      <div class="spread"><strong>Saved themes</strong>${btn('newtheme','Save current','Plus','btn thin')}</div>
      <div id="theme-list"></div>
    </div>
    <div class="theme-picker" role="group" aria-label="Theme">${themes.map(([key,name,sym])=>`<button data-act="theme" data-id="${key}" aria-pressed="${prefs.theme===key}">
      <span class="theme-demo ${key}"><span><i></i><i></i><i></i></span></span>
      <span class="row">${icon(sym,16)} ${name} ${icon('Check',16)}</span></button>`).join('')}</div>
    <div class="setting accent-row"><label for="accent-picker" class="grow">Accent color</label>
      <input type="color" id="accent-picker" value="${currentAccent()}">
      <input id="accent-hex" aria-label="Accent hex color" value="${currentAccent()}" maxlength="7" spellcheck="false">
      <button id="reset-accent" class="text" data-act="resetaccent" ${prefs.accent?'':'disabled'}>Reset</button>
    </div>
    ${row('Folder size','',sizing('folders'))}

    </section>
    <section><h2>Library</h2>
    ${row('Open on launch','',`<select aria-label="Open on launch" id="start-page">${[['folders','Folders'],['all','All tracks'],['queue','Mix queue']].map(([id,label])=>`<option value="${id}" ${prefs.start===id?'selected':''}>${label}</option>`).join('')}</select>`)}
    ${row('Recent tracks limit','Set to 0 to show every track.','<input id="recent-limit" aria-label="Recent tracks limit" type="number" required min="0" step="1" value="'+prefs.recentLimit+'">')}
    ${toggle('recent','Show recent tracks','Display the latest imports below your folders.')}
    <h2>Export</h2>
    ${row('Include a tracklist','Save a text file with timestamps beside the WAV.',switchButton('cue','Include a tracklist',db.Cue))}
    ${row('Last export folder',esc(db.Output||'Choose a location when you export.'),db.Output?btn('output','Open','FolderOpen','btn thin'):'')}
    <h2>Audio Deck</h2>
    ${row('Version 2.0.0','48 kHz · 24-bit stereo WAV',btn('help','Quick guide','CircleHelp','btn thin'))}
    </section>
  </div>`
  renderThemes()
}
document.addEventListener('input',e=>{
  const el=e.target
  if(el.dataset.scale)adjust(el.dataset.scale,Number(el.value))
  if(el.id==='start-page'&&options.start.includes(el.value))remember({start:el.value})
})

document.addEventListener('input',e=>{
  const el=e.target
  if(el.id==='recent-limit'&&validLimit(el.valueAsNumber))remember({recentLimit:el.valueAsNumber})
  if(el.id==='accent-picker'||el.id==='accent-hex'){
    const accent='#'+el.value.replace(/^#/,'').toLowerCase()
    if(isColor(accent))remember({accent})
    return
  }
})
document.addEventListener('focusout',e=>{
  if(e.target.id==='recent-limit')e.target.value=prefs.recentLimit
  if(e.target.id==='accent-hex')e.target.value=currentAccent()
})
