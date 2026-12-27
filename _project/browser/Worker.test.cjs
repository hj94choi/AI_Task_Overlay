'use strict';
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const crypto=require('node:crypto');
const browser=path.resolve(__dirname,'../../Browser');
const manifest=JSON.parse(fs.readFileSync(path.join(browser,'manifest.json')));
const worker=fs.readFileSync(path.join(browser,'worker.js'),'utf8');

function event(){
  let listen;
  return {addListener(fn){listen=fn;}, emit(...args){return listen(...args);}};
}
function run(){
  const hosts=[];
  const onMessage=event(),onConnect=event();
  const runtime={id:'test',onConnect,onMessage,getURL:name=>'chrome-extension://test/'+name,
    connectNative(name){
      assert.equal(name,'com.codex_buddy.web');
      const host={onMessage:event(),onDisconnect:event(),sent:[],
        postMessage(msg){host.sent.push(structuredClone(msg));},
        disconnect(){host.closed=true;}};
      hosts.push(host);
      return host;
    }
  };
  vm.runInNewContext(worker,{chrome:{runtime},crypto:crypto.webcrypto});
  function connect(origin,overrides={}){
    const page={name:'buddy-v1',sender:{origin,id:'test',frameId:0,tab:{id:hosts.length+1},...overrides},
      onMessage:event(),onDisconnect:event(),disconnect(){page.closed=true;}};
    onConnect.emit(page);
    return page;
  }
  function start(host){
    const p=connect('https://'+host);
    p.onMessage.emit({kind:'start'});
    return p;
  }
  return {hosts,connect,start,runtime};
}

test('only top-level pages on the three exact HTTPS hosts',()=>{
  assert.deepEqual(manifest.permissions,['nativeMessaging']);
  assert.equal(manifest.host_permissions,undefined);
  assert.equal(manifest.content_scripts.length,1);
  const sites=manifest.content_scripts[0];
  assert.equal(sites.all_frames,false);
  assert.deepEqual(sites.matches,['https://chatgpt.com/*','https://gemini.google.com/*','https://claude.ai/*']);
  const {hosts,connect,runtime}=run();
  for(const page of [connect('https://other.example'),connect('http://claude.ai'),connect('https://claude.ai',{frameId:7}),
     connect('https://gemini.google.com',{id:'foreign'}),connect('https://chatgpt.com',{tab:undefined})])assert.ok(page.closed);
  assert.equal(runtime.onMessage.emit({kind:'ping'},{id:'test',url:'https://claude.ai'},()=>{}),false);
  const invalid=connect('https://chatgpt.com');
  invalid.onMessage.emit({kind:'start',extra:'example'});
  assert.ok(invalid.closed);
  assert.equal(hosts.length,0);
});

test('separate tasks, deduplication, completion, cancel, closed tab, ordered acknowledgements',()=>{
  const {hosts,start}=run();
  const a=start('chatgpt.com'),b=start('gemini.google.com'),c=start('claude.ai');
  a.onMessage.emit({kind:'start'});
  a.onMessage.emit({kind:'done'});
  b.onDisconnect.emit();
  c.onMessage.emit({kind:'stop'});
  a.onDisconnect.emit();
  assert.equal(hosts.length,1);
  const h=hosts[0];
  assert.deepEqual(h.sent.map(x=>x.kind),['start','start','start','done','stop','stop']);
  assert.deepEqual(h.sent.slice(0,3).map(x=>x.provider),['chatgpt-web','gemini-web','claude-web']);
  assert.equal(new Set(h.sent.map(x=>x.id)).size,3);
  for(let i=0;i<6;i++){
    assert.deepEqual(Object.keys(h.sent[i]).sort(),['id','kind','provider']);
    assert.match(h.sent[i].id,/^[0-9a-f]{32}$/);
    assert.equal(h.sent[i].id,h.sent[i%3].id);
    assert.ok(!h.closed);
    h.onMessage.emit({ok:true});
  }
  assert.ok(h.closed);
});

test('offline host, reconnect and connection check leave no spurious task',()=>{
  const {hosts,start,runtime}=run();
  const a=start('claude.ai');
  hosts[0].onDisconnect.emit();
  assert.ok(a.closed);
  let reply;
  const check=()=>runtime.onMessage.emit({kind:'ping'},{id:'test',url:runtime.getURL('status.html')},answer=>{reply=answer;});
  assert.equal(check(),true);
  hosts[1].onMessage.emit({ok:true});
  assert.ok(reply.ok && reply.active===0 && hosts[1].closed);
  const b=start('chatgpt.com');
  hosts[2].onMessage.emit({ok:false});
  assert.ok(b.closed);
  check();
  hosts[3].onDisconnect.emit();
  assert.equal(reply.ok,false);
});
