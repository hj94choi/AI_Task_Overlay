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

test('extension and popup use the independent product name',()=>{
  assert.equal(manifest.version,'0.13.2');
  assert.equal(manifest.name,'AI Task Overlay');
  assert.equal(manifest.action.default_title,manifest.name);
  assert.match(html,/<title>AI Task Overlay<\/title>/);
  assert.match(html,/<header><strong>AI Task Overlay<\/strong>/);
});

test('only top-level pages on the three exact HTTPS hosts',()=>{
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

async function openPopup(language,storage=new Map(),dark=false){
  const fields={};
  const document={documentElement:{dataset:{}},body:{dataset:{}},getElementById:id=>fields[id]};
  for (const [,id] of html.matchAll(/\bid="([^"]+)"/g)) {
    fields[id]={id,dataset:{},small:{},addEventListener(name,fn){this[name]=fn;},
      setAttribute(key,value){this[key]=value;},
      focus(){document.activeElement=this;},
      querySelector(tag){assert.equal(tag,'small');return this.small;}};
  }
  const options=html.match(/<select id="theme"[^>]*>([\s\S]*?)<\/select>/)[1];
  fields.theme.options=Array.from(options.matchAll(/<option value="([^"]+)"/g),([,value])=>({value}));
  const scheme={matches:dark,addEventListener(name,fn){assert.equal(name,'change');this.change=fn;}};
  const matchMedia=query=>{assert.equal(query,'(prefers-color-scheme: dark)');return scheme;};
  const localStorage={getItem:key=>storage.get(key),setItem:(key,value)=>storage.set(key,value)};
  const messages=[];
  const chrome={runtime:{sendMessage(msg){
    messages.push(structuredClone(msg));
    return {ok:messages.length>1,active:12};
  }}};
  vm.runInNewContext(popup,{document,chrome,navigator:{language},localStorage,matchMedia,setTimeout(){}});
  await new Promise(resolve=>setImmediate(resolve));
  return {fields,document,messages,system(dark){scheme.matches=dark;scheme.change();}};
}

test('system follows live changes while explicit pop-up themes persist per profile',async()=>{
  const storage=new Map([['language','ko'],['service','gemini']]);
  const {fields,document,messages,system}=await openPopup('en',storage,true);
  const applied=()=>document.documentElement.dataset.theme;
  const select=value=>{fields.theme.value=value;fields.theme.change();};
  assert.deepEqual(fields.theme.options.map(option=>option.value),['system','dark','white']);
  assert.equal(fields.theme.value,'system');
  assert.equal(applied(),'dark');
  system(false);
  assert.equal(applied(),'white');
  assert.equal(storage.has('theme'),false);
  for(const value of ['dark','white']){
    select(value);
    assert.equal(applied(),value);
    system(true);
    assert.equal(applied(),value);
    system(false);
    assert.equal(applied(),value);
    const reopened=await openPopup('en',storage,value==='white');
    assert.equal(reopened.fields.theme.value,value);
    assert.equal(reopened.document.documentElement.dataset.theme,value);
    assert.equal(reopened.document.activeElement,reopened.fields.gemini);
    assert.deepEqual(Object.fromEntries(storage),{language:'ko',service:'gemini',theme:value});
  }
  select('system');
  assert.equal(storage.get('theme'),'system');
  assert.equal(applied(),'white');
  system(true);
  assert.equal(applied(),'dark');
  assert.deepEqual(messages,[{kind:'ping'}]);
  const invalid=await openPopup('ja',new Map([['theme','constructor']]));
  assert.equal(invalid.fields.theme.value,'system');
  assert.equal(invalid.document.documentElement.dataset.theme,'white');
});

test('popup has visible, linked labels and single-select menus in controller order',()=>{
  const settings=html.match(/<div class="preferences">([\s\S]*?)<\/div>/)[1];
  assert.deepEqual(Array.from(settings.matchAll(/<select id="([^"]+)"/g),m=>m[1]),['theme','language']);
  for(const id of ['theme','language']){
    assert.match(settings,new RegExp(`<label for="${id}">\\s*<span id="${id}-label">[^<]+</span>\\s*<select id="${id}"`));
  }
  assert.doesNotMatch(settings,/\b(?:multiple|size|disabled|hidden|tabindex)\b/i);
});

test('both selector labels follow the language without changing the active service or theme',async()=>{
  const choices=html.match(/<select id="language"[^>]*>([\s\S]*?)<\/select>/)[1];
  assert.deepEqual(Array.from(choices.matchAll(/<option value="([^"]+)">([^<]+)/g),([,key,text])=>[key,text]),
    [['ko','한국어'],['en','English'],['ja','日本語']]);
  const storage=new Map([['service','claude'],['theme','dark']]);
  const {fields,document,messages}=await openPopup('en',storage);
  for(const [language,name,label,...modes] of [
    ['ko','언어','테마','시스템','다크','화이트'],
    ['ja','言語','テーマ','システム','ダーク','ホワイト'],
    ['en','Language','Theme','System','Dark','White']
  ]){
    fields.language.value=language;
    fields.language.change();
    assert.equal(fields['language-label'].textContent,name);
    assert.equal(fields['theme-label'].textContent,label);
    assert.equal(fields.language['aria-label'],name);
    assert.equal(fields.language.title,name);
    assert.equal(fields.theme['aria-label'],label);
    assert.equal(fields.theme.title,label);
    assert.deepEqual(fields.theme.options.map(option=>option.textContent),modes);
    assert.equal(fields.theme.value,'dark');
    assert.equal(document.documentElement.dataset.theme,'dark');
    assert.equal(fields.claude.dataset.recent,'true');
    assert.deepEqual(Object.fromEntries(storage),{language,service:'claude',theme:'dark'});
    for(const mode of ['system','white','dark']){
      fields.theme.value=mode;
      fields.theme.change();
      const reopened=await openPopup('fr',storage,true);
      assert.equal(reopened.fields['language-label'].textContent,name);
      assert.equal(reopened.fields['theme-label'].textContent,label);
      assert.equal(reopened.fields.language['aria-label'],name);
      assert.equal(reopened.fields.theme['aria-label'],label);
      assert.equal(reopened.fields.theme.value,mode);
      assert.equal(reopened.document.documentElement.lang,language);
      assert.equal(reopened.document.documentElement.dataset.theme,mode==='white'?'white':'dark');
      assert.equal(reopened.document.activeElement,reopened.fields.claude);
    }
  }
  assert.deepEqual(messages,[{kind:'ping'}]);
});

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

test('popup shares desktop text roles, button geometry and neutral theme colors',()=>{
  assert.match(html,/<link rel="stylesheet" href="status\.css">/);
  const css=fs.readFileSync(path.join(browser,'status.css'),'utf8');
  // Source guard for the flat popup stylesheet. Verify the rendered result in both browsers.
  function expectStyle(selector,expected){
    const actual={};
    for(const [,names,body] of css.matchAll(/([^{}]+)\{([^{}]*)\}/g)){
      if(!names.split(',').some(name=>name.trim()===selector))continue;
      for(const [,key,value] of body.matchAll(/([\w-]+)\s*:\s*([^;]+)/g))actual[key]=value.trim();
    }
    for(const [key,value] of Object.entries(expected))
      assert.equal(actual[key],value,`${selector} should use ${key}: ${value}`);
    if(expected.font)for(const prop of ['font-size','font-family','font-weight'])
      assert.equal(actual[prop],undefined,`${selector} should not override ${prop} independently`);
  }
  expectStyle(':root',{'--page':'#f5f5f6','--ink':'#242428','--surface':'#ffffff','--line':'#d0d0d4',
    '--active':'#090909','--muted':'#606068',font:'12px/1.5 system-ui, sans-serif'});
  expectStyle(':root[data-theme="dark"]',{'--page':'#18191b','--ink':'#eeeeee','--surface':'#292b2f',
    '--line':'#393b40','--active':'#ffffff','--muted':'#a0a0a5'});
  expectStyle('body',{font:'inherit'});
  for(const control of ['a','select','button']){
    expectStyle(control,{font:'inherit',border:'1px solid var(--line)','border-radius':'6px',
      padding:'5px','min-height':'28px',background:'var(--surface)'});
  }
  expectStyle('a[data-recent="true"]',{background:'var(--active)',color:'var(--page)','font-weight':'600'});
  expectStyle(':root',{'--hover':'#e6e6e8','--pressed':'#dadae0','--focus':'#606068'});
  expectStyle(':root[data-theme="dark"]',{'--hover':'#404248','--pressed':'#505259','--focus':'#909098'});
  for(const control of ['a','button:enabled','select:enabled']){
    expectStyle(control+':hover',{background:'var(--hover)'});
    expectStyle(control+':active',{background:'var(--pressed)'});
    expectStyle(control+':focus-visible',{background:'var(--focus)',color:'var(--page)'});
  }
  expectStyle('a[data-recent="true"]:focus-visible',{background:'var(--focus)',color:'var(--page)'});
  for(const control of ['a','button'])expectStyle(control+':focus-visible',{'text-decoration':'underline 2px'});
  for(const [,names,body] of css.matchAll(/([^{}]+)\{([^{}]*)\}/g)){
    if(/:(hover|active|focus|disabled)|data-recent/.test(names))
      assert.doesNotMatch(body,/\b(border|padding|margin|box-shadow|transform)\b/,names);
  }
  // Native outlines remain available when the system supplies its own palette.
  const normal=css.match(/@media \(forced-colors: none\)\s*\{(?:[^{}]|\{[^{}]*\})*\}/);
  assert.ok(normal);
  assert.doesNotMatch(css.replace(normal[0],''),/outline|forced-color-adjust|appearance:\s*none|label::after/);
  expectStyle('.preferences',{'flex-wrap':'wrap'});
  expectStyle('select',{appearance:'none','padding-inline-end':'26px'});
  expectStyle('.preferences label::after',{'pointer-events':'none',transform:'rotate(45deg)'});
  expectStyle('.preferences label:has(select:focus-visible)::after',{color:'var(--page)'});
  expectStyle('h1',{'font-size':'15px','font-weight':'600'});
  expectStyle('p',{'font-size':'11px',color:'var(--muted)'});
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
