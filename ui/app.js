'use strict'
const guide=[
  [
    "Add your music",
    "Choose <b>New folder</b> on the Folders page, or open a folder and drop audio files or directories into it. Open <b>Mix settings</b> to choose your source and length."
  ],
  [
    "Set the length",
    "Enter your video length on the right. For a 15-minute video, <b>60 seconds</b> of extra time gives you <b>16:00</b> to edit. Set Extra time to 0 for an exact fit."
  ],
  [
    "Shuffle the folder",
    "Leave <b>Track count</b> blank to use full songs and trim the last one. Click <b>Shuffle mix</b> to see the queue. Use <b>Reshuffle mix</b> for another selection."
  ],
  [
    "Listen to the transitions",
    "Press <b>Play</b> to prepare the preview. Click the waveform to seek, or double-click a track in the queue to hear where it starts."
  ],
  [
    "Save your mix",
    "Click <b>Export WAV</b> to save the mix. The three dots beside Export WAV let you include a timestamped tracklist or open your last export folder."
  ],
  [
    "Which songs are eligible?",
    "Shuffle uses the entire selected folder. Search only filters the list you see. Files with different names count as separate tracks even if the audio is identical."
  ],
  [
    "Auto or a fixed count",
    "Leave <b>Track count</b> blank to play full songs until the last one. Enter a number to divide the mix across that many songs. Short songs play in full, and Audio Deck trims longer songs from the end."
  ],
  [
    "Avoid repeats",
    "With <b>Repeat if needed</b> off, each track plays at most once. Turn it on for a longer mix. Audio Deck uses every track before shuffling the folder again."
  ],
  [
    "Smooth the transitions",
    "<b>Crossfade</b> overlaps the end of one song with the start of the next. Set it to 0 for a straight cut. Short tracks may need a shorter overlap. The total duration stays the same."
  ],
  [
    "Keep a shuffle you like",
    "Changing folders or adjusting settings keeps the current mix. Shuffle again to apply changes. Export before you close Audio Deck."
  ],
  [
    "Even out track levels",
    "Enable <b>Match loudness</b> to bring quiet and loud tracks closer together. Audio Deck measures each whole song and applies a single gain adjustment. A peak limiter protects the final mix."
  ],
  [
    "Choose a target",
    "<b>−20 LUFS</b> is the default. For quieter music under speech, try <b>−25</b> or <b>−28 LUFS</b>. The more negative the number, the quieter the target. The available range is −40 to −12 LUFS."
  ],
  [
    "Read the columns",
    "The <b>LUFS</b> column in Library shows each original track’s average perceived loudness. The <b>dB GAIN</b> column in Mix queue shows how much Audio Deck raises or lowers it."
  ],
  [
    "Check against your voiceover",
    "Quiet intros and big choruses keep their natural dynamics. Listen to the exported mix alongside your narration in the editor. Audio Deck leaves your editor and system volume settings alone."
  ],
  [
    "Manage folders",
    "Each folder remembers its tracks and settings. Right-click a folder or use its three dots to rename or delete it. Removing entries leaves the original files on disk."
  ],
  [
    "Import and organize",
    "<b>Add files</b> lets you select individual tracks. The folder button beside it includes subfolders. Double-click a track to play it in Audio Deck. Click the waveform to seek. Open Mix queue to return to your mix. Select several with Ctrl or Shift, then use <b>Remove</b> or Delete."
  ],
  [
    "Moved or replaced a song?",
    "Audio Deck keeps links to the originals. If you move a file, remove its old entry and drop it in again. After replacing a file at the same path, choose Refresh tracks in the folder menu."
  ],
  [
    "Plan for storage",
    "Exports are <b>48 kHz, 24-bit stereo WAV</b> files, up to four hours long. Allow about 17 MB per minute each for the temporary preview and the exported file."
  ],
  [
    "Back up your library",
    "Close Audio Deck and back up your music and the entire <b>%LOCALAPPDATA%\\Mixdeck</b> folder. Keep the application folder together, including Tools and resources."
  ]
]

const main=$('main'), body=$('#body')
let rows=[],all=[],selected=new Set(),anchor=0,first=-1,confirmCallback,editing,tint
const collator=new Intl.Collator(undefined,{numeric:true,sensitivity:'base'})
const orders={name:'Name A–Z',reverse:'Name Z–A',added:'Newest first',length:'Longest first',volume:'Loudest first',tracks:'Most tracks'}
const sortKey=()=>view==='folders'?'sortFolders':'sortTracks'
function loadState(state){
  db=state
  const unique=new Map()
  for(const f of db.folders){
    f.name=f.Name;f.cover=f.Cover;f.tint=f.Tint>=0?f.Tint:f.id%palette.length
    for(const s of f.songs){
      s.folder=f.id
      const key=s.path.toLowerCase()
      if(!unique.has(key)||unique.get(key).added<s.added)unique.set(key,s)
    }
  }
  all=Array.from(unique.values())
}
function chooseFolder(id,open=false){
  db.Selected=id
  call('select',{folder:id}).catch(handle)
  if(open||view==='folder')go('folder')
  else render()
}
function go(page){
  hideMenu()
  if(page==='queue')returnToMix()
  view=page;query='';main.scrollTop=0
  render()
}
function render(){
  const home=view==='folders',folder=view==='folder'?current():null,queue=view==='queue'
  $('#nav').innerHTML=[['folders','Folders','Folder'],['all','All tracks','Music2'],['queue','Mix queue','ListMusic']].map(([id,label,sym])=>btn('go',label,sym,(folder?'folders':view)===id?'active':'',id)).join('')
  $('#tools').innerHTML=ib('help','Quick guide','CircleHelp')+'<nav>'+btn('go','Settings','Settings',view==='settings'?'active':'','settings')+'</nav>'
  mixer();transport()
  rows=[];selected.clear()
  if(view==='settings')return settingsPage()
  $('#head').innerHTML=`${folder?'<div class="subnav">'+btn('go','Folders','ArrowLeft','text','folders')+'</div>':''}
    <div class="hero"><div class="title">
    ${folder?`<button class="mini" data-act="cover" title="Change cover" data-id="${folder.id}">${art(folder,true)}</button>`:''}
    <h1>${folder?esc(folder.name):home?'Folders':queue?'Mix queue':'All tracks'}</h1>
    <span id="count" class="count"></span>${folder?ib('foldermenu','Folder options','Ellipsis',folder.id):''}</div>
    <div class="actions">${queue?mix?btn('shuffle','Reshuffle mix','Shuffle'):'':
    `<label class="search">${icon('Search',17)}<input id="search" type="search" aria-label="Search" placeholder="Search ${home?'folders':'tracks'}" value="${esc(query)}"><kbd>/</kbd></label>
    ${home?ib('size','Folder size','Grid2X2','','square',17):''}
    ${ib('sort','Sort '+(home?'folders':'tracks'),'ArrowDownWideNarrow','','square',19)}
    ${home?btn('new','New folder','Plus','btn primary'):ib('directory','Add directory','FolderPlus','','square')+btn('import','Add files','Plus','btn primary')}`}</div></div>`
  if($('#search'))$('#search').oninput=e=>{query=e.target.value;contents()}
  contents()
}
function contents(){
  selected.clear();anchor=0;first=-1
  const q=query.trim().toLowerCase(),home=view==='folders',queue=view==='queue'
  const order=prefs[sortKey()]
  const compare=(a,b)=>({length:b.seconds-a.seconds,added:b.added-a.added,volume:b.lu-a.lu,tracks:b.songs?.length-a.songs?.length}[order]||
    collator.compare(a.title||a.name,b.title||b.name)*(order==='reverse'?-1:1))
  let above='',hint=''
  if(home){
    const folders=db.folders.filter(f=>f.name.toLowerCase().includes(q)).sort(compare)
    $('#count').textContent=folders.length
    above='<div class="grid folders">'+folders.map(f=>folderCard(f)).join('')+'<button class="addfolder" data-act="new">'+icon('FolderPlus',28)+'New folder</button></div>'
    if(!folders.length)above='<p>No matching folders</p>'
    rows=prefs.recent&&!q?all.slice().sort((a,b)=>b.added-a.added).slice(0,prefs.recentLimit||undefined):[]
    if(!rows.length){body.innerHTML=above+(!q&&!all.length?'<section class="recent"><h2>Recent tracks</h2><div class="blank">'+icon('Music2',30)+'<p>Drop audio files on a folder to get started.</p>'+btn('import','Add files','Plus')+'</div></section>':'');return}
    above+='<div class="recent"><div class="sectionhead"><h2>Recent tracks</h2>'+btn('go','All tracks','ArrowUpRight','text','all')+'</div></div>'
  }else{
    rows=queue?mix?.parts||[]:(view==='all'?all:current().songs).filter(s=>s.title.toLowerCase().includes(q)).sort(compare)
    $('#count').textContent=rows.length
    if(view==='folder')$('#count').textContent=''
    if(view==='folder')hint='<div class="origin">'+count(rows.length)+' · '+clock(rows.reduce((sum,s)=>sum+s.seconds,0))+' total</div>'
    if(queue||view==='all')hint=`<div class="origin ell">${queue?(mix?esc(mix.name)+' · '+clock(mix.seconds):''):'Adding files to '+esc(current().name)}</div>`
  }
  body.innerHTML=above+hint+(rows.length?
    `<div class="track headings"><span>#</span><span>Track</span><span>${queue?'Start':view==='folder'?'Format':'Folder'}</span><span>Length</span><span>${queue?'Gain (dB)':'LUFS'}</span><span></span></div><div id="rows" style="height:${rows.length*50}px"></div>`:
    `<div class="blank">${icon(queue?'ListMusic':'Music2',32)}<h2>${q?'No matching tracks':queue?'Your mix queue is empty':'Add your music'}</h2><p>${q?'Try another search.':queue?'Choose a folder in Mix settings, then shuffle to build your mix.':'Drop audio files or directories here.'}</p>${queue&&!prefs.panel?btn('panel','Mix settings','SlidersHorizontal'):''}</div>`)
  paint()
}
function paint(force=false){
  const list=$('#rows')
  if(!list)return
  const from=Math.max(0,Math.floor((main.getBoundingClientRect().top-list.getBoundingClientRect().top)/50)-6)
  if(!force&&first>=0&&Math.abs(first-from)<5)return
  first=from
  const queue=view==='queue'
  list.innerHTML=rows.slice(from,from+Math.ceil(main.clientHeight/50)+14).map((s,k)=>{
    const i=from+k,level=queue?s.gain:s.lu
    return `<div class="track song ${selected.has(i)?'chosen':''}" data-index="${i}" style="top:${i*50}px">
      <button class="num" aria-label="Play ${esc(s.title)}" data-act="listen" data-id="${i}"><span>${i+1}</span>${icon('Play',15)}</button>
      <b class="ell" title="${esc(s.path)}">${esc(s.title)}</b><span class="ell">${queue?clock(s.start):esc(view==='folder'?s.format:db.folders[s.folder].name)}</span>
      <span>${clock(s.seconds)}</span><span>${Number.isFinite(level)?level.toFixed(1):'—'}</span>${ib('songmenu','Track options','Ellipsis',i)}</div>`
  }).join('')
}
main.onscroll=()=>{hideMenu();paint()}
new ResizeObserver(()=>paint(true)).observe(main)
function selectRow(i,e={}){
  if(!e.ctrlKey)selected.clear()
  if(e.shiftKey){
    for(let n=Math.min(anchor,i);n<=Math.max(anchor,i);n++)selected.add(n)
  }else{
    if(selected.has(i))selected.delete(i)
    else selected.add(i)
    anchor=i
  }
  document.querySelectorAll('.song').forEach(r=>r.classList.toggle('chosen',selected.has(+r.dataset.index)))
}
function confirmAction(title,body,label,cb){
  confirmCallback=cb
  modal('confirm',title,'<p>'+esc(body)+'</p>'+footer(label,'confirm'))
}
function editFolder(id){
  editing=id
  const f=db.folders[id]
  tint=f?.tint??db.folders.length%palette.length
  modal('edit',f?'Edit folder':'New folder',`<label class="field" for="name">Folder name</label>
    <input id="name" maxlength="60" value="${esc(f?.name)}" placeholder="Folder name">
    <div class="field">Cover</div><div id="crop"></div>
    <div class="swatches">${palette.map((c,i)=>`<button class="swatch ${i===tint?'selected':''}" aria-label="${c}" style="--tint:${c}" data-act="tint" data-id="${i}"></button>`).join('')}</div>`+footer(f?'Save':'Create folder','savefolder'))
  crop=window.makeCrop($('#crop'),f?.cover?imageURL(f.cover):null)
  $('#name').select()
}
async function addMusic(paths,folder=db.Selected,refresh=false){
  if(!refresh&&!paths.length)return
  const result=await job(refresh?'Refreshing tracks':'Adding music',refresh?'refresh':'import',{paths,folder})
  loadState(result.state)
  if(!refresh){chooseFolder(folder,true)}else render()
  toast(count(result.count)+(refresh?' refreshed':' added')+(result.errors?' · '+result.errors+' skipped · '+result.first:''))
}
function removeSongs(){
  if(!selected.size||view==='queue')return
  const groups=Map.groupBy([...selected].map(i=>rows[i]),s=>s.folder)
  confirmAction('Remove '+count(selected.size)+'?', 'Remove these entries from the displayed folders? Music files stay on disk.','Remove',async()=>{
    for(const [folder,songs] of groups)loadState(await call('remove',{folder,paths:songs.map(s=>s.path)}))
    render()
  })
}
function folderMenu(el,id){
  menu(el,btn('cover','Edit folder','Pencil','',id)+btn('refresh','Refresh tracks','RefreshCw','',id)+'<hr>'+btn('delete','Delete folder','Trash2','danger',id))
}
function songMenu(el,i){
  if(!selected.has(i))selectRow(i)
  menu(el,btn('listen','Play','Play','',i)+(view==='queue'?'':(view==='folder'?'':btn('folder','Open folder','FolderOpen','',rows[i].folder))+'<hr>'+btn('remove','Remove '+count(selected.size),'Trash2','danger')))
}
const listen=i=>view==='queue'?jump(rows[i].start):playTrack(rows[i])

async function action(el){
  const {act,id}=el.dataset,n=Number(id)
  if(popup.contains(el)&&!['smaller','larger'].includes(act))hideMenu()
  switch(act){
    case 'go':return go(id)
    case 'folder':return chooseFolder(n,true)
    case 'foldermenu':return folderMenu(el,n)
    case 'new':return editFolder(-1)
    case 'cover':return editFolder(n)
    case 'tint':
      tint=n;$('.swatches .selected').classList.remove('selected');el.classList.add('selected');return
    case 'savefolder':{
      const image=crop.value(),name=$('#name').value.trim()
      const before=db.folders[editing]?.name
      loadState(await call('folder',{folder:editing,name,tint,cover:image===null?'':image}))
      if(mix&&mix.name===before)mix.name=name
      closeModal()
      return editing===-1?go('folder'):render()
    }
    case 'delete':return confirmAction('Delete folder?','Remove “'+db.folders[n].name+'” and its track list? Original files stay on disk.','Delete',async()=>{
      loadState(await call('delete',{folder:n}));go('folders')
    })
    case 'refresh':return addMusic([],n,true)
    case 'import':case 'directory':return addMusic(await call('pick',{directory:act==='directory'}))
    case 'songmenu':return songMenu(el,n)
    case 'listen':return listen(n)
    case 'remove':return removeSongs()
    case 'size':return menu(el,'<small>Folder size</small>'+sizing('folders'))
    case 'smaller':case 'larger':return adjust(id,prefs[id]+(act==='larger'?1:-1))
    case 'sort':return menu(el,(view==='folders'?['name','reverse','tracks']:['name','reverse','added','length','volume']).map(k=>btn('order',orders[k],prefs[sortKey()]===k?'Check':'','',k)).join(''))
    case 'order':remember({[sortKey()]:id});main.scrollTop=0;return contents()
    case 'panel':
      remember({panel:view==='settings'||!prefs.panel})
      return view==='settings'?go('folders'):render()
    case 'mixswitch':current().settings[id]=!current().settings[id];saveMix();return mixer()
    case 'shuffle':return shuffle()
    case 'play':return playPause()
    case 'return':return go('queue')
    case 'export':return exportMix()
    case 'exportmenu':return menu(el,btn('cue','Include a tracklist',db.Cue?'Check':'ListOrdered','')+(db.Output?btn('output','Last export folder','FolderOpen',''):''))
    case 'cue':await call('cue',{cue:!db.Cue});db.Cue=!db.Cue;if(view==='settings')settingsPage();else toast(db.Cue?'Tracklist enabled':'Tracklist disabled');return
    case 'output':return call('openOutput')
    case 'theme':remember({theme:id});return settingsPage()
    case 'toggle':remember({[id]:!prefs[id]});return settingsPage()
    case 'resetaccent':remember({accent:null});return settingsPage()
    case 'newtheme':return themeName()
    case 'usetheme':return applyTheme(id)
    case 'thememenu':return menu(el,btn('updatetheme','Update from current','RefreshCw','',id)+btn('renametheme','Rename','Pencil','',id)+btn('deletetheme','Delete','Trash2','danger',id))
    case 'renametheme':return themeName(id)
    case 'deletetheme':case 'updatetheme':return confirmTheme(id,act)
    case 'committheme':return commitTheme()
    case 'resetprefs':return confirmAction('Reset preferences?','Restore display and navigation defaults. Saved themes, libraries and mix settings stay intact.','Reset',()=>{remember({...defaults});render()})
    case 'close':return closeModal()
    case 'confirm':closeModal();return confirmCallback()
    case 'cancel':return call('cancel')
    case 'help':return modal('guide','Quick guide',guide.map(([h,p],i)=>`<details ${i===0?'open':''}><summary>${h}</summary><p>${p}</p></details>`).join(''))
  }
}
document.addEventListener('pointerdown',e=>{
  if(!popup.contains(e.target)&&!menuOwner?.contains(e.target))hideMenu()
})
document.addEventListener('click',e=>{
  const el=e.target.closest('[data-act]'),row=e.target.closest('.song')
  if(el)action(el).catch(handle)
  else if(row)selectRow(+row.dataset.index,e)
})
document.addEventListener('dblclick',e=>{
  const row=e.target.closest('.song')
  if(row&&!e.target.closest('button'))listen(+row.dataset.index).catch(handle)
})
document.addEventListener('contextmenu',e=>{
  const row=e.target.closest('.song'),f=e.target.closest('.folder,.title:has(.mini)')
  if(!row&&!f)return
  e.preventDefault()
  hideMenu()
  const target={getBoundingClientRect:()=>({right:e.clientX+180,top:e.clientY,bottom:e.clientY}),contains:()=>false}
  if(f)folderMenu(target,Number(f.dataset.folder??db.Selected))
  else songMenu(target,+row.dataset.index)
})
dialog.oncancel=e=>{e.preventDefault();if(working)call('cancel');else closeModal()}
document.addEventListener('keydown',e=>{
  if(!db||working)return
  if(dialog.open){
    if(e.key==='F1'&&mode==='guide'){e.preventDefault();closeModal();return}
    if(e.key==='Enter'&&e.target.matches('#name,#theme-name'))dialog.querySelector('.primary').click()
    return
  }
  if(e.key==='F1'){e.preventDefault();$('[data-act=help]').click();return}
  const focused=e.target.closest('.folder')
  if(focused&&['F2','Delete'].includes(e.key)){
    e.preventDefault()
    const id=focused.dataset.folder
    if(e.key==='F2')editFolder(+id)
    else {folderMenu(focused,id);$('#float [data-act=delete]')?.click()}
    return
  }
  if(e.key==='Escape'){hideMenu();if(query){query='';$('#search').value='';contents()}return}
  if(e.target.matches('input,select'))return
  if(e.key==='/'&&$('#search')){e.preventDefault();$('#search').focus()}
  if(e.code==='Space'){e.preventDefault();if(!e.repeat)playPause().catch(handle)}
  if(e.key==='Delete')removeSongs()
  if(e.key==='Enter'&&selected.size&&!e.target.closest('button'))listen([...selected][0]).catch(handle)
  if(e.ctrlKey&&e.key==='a'){e.preventDefault();selected=new Set(rows.keys());paint(true)}
})
const destination=e=>Number(e.target.closest('[data-folder]')?.dataset.folder??db.Selected)
document.addEventListener('dragover',e=>{
  e.preventDefault()
  if(dialog.open||!db)return
  $('#drop').textContent='Add music to '+db.folders[destination(e)].name
  $('#drop').classList.add('show')
})
document.addEventListener('dragleave',e=>{if(!e.relatedTarget)$('#drop').classList.remove('show')})
document.addEventListener('drop',e=>{
  e.preventDefault()
  $('#drop').classList.remove('show')
  if(dialog.open||!db)return
  addMusic(Array.from(e.dataTransfer.files,f=>bridge.pathFor(f)),destination(e)).catch(handle)
})
call('info').then(state=>{loadState(state);go(view)}).catch(handle)


