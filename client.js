window.__ModuleLoader__.load({
  id: 'dsh-skydive',
  factory(require) {
    const React = require('react'), h = React.createElement;
    function Launcher({launch}) {
      const [error, setError] = React.useState('');
      const [busy, setBusy] = React.useState(false);
      const [hover, setHover] = React.useState(false);
      return h('span', {style:{position:'relative',display:'inline-flex'}},
        h('button', {
          type:'button', title:'Skydive · 看屏、标注和操作窗口', 'aria-label':'打开 Skydive 桌面助手',
          disabled:busy, onMouseEnter:()=>setHover(true), onMouseLeave:()=>setHover(false),
          onClick:async()=>{
            setBusy(true); setError('');
            try { await launch(); } catch(e) { setError(e.message || '打开失败，请输入 /skydive'); }
            finally { setBusy(false); }
          },
          style:{color:hover?'#3476e5':'inherit',display:'grid',placeItems:'center',width:29,height:29,
            background:hover?'rgba(70,134,246,.12)':'transparent',border:0,borderRadius:9,cursor:busy?'wait':'pointer'}
        },h('svg',{width:19,height:19,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',strokeWidth:1.8,strokeLinecap:'round',strokeLinejoin:'round'},
          h('path',{d:'M8 3H5a2 2 0 0 0-2 2v3m13-5h3a2 2 0 0 1 2 2v3M3 16v3a2 2 0 0 0 2 2h3m2-11 11 4-5 2-2 5z'}),
          h('circle',{cx:9,cy:9,r:1.7,fill:'currentColor',stroke:'none'}))),
        error && h('button',{role:'alert',type:'button',onClick:()=>setError(''),style:{
          position:'absolute',bottom:35,left:0,minWidth:190,maxWidth:280,padding:10,border:0,borderRadius:9,
          color:'#fff',background:'#962c40',fontSize:12,whiteSpace:'normal',zIndex:500}},error+' ×'));
    }
    return {
      inject:['slots','remote','remote.commands'],
      apply(ctx) {
        ctx.slots.inject('conversation.input.left',()=>ctx.slots.register({
          name:'conversation.input.left', id:'skydive-launch', order:25,
          inject: sessionId => ({ launch:async()=>{
            if(!sessionId) throw Error('请先选择会话');
            const r = await ctx.remote.commands.execute(sessionId, '/skydive', []);
            if(!r.ok) throw Error(r.error?.message || '无法连接 DSH');
            if(!r.value) throw Error('未加载 Skydive 命令');
            if(r.value.result.kind==='error') throw Error(r.value.result.text);
          }})
        }, Launcher));
      }
    };
  }
});
