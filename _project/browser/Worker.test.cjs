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
const popup=fs.readFileSync(path.join(browser,'status.js'),'utf8');
const html=fs.readFileSync(path.join(browser,'status.html'),'utf8');

function event(){
  let listen;
  return {addListener(fn){listen=fn;}, emit(...args){return listen(...args);}};
}
function run(){
  const hosts=[];
  const onMessage=event(),onConnect=event();
  const runtime={id:'test',onConnect,onMessage,onInstalled:event(),getURL:name=>'chrome-extension://test/'+name,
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
  assert.equal(manifest.version,'0.10.0');
  const id=crypto.createHash('sha256').update(Buffer.from(manifest.key,'base64')).digest('hex')
    .slice(0,32).replace(/./g,c=>String.fromCharCode(97+parseInt(c,16)));
  assert.equal(id,'gdgbjnlanjoaakemigmlkjdilcmnepjj');
  assert.deepEqual(manifest.permissions,['nativeMessaging']);
  assert.equal(manifest.host_permissions,undefined);
  assert.equal(manifest.optional_permissions,undefined);
  assert.equal(manifest.optional_host_permissions,undefined);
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

test('only extension install and update send one automatic ping with no tab metadata',()=>{
  const {hosts,runtime}=run();
  for (const reason of ['chrome_update','shared_module_update','other',undefined]) {
    runtime.onInstalled.emit({reason});
  }
  assert.equal(hosts.length,0);
  for (const reason of ['install','update']) {
    const count=hosts.length;
    runtime.onInstalled.emit({reason,previousVersion:'0.6.0'});
    assert.equal(hosts.length,count+1);
    const h=hosts[count];
    assert.deepEqual(h.sent,[{kind:'ping'}]);
    h.onMessage.emit({ok:true});
    assert.ok(h.closed);
  }
});

test('a failed setup ping does not retry or interfere with the next task',()=>{
  const {hosts,start,runtime}=run();
  runtime.onInstalled.emit({reason:'install'});
  hosts[0].onDisconnect.emit();
  assert.equal(hosts.length,1);
  const page=start('claude.ai');
  assert.equal(hosts.length,2);
  const h=hosts[1];
  h.onMessage.emit({ok:true});
  page.onMessage.emit({kind:'done'});
  h.onMessage.emit({ok:true});
  assert.deepEqual(h.sent.map(m=>m.kind),['start','done']);
  assert.ok(h.closed);
});

async function openPopup(language,storage=new Map()){
  const fields={};
  const document={documentElement:{},body:{dataset:{}},getElementById:id=>fields[id]};
  for (const [,id] of html.matchAll(/\bid="([^"]+)"/g)) {
    fields[id]={id,dataset:{},small:{},addEventListener(name,fn){this[name]=fn;},
      focus(){document.activeElement=this;},
      querySelector(tag){assert.equal(tag,'small');return this.small;}};
  }
  const localStorage={getItem:key=>storage.get(key),setItem:(key,value)=>storage.set(key,value)};
  const messages=[];
  const chrome={runtime:{sendMessage(msg){
    messages.push(structuredClone(msg));
    return {ok:messages.length>1,active:12};
  }}};
  vm.runInNewContext(popup,{document,chrome,navigator:{language},localStorage,setTimeout(){}});
  await new Promise(resolve=>setImmediate(resolve));
  return {fields,document,messages};
}

test('popup shows setup path or unitless count and manual refresh advice in each language',async()=>{
  for (const [language,menu,refresh,title,recent] of [
    ['ko','AI 연결 → 웹 브라우저 → 확장 프로그램 설치…','새로고침','AI 컨트롤러','최근 선택'],
    ['en','AI connections → Web browser → Set up extension…','refresh','AI controller','Last selected'],
    ['ja','AI 連携 → ウェブブラウザー → 拡張機能を設定…','再読み込み','AI コントローラー','前回の選択']
  ]) {
    const {fields,messages}=await openPopup(language);
    assert.equal(fields.title.textContent,title);
    assert.ok(fields.intro.textContent);
    fields.gemini.click();
    assert.equal(fields.gemini.small.textContent,recent);
    assert.ok(fields.hint.textContent.includes(menu));
    await fields.check.click();
    assert.deepEqual(messages,[{kind:'ping'},{kind:'ping'}]);
    assert.match(fields.hint.textContent,/12\n/);
    assert.ok(fields.hint.textContent.includes(refresh));
  }
});

test('controller has three fixed new-tab links, no forms or credential fields',()=>{
  assert.equal(manifest.action.default_popup,'status.html');
  const links=Array.from(html.matchAll(/<a\s+([^>]+)>/g),([,attrs])=>
    Object.fromEntries(Array.from(attrs.matchAll(/(\w+)="([^"]+)"/g),([,name,value])=>[name,value])));
  assert.deepEqual(links,[
    ['chatgpt','https://chatgpt.com/'],['gemini','https://gemini.google.com/app'],['claude','https://claude.ai/new']
  ].map(([id,href])=>({id,href,target:'_blank',rel:'noopener noreferrer'})));
  assert.doesNotMatch(html,/<(?:form|input|iframe|textarea|base)\b/i);
});

test('last service and language stay local, focus only the selected link even if the host is offline',async()=>{
  const storage=new Map([['service','https://other.example/']]);
  let view=await openPopup('en',storage);
  assert.equal(view.document.activeElement,undefined);
  view.fields.language.value='ja';
  view.fields.language.change();
  for (const id of ['chatgpt','gemini','claude']) {
    view.fields[id].click();
    assert.deepEqual(view.messages,[{kind:'ping'}]);
    assert.deepEqual(Object.fromEntries(storage),{service:id,language:'ja'});
    view=await openPopup('en',storage);
    assert.equal(view.document.activeElement,view.fields[id]);
    assert.equal(view.document.documentElement.lang,'ja');
    for (const name of ['chatgpt','gemini','claude']) {
      assert.equal(view.fields[name].dataset.recent,String(id===name));
      assert.equal(view.fields[name].small.textContent,id===name?'前回の選択':'');
      assert.equal(view.fields[name].href,undefined); // JS must not rewrite the static destinations.
    }
  }
  assert.equal((await openPopup('ko')).document.activeElement,undefined);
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
