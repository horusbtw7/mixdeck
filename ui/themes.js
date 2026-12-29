'use strict'
const themeKey='audio-deck:themes:v1'
const modeIcons={dark:'Moon',light:'Sun',system:'Monitor'}
let savedThemes=[],themeEdit
try{
  const raw=JSON.parse(localStorage.getItem(themeKey))
  if(Array.isArray(raw))savedThemes=raw.filter(t=>typeof t?.name==='string'&&options.theme.includes(t.theme)
    &&(t.accent===null||isColor(t.accent)))
}catch{}
function themeSnapshot(name){
  return {name,theme:prefs.theme,accent:prefs.accent}
}
function markThemes(){
  document.querySelectorAll('#theme-list [data-act=usetheme]').forEach(button=>{
    const t=savedThemes[button.dataset.id]
    button.setAttribute('aria-pressed',t.theme===prefs.theme&&t.accent===prefs.accent)
  })
}
function renderThemes(){
  const list=$('#theme-list')
  list.innerHTML=savedThemes.map((t,i)=>{
    const accent=t.accent||'#cdb1ff'
    const colors=[accent]
    return '<div class="preset"><button data-act="usetheme" data-id="'+i+'" title="'+esc(t.name)+' · '+t.theme+'">'+
      icon(modeIcons[t.theme],16)+'<span class="ell">'+esc(t.name)+'</span><span class="theme-sample">'+
      colors.map(c=>'<i style="--sample:'+c+'"></i>').join('')+'</span>'+icon('Check',16)+'</button>'+
      ib('thememenu','Manage '+t.name,'Ellipsis',i)+'</div>'
  }).join('')||'<p>Save your display mode and accent together.</p>'
  markThemes()
}
function applyTheme(id){
  const {theme,accent}=savedThemes[id]
  const top=$('#theme-list').scrollTop
  remember({theme,accent})
  settingsPage()
  $('#theme-list').scrollTop=top
}
function themeName(id){
  themeEdit={id,action:'name'}
  const existing=savedThemes[id]
  modal('themeName',existing?'Rename theme':'Save current theme',
    '<label for="theme-name" class="field">Theme name</label><input id="theme-name" maxlength="48" autocomplete="off" value="'+esc(existing?.name||'')+'">'+footer('Save','committheme'))
  $('#theme-name').select()
}
function confirmTheme(id,action){
  themeEdit={id,action}
  const remove=action==='deletetheme'
  modal('themeConfirm',remove?'Delete theme?':'Update theme?',
    '<p>'+(remove?'Delete “'+esc(savedThemes[id].name)+'”? Your current appearance will stay the same.':
      'Replace “'+esc(savedThemes[id].name)+'” with your current display mode and accent?')+'</p>'+
    footer(remove?'Delete':'Update','committheme'))
}
function commitTheme(){
  const {id,action}=themeEdit
  const next=savedThemes.slice()
  if(action==='name'){
    const name=$('#theme-name').value.trim()
    if(!name)return toast('Enter a theme name.')
    if(next.some((t,i)=>String(i)!==id&&t.name.toLowerCase()===name.toLowerCase()))return toast('A theme with that name already exists.')
    if(id===undefined)next.unshift(themeSnapshot(name))
    else next[id]={...next[id],name}
  }else if(action==='deletetheme')next.splice(Number(id),1)
  else next[id]=themeSnapshot(next[id].name)
  try{localStorage.setItem(themeKey,JSON.stringify(next))}catch{return toast('Could not save themes on this PC.')}
  savedThemes=next
  closeModal()
  renderThemes()
  if(id===undefined)$('#theme-list').scrollTop=0
}

