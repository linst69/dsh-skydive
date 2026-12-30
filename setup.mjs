import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import {fileURLToPath} from 'node:url';
import {randomUUID} from 'node:crypto';

const source=path.dirname(fileURLToPath(import.meta.url));
const name='dsh-skydive';
const stamp='.dsh-skydive-install.json';
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''));
const stat=p=>fs.lstatSync(p,{throwIfNoEntry:false});
const same=(a,b)=>path.resolve(a).toLowerCase()===path.resolve(b).toLowerCase();
const requireOk=(condition,msg)=>{if(!condition) throw Error(msg);};
function checkOwnedLink(link,target){
  const info=stat(link);
  if(!info) return false;
  requireOk(info.isSymbolicLink() && same(path.resolve(path.dirname(link),fs.readlinkSync(link)),target),
    'A different package owns '+link+'. No changes made.');
  return true;
}

export function setup(mode,home,profile='desktop'){
  requireOk(process.platform==='win32','Skydive requires Windows.');
  requireOk(mode==='install'||mode==='remove','Usage: node setup.mjs install|remove [desktop|web]');
  requireOk(['desktop','web'].includes(profile),'Invalid profile');
  const dir=path.resolve(home,'profiles',profile);
  const cfg=path.join(dir,'package.json');
  requireOk(stat(cfg),'Open DeepSeek Harness once to initialize the '+profile+' profile, then close it and retry.');
  const config=read(cfg);
  const bundles=config.dsh?.profile?.bundles;
  requireOk(Array.isArray(bundles) && (!config.dependencies || typeof config.dependencies==='object'&&!Array.isArray(config.dependencies)),
    'Unrecognized profile structure. No changes made.');
  const target=path.resolve(home,'plugins',name+'-'+profile);
  const link=path.join(dir,'node_modules',name);
  const ref='link:../../plugins/'+name+'-'+profile;
  const installed=stat(target);
  if(installed) requireOk(installed.isDirectory()&&!installed.isSymbolicLink()&&
    stat(path.join(target,stamp)) && read(path.join(target,stamp)).profile===profile && read(path.join(target,'package.json')).name===name,
    'Found an unmanaged installation at '+target+'. No changes made.');
  const linked=checkOwnedLink(link,target);
  const previous=config.dependencies?.[name];
  requireOk(previous===undefined||previous===ref,'Existing dependency points to another copy. No changes made.');
  if(mode==='remove'&&!installed&&!linked&&!previous&&!bundles.includes(name)){
    return {result:'Already removed.'};
  }
  requireOk(installed || (!previous && !bundles.includes(name) && !linked) || previous===ref,'This bundle is not managed by this installer.');
  const manifest=read(path.join(source,'package.json'));
  requireOk(manifest.name===name,'Unexpected package.');
  const files=['package.json','index.js','tools.js','transport.js','client.js','cordis.patch.yml','README.md','LICENSE','bin/Skydive.exe'];
  if(mode==='install'){
    for(const f of files) requireOk(stat(path.join(source,f))?.isFile(),'Missing '+f+'. Extract the complete ZIP first.');
    config.dependencies ??= {};
    config.dependencies[name]=ref;
    if(!bundles.includes(name)) bundles.push(name);
  }else{
    if(config.dependencies) delete config.dependencies[name];
    config.dsh.profile.bundles=bundles.filter(n=>n!==name);
  }
  const suffix=new Date().toISOString().replace(/[^0-9]/g,'')+'-'+randomUUID().slice(0,6);
  const backup=path.resolve(home,'backups',name,profile,suffix);
  const stage=target+'.stage-'+suffix;
  const temp=cfg+'.'+suffix+'.tmp';
  const saved=path.join(backup,'plugin');
  fs.mkdirSync(backup,{recursive:true});
  fs.copyFileSync(cfg,path.join(backup,'package.json'),fs.constants.COPYFILE_EXCL);
  let archived=false,added=false,createdLink=false,removedLink=false;
  try {
    fs.writeFileSync(temp,JSON.stringify(config,null,2)+'\n',{flag:'wx'});
    if(mode==='install'){
      fs.mkdirSync(path.join(stage,'bin'),{recursive:true});
      for(const f of files) fs.copyFileSync(path.join(source,f),path.join(stage,f));
      fs.writeFileSync(path.join(stage,stamp),JSON.stringify({profile,version:manifest.version}));
      fs.mkdirSync(path.dirname(link),{recursive:true});
    }
    if(installed){fs.renameSync(target,saved);archived=true;}
    if(mode==='install'){
      fs.renameSync(stage,target);added=true;
      if(!linked){fs.symlinkSync(target,link,'junction');createdLink=true;}
    }else if(linked){fs.unlinkSync(link);removedLink=true;}
    fs.renameSync(temp,cfg);
  } catch(e) {
    if(createdLink && checkOwnedLink(link,target)) fs.unlinkSync(link);
    if(added) fs.renameSync(target,path.join(backup,'failed-update'));
    if(archived) fs.renameSync(saved,target);
    if(removedLink) fs.symlinkSync(target,link,'junction');
    if(stat(temp)) fs.unlinkSync(temp);
    if(stat(stage)) fs.renameSync(stage,path.join(backup,'incomplete'));
    throw Error(e.message+' | Close DSH and retry. Backup: '+backup);
  }
  return {result:mode==='install'?'Installed. Restart DeepSeek Harness and enter /skydive in an idle chat.':'Uninstalled. Restart DeepSeek Harness.',profile,backup};
}
if(process.argv[1] && same(process.argv[1],fileURLToPath(import.meta.url))){
  try {
    const root=process.env.DSH_HOME?.trim() || path.join(os.homedir(),'.dsh');
    const result=setup(process.argv[2],root,process.argv[3]||'desktop');
    console.log(result.result);
    if(result.backup) console.log('Backup:',result.backup);
  } catch(error) {console.error('Skydive setup failed:',error.message);process.exitCode=1;}
}
