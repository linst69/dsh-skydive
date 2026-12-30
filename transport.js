import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import { fileURLToPath } from 'node:url';

export class NativePanel {
  constructor(onEvent, onExit) {
    this.next = 0;
    this.pending = new Map();
    this.child = spawn(fileURLToPath(new URL('./bin/Skydive.exe',import.meta.url)), [], {
      windowsHide: true, stdio:['pipe','pipe','ignore'], shell:false
    });
    const fail = err => {
      if(this.exited) return;
      this.exited = true;
      for(const entry of this.pending.values()) entry.reject(err);
      this.pending.clear();
      onExit(err);
    };
    this.child.on('error', fail);
    this.child.once('exit', () => fail(Error('Skydive 浮窗已退出')));
    this.child.stdin.on('error', () => this.kill());
    const input = createInterface({input:this.child.stdout,crlfDelay:Infinity});
    input.on('line', line=>{
      try {
        const packet = JSON.parse(line);
        if(packet.event) return onEvent(packet);
        const item = this.pending.get(packet.id);
        if(!item) return;
        this.pending.delete(packet.id);
        if(packet.error) item.reject(Error(packet.error));
        else item.resolve(packet.result);
      } catch { this.kill(); }
    });
  }
  send(data) {
    if(!this.exited && this.child.stdin.writable) this.child.stdin.write(JSON.stringify(data)+'\n');
  }
  async request(op, args={}, signal, timeout=12000) {
    signal?.throwIfAborted();
    if(this.exited) throw Error('Skydive 已停止');
    const id = ++this.next;
    const cancel = ()=>this.kill();
    const timer = setTimeout(cancel, timeout);
    signal?.addEventListener('abort',cancel,{once:true});
    try {
      return await new Promise((resolve,reject)=>{
        this.pending.set(id,{resolve,reject});
        this.send({op,id,args});
      });
    } finally {
      clearTimeout(timer);
      signal?.removeEventListener('abort',cancel);
    }
  }
  complete() {
    this.send({op:'done'});
    setTimeout(()=>this.kill(),10500).unref();
  }
  close() {
    this.send({op:'close'});
    setTimeout(()=>this.kill(),800).unref();
  }
  kill() { if(!this.exited) this.child.kill(); }
}
