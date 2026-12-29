const fs=require('node:fs')
const path=require('node:path')
const {execFileSync}=require('node:child_process')
const {NtExecutable,NtExecutableResource,Resource,Data}=require('resedit')

const electron=path.dirname(require('electron'))
const release=require('../package.json').version
const versionNumbers=release.split('.').map(Number)
const out=path.resolve('dist','Audio Deck')
fs.mkdirSync(out,{recursive:true})
fs.cpSync(electron,out,{recursive:true,filter:f=>!['electron.exe','default_app.asar'].includes(path.basename(f))})
const exe=NtExecutable.from(fs.readFileSync(path.join(electron,'electron.exe')),{ignoreCert:true})
const resources=NtExecutableResource.from(exe)
const group=Resource.IconGroupEntry.fromEntries(resources.entries)[0]
const icons=Data.IconFile.from(fs.readFileSync('Source/AudioDeck.ico')).icons.map(i=>i.data)
Resource.IconGroupEntry.replaceIconsForResource(resources.entries,group.id,group.lang,icons)
const version=Resource.VersionInfo.fromEntries(resources.entries)[0]
for(const lang of version.getAllLanguagesForStringValues()){
  version.setStringValues(lang,{FileDescription:'Audio Deck',ProductName:'Audio Deck',InternalName:'Audio Deck.exe',OriginalFilename:'Audio Deck.exe',CompanyName:'Horus',ProductVersion:release,FileVersion:release})
}
version.setFileVersion(...versionNumbers,0)
version.setProductVersion(...versionNumbers,0)
version.outputToResourceEntries(resources.entries)
resources.outputResource(exe)
fs.writeFileSync(path.join(out,'Audio Deck.exe'),Buffer.from(exe.generate()))
const app=path.join(out,'resources','app')
fs.mkdirSync(app,{recursive:true})
for(const file of ['main.cjs','preload.cjs','package.json','ui','assets']){
  fs.cpSync(file,path.join(app,file),{recursive:true})
}
fs.copyFileSync('Engine.exe',path.join(out,'Engine.exe'))
for(const file of ['ffmpeg.exe','README.txt','LICENSE']){
  const src=path.join('Tools',file)
  if(fs.existsSync(src))fs.cpSync(src,path.join(out,src))
}
console.log(path.join(out,'Audio Deck.exe'))
