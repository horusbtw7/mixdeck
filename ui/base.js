'use strict'
const $=s=>document.querySelector(s)
const dialog=$('#dialog'), popup=$('#float'), bridge=window.deck
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
const icon=window.icon=(name,n=18)=>`<svg viewBox="0 0 24 24" aria-hidden="true" style="--size:${n}px" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${symbols[name]||''}</svg>`
const palette=['#cbb0ff','#9bbaff','#ff8d6f','#73ddc1','#ffc757','#f5a9ce']
const btn=(act,label,sym='',cls='btn',id='')=>`<button type="button" class="${cls}" data-act="${act}" data-id="${esc(id)}">${sym?icon(sym,17):''}${esc(label)}</button>`
const ib=(act,label,sym,id='',cls='bare',n=18)=>`<button type="button" class="${cls}" data-act="${act}" data-id="${esc(id)}" title="${esc(label)}" aria-label="${esc(label)}">${icon(sym,n)}</button>`
const count=(n,word='track')=>n+' '+word+(n===1?'':'s')

const imageURL=id=>'deck://cover/'+id
let db,view='folders',query='',mode='',crop,afterClose,toastTimer,menuOwner
function toast(msg){
  if(dialog.open){const line=$('#error');if(line) line.textContent=msg;return}
  $('#toast').textContent=msg;clearTimeout(toastTimer)
  toastTimer=setTimeout(()=>$('#toast').textContent='',3600)
}
async function read(promise){
  const r=await promise
  if(r.error) throw Error(r.error)
  return r.data
}
const call=(method,args)=>read(bridge.run(method,args))
function handle(err){toast(err.message||String(err))}
function monogram(name){
  const words=name.trim().split(/[\s_\-.]+/).filter(Boolean)
  return (words.length>1?words[0][0]+words[1][0]:Array.from(name).slice(0,2).join('')).toUpperCase()
}
function art(p,mini=false){
  if(p.cover) return `<img draggable="false" alt="" src="${imageURL(p.cover)}">`
  const id='a'+p.id+(mini?'m':'')
  return `<span class="art" style="--tint:${palette[p.tint]}">
    <svg viewBox="0 0 320 180" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
      <defs><pattern id="${id}" width="4" height="4" patternUnits="userSpaceOnUse"><circle cx="1" cy="1" r=".78" fill="#0c1305" opacity=".4"/></pattern>
      <pattern id="${id}l" width="9" height="9" patternUnits="userSpaceOnUse" patternTransform="rotate(31)"><path d="M0 0V9" stroke="#0c1305" stroke-width="4" opacity=".13"/></pattern></defs>
      <path d="M-14 0H99L-10 180H-14ZM231 180 341 -2V180Z" fill="url(#${id}l)"/>
      <path d="M-8 0H60L-8 113ZM320 69 253 180H320Z" fill="url(#${id})"/>
      <path d="M100 0H117L8 180H-9ZM218 180H226L335 0H327Z" fill="#141c00" opacity=".08"/>
      <path d="M0 159 95 0H78L0 129ZM320 118 282 180H320Z" fill="#171d0f" opacity=".13"/>
      <path d="M10 160h11l-5 9H5zm15 0h11l-5 9H20zm15 0h11l-5 9H35z" fill="#191e13"/>
    </svg><span class="mark">${esc(monogram(p.name))}</span></span>`
}
function folderCard(p,amount=p.songs.length){
  return `<article class="folder" data-folder="${p.id}" style="--tint:${palette[p.tint]}">
    <button class="foldermain" data-act="folder" aria-label="Open ${esc(p.name)}" data-id="${p.id}" title="${esc(p.name)}">
      <span class="jacket"><svg viewBox="0 0 320 198" preserveAspectRatio="none" class="back">
      <path fill="currentColor" opacity=".76" d="M0 25V10Q0 0 10 0H100Q105 0 110 5L119 13Q123 17 129 17H309Q320 17 320 28V175H0Z"/></svg>
      <span class="cover ${p.cover?'photo':''}">${art(p)}</span></span>
      <span class="folderfoot"><b class="ell">${esc(p.name)}</b><small>${count(amount)}</small></span>
    </button>
    <div style="position:absolute;inset:0 0 auto;aspect-ratio:1.61;pointer-events:none"><div style="pointer-events:auto">${ib('cover','Change cover','Camera',p.id,'coverbtn',16)}</div></div>
    ${ib('foldermenu','Folder options','Ellipsis',p.id,'bare more',20)}</article>`
}
function hideMenu(){popup.innerHTML='';menuOwner=null}
function menu(target,html){
  if(target===menuOwner){hideMenu();return}
  menuOwner=target
  popup.innerHTML=html
  const r=target.getBoundingClientRect()
  popup.style.left=Math.max(10,Math.min(innerWidth-popup.offsetWidth-16,r.right-popup.offsetWidth))+'px'
  popup.style.top=(r.bottom+popup.offsetHeight+18>innerHeight?Math.max(6,r.top-popup.offsetHeight-6):r.bottom+6)+'px'
}
function modal(kind,title,html,cls=''){
  hideMenu()
  cleanup()
  mode=kind
  dialog.className=cls
  dialog.innerHTML=`<div class="spread modalhead"><h2>${esc(title)}</h2>${ib('close','Close','X')}</div>${html}<div id="error" class="error" role="alert"></div>`
  if(!dialog.open) dialog.showModal()
  dialog.scrollTop=0
}
function cleanup(){
  if(crop){crop.destroy();crop=null}
}
function closeModal(returnTo=true){
  const cb=afterClose
  afterClose=null
  mode=''
  cleanup()
  dialog.close()
  dialog.innerHTML=''
  if(returnTo&&cb)cb()
}
function footer(label,action,extra=''){
  return `<div class="modalfoot">${extra}${btn('close','Cancel','','btn plain')}${btn(action,label,'','btn primary')}</div>`
}
