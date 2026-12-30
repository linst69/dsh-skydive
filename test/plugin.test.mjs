import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import vm from 'node:vm';
import {controller} from '../index.js';
import {validate} from '../tools.js';
import {setup} from '../setup.mjs';

const view={width:604,height:375,elements:[{id:12,name:'next'}],frame:1};
function harness(){
  const tools=new Map(),messages=[],sent=[],calls=[];
  let activeGuard,restricted,receive,saved=0,closed=false,complete=false,cancelled=false;
  class Panel {
    constructor(cb){receive=cb;}
    async request(op,args,signal){
      calls.push([op,args]);signal?.throwIfAborted();
      if(op==='look') return {...view,jpeg:'AQID'};
      return {ok:true};
    }
    send(data){sent.push(data);}
    close(){closed=true;}
    complete(){complete=true;}
  }
  const registry={
    register(def){tools.set(def.name,def);return ()=>tools.delete(def.name);},
    restrict(r){restricted=r;return ()=>{restricted=null;};},
    guard(g){activeGuard=g;return ()=>{activeGuard=null;};}
  };
  const agent={session:{},status:'idle',id:'owner',ctx:{get:n=>n==='tools'?registry:undefined},
    followup(m){messages.push(m);this.status='running';},steer(m){messages.push(m);},
    cancel(c,options){assert.deepEqual(options,{keepInbox:true});cancelled=true;this.status='idle';}};
  const host=controller({attachments:{async saveImage(data){
    assert.equal(data.mediaType,'image/jpeg');saved++;return {id:'example'};
  }}},Panel);
  const command=(rawInput='',who=agent)=>host.command({agent:who,rawInput,signal:new AbortController().signal});
  const execute=(name,args={},who=agent,signal=new AbortController().signal)=>tools.get('skydive_'+name).execute(args,{agent:who,signal});
  return {host,agent,tools,messages,sent,calls,command,execute,receive:m=>receive(m),
    start:(control=false,images=false)=>receive({event:'start',text:'指给我看',control,images}),
    state:()=>({activeGuard,restricted,saved,closed,complete,cancelled})};
}
test('no access until user confirms and guide mode has no input tool',async t=>{
  const h=harness();t.after(()=>h.host.close());
  assert.equal((await h.command('  查找  ')).kind,'success');
  assert.equal(h.calls[0][1].text,'查找');
  assert.equal(h.tools.size,0);
  h.start();
  assert.equal(h.messages[0].role,'user');
  assert.deepEqual([...h.tools.keys()],['skydive_look','skydive_mark']);
  assert.deepEqual(h.state().restricted,{allow:[]});
  assert.ok(h.state().activeGuard({name:'pwsh'}));
  const result=await h.execute('look');
  assert.equal(h.state().saved,0);
  assert.ok(!result.attachment&&!result.report.includes('AQID'));
  await h.execute('mark',{frame:1,element:12,label:'点击这里'});
  h.host.event(h.agent.session,{type:'turn/end'});
  assert.ok(h.state().complete);
  assert.equal(h.tools.size,0);assert.equal(h.state().restricted,null);
});
test('optional screenshot goes through attachment API and never into result text',async t=>{
  const h=harness();t.after(()=>h.host.close());await h.command();h.start(false,true);
  const value=await h.execute('look');
  const content=h.tools.get('skydive_look').output.render({},value);
  assert.equal(content[1].type,'image');assert.equal(content[1].attachment.id,'example');
  assert.ok(!content[0].text.includes('jpeg'));assert.equal(h.state().saved,1);
});
test('session isolation, correction, stop and stale tool handle',async t=>{
  const h=harness();t.after(()=>h.host.close());await h.command();h.start(true);
  const other={status:'idle',session:{}};
  assert.equal((await h.command('',other)).kind,'error');
  await assert.rejects(h.execute('look',{},other),/授权/);
  h.host.event(other.session,{type:'turn/end'});
  assert.equal(h.tools.size,3);
  const look=h.tools.get('skydive_look');
  h.receive({event:'steer',text:'先别点'});assert.match(h.messages.at(-1).content[0].text,/先别点/);
  await h.command('stop',other);assert.ok(!h.state().cancelled);
  await h.command('stop');assert.ok(h.state().closed&&h.state().cancelled);
  await assert.rejects(look.execute({},{agent:h.agent,signal:new AbortController().signal}),/授权/);
});
test('each action consumes exactly one observed frame',async t=>{
  const h=harness();t.after(()=>h.host.close());await h.command();h.start(true);
  const args={frame:1,action:'click',element:12};
  await assert.rejects(h.execute('act',args),/look/);
  await h.execute('look');await h.execute('act',args);
  await assert.rejects(h.execute('act',args),/look/);
  await h.execute('look');await assert.rejects(h.execute('act',args),/look/);
  await h.execute('act',{frame:2,action:'type',text:'你好'});
  assert.equal(h.calls.filter(([n])=>n==='act').length,2);
});
test('invalid, ambiguous, unsupported and out-of-window inputs are refused',()=>{
  for(const args of [{action:'key',key:'Win+R'},{action:'type',text:'A\nB'},{action:'click',x:604,y:1},
    {action:'click',x:1,y:-1},{action:'click',x:1,y:1,element:12},{action:'scroll',element:12,steps:9},
    {action:'click',element:99},{action:'drag',element:12,endX:602,endY:375},{action:'run'},
    {action:'type',text:'x'.repeat(501)},{action:'type',text:'abc',x:1}]){
    assert.throws(()=>validate({...args,frame:1},view,false));
  }
  assert.throws(()=>validate({frame:1,element:12,label:''},view,true));
  for(const args of [{action:'key',key:'Ctrl+F'},{action:'click',x:0,y:0},{action:'scroll',element:12,steps:-3},
    {action:'drag',element:12,endX:603,endY:374},{action:'double',element:12},{action:'right',element:12}])
    assert.doesNotThrow(()=>validate({...args,frame:1},view,false));
});
test('agent busy, cancellation and native stop are handled',async t=>{
  const h=harness();t.after(()=>h.host.close());h.agent.status='running';
  assert.equal((await h.command()).kind,'error');h.agent.status='idle';
  await h.command();h.start(true);
  await assert.rejects(h.execute('look',{},h.agent,AbortSignal.abort()),{name:'AbortError'});
  h.receive({event:'stop'});assert.equal(h.tools.size,0);assert.ok(h.state().cancelled);
});
test('toolbar launches slash command in its own session',async()=>{
  let plugin,slot,called;
  const window={__ModuleLoader__:{load:m=>{plugin=m.factory(()=>({createElement(){}}));}}};
  vm.runInNewContext(fs.readFileSync(new URL('../client.js',import.meta.url),'utf8'),{window});
  plugin.apply({slots:{inject:(id,register)=>register(),register:def=>{slot=def;}},
    remote:{commands:{execute:async(...args)=>{called=args;return {ok:true,value:{result:{kind:'success'}}};}}}});
  assert.equal(slot.name,'conversation.input.left');
  await slot.inject('session-2').launch();
  assert.equal(called[0],'session-2');assert.equal(called[1],'/skydive');
});
test('isolated install, upgrade, restore and conflict protection',{skip:process.platform!=='win32'},async t=>{
  const root=fs.mkdtempSync(path.join(os.tmpdir(),'skydive-test-'));
  t.after(()=>fs.rmSync(root,{recursive:true,force:true}));
  const dir=path.join(root,'profiles','desktop');fs.mkdirSync(dir,{recursive:true});
  const config=path.join(dir,'package.json'),link=path.join(dir,'node_modules','dsh-skydive');
  const original={name:'test',dependencies:{other:'1.2.3'},dsh:{profile:{bundles:['other']}}};
  fs.writeFileSync(config,JSON.stringify(original));
  const backup=setup('install',root).backup;
  assert.deepEqual(JSON.parse(fs.readFileSync(path.join(backup,'package.json'))),original);
  setup('install',root);
  assert.ok(fs.statSync(path.join(link,'bin','Skydive.exe')).size>1000);
  assert.deepEqual(JSON.parse(fs.readFileSync(config)).dsh.profile.bundles,['other','dsh-skydive']);
  setup('remove',root);
  assert.deepEqual(JSON.parse(fs.readFileSync(config)),original);
  assert.equal(fs.existsSync(link),false);
  fs.mkdirSync(link);
  assert.throws(()=>setup('install',root),/different package/);
  assert.deepEqual(JSON.parse(fs.readFileSync(config)),original);
});
