// Run with node --test _project/browser/Detect.test.cjs. No browser, accounts,
// network access or npm packages. The browser integration suite covers real CSS.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '../../Browser/detect.js'), 'utf8');
const chat = 'https://chatgpt.com', gemini = 'https://gemini.google.com', claude = 'https://claude.ai';
const forbidden = () => { throw new Error('Unexpected content or address access'); };
function protect(obj, names) {
  for (const key of names) Object.defineProperty(obj, key, { get: forbidden });
  return obj;
}

// Small metadata-only element double. Fail loudly if a new selector is not
// represented here instead of silently accepting it as a positive match.
function el(tag, attrs = {}, parent = null) {
  function match(s) {
    const m = /^([\w-]*)(?:\.([\w-]+)|\[([\w-]+)(?:([*^]?=)"([^"]*)"( i)?)?\])?$/.exec(s);
    assert(m && s, 'Unsupported fixture selector ' + s);
    if (m[1] && m[1] !== tag) return false;
    if (m[2]) return (attrs.class || '').split(' ').includes(m[2]);
    if (!m[3]) return true;
    if (!Object.hasOwn(attrs, m[3])) return false;
    if (!m[4]) return true;
    const a = m[6] ? attrs[m[3]].toLowerCase() : attrs[m[3]];
    const b = m[6] ? m[5].toLowerCase() : m[5];
    return m[4] === '^=' ? a.startsWith(b) : m[4] === '*=' ? a.includes(b) : a === b;
  }
  return protect({
    attrs, visible: true, rendered: true,
    matches(selector) { return selector.split(',').some(match); },
    closest(selector) { return this.matches(selector) ? this : parent?.closest(selector) || null; },
    getClientRects() { return this.rendered ? [{}] : []; },
    checkVisibility() { return this.visible; }
  }, ['textContent','innerText','value','innerHTML','outerHTML','id','title','href']);
}
const button = (label, parent) => el('button', { 'aria-label': label }, parent);
function events() {
  const listeners = new Map();
  return {
    addEventListener(name, cb) { assert(!listeners.has(name)); listeners.set(name, cb); },
    emit(name, detail = {}) { listeners.get(name)?.(detail); }
  };
}
function page(origin, controls, options = {}) {
  const ports = [], pending = new Map();
  let callback, observing = false, now = 0, serial = 0;
  const window = { ...events(), navigation: events() };
  window.top = options.framed ? {} : window;
  const document = protect({
    ...events(), prerendering: !!options.prerendering,
    querySelectorAll(selector) { return controls.filter(node => node.matches(selector)); }
  }, ['title','URL','location','body','cookie','referrer']);
  const context = vm.createContext({
    document, window, location: protect({ origin }, ['href','pathname','search','hash']),
    performance: { now: () => now },
    setTimeout(fn, delay) { pending.set(++serial, { when: now + delay, fn }); return serial; },
    clearTimeout(id) { pending.delete(id); },
    MutationObserver: class {
      constructor(cb) { callback = cb; }
      observe(root, config) {
        assert.equal(root, document);
        assert(!config.characterData && !config.attributeOldValue);
        assert(!config.attributeFilter.some(x => ['value','title','href','id'].includes(x)));
        observing = true;
      }
      disconnect() { observing = false; }
    },
    chrome: { runtime: { connect(params) {
      assert.equal(JSON.stringify(params), '{"name":"buddy-v1"}');
      let lost;
      const port = {
        sent: [], onDisconnect: { addListener(fn) { lost = fn; } },
        disconnect() { lost(); },
        postMessage(data) {
          assert.deepEqual(Object.keys(data), ['kind']);
          assert.match(data.kind, /^(start|done|stop)$/);
          port.sent.push(data.kind);
        }
      };
      ports.push(port);
      return port;
    } } }
  });
  const inject = () => vm.runInContext(source, context);
  inject();
  return {
    window, document, ports, inject, sent: () => ports.map(port => port.sent),
    replace(...next) { controls = next; if (observing) callback(); },
    click(target, isTrusted = true) { document.emit('click', { target, isTrusted }); },
    tick(ms) {
      const end = now + ms;
      for (let i = 0; i < 500; i++) {
        let next;
        for (const [id, timer] of pending)
          if (timer.when <= end && (!next || timer.when < next.when)) next = { id, ...timer };
        if (!next) { now = end; return; }
        now = next.when; pending.delete(next.id); next.fn();
      }
      throw new Error('Unbounded callback loop');
    }
  };
}

test('initial control and stable completion across three sites and three languages', () => {
  for (const [origin, labels] of [
    [chat, ['Stop streaming','Stop generating','생성 중지','응답 생성 중단','生成を停止']],
    [gemini, ['Stop response','대답 중지','응답 중지','回答を停止']],
    [claude, ['Stop Response','응답 중단','응답 생성 중지','応答を停止']]
  ]) {
    for (const label of labels) {
      const p = page(origin, [button(label)]);
      assert.deepEqual(p.sent(), [['start']], label);
      p.replace(button('Send message')); p.tick(1100);
      assert.deepEqual(p.sent(), [['start','done']], label);
    }
  }
  for (const [origin, control] of [
    [chat, el('button', {'data-testid':'stop-button'})],
    [claude, el('div', {role:'button','data-testid':'chat-input-stop'})],
    [gemini, el('button', {class:'send-button stop','aria-label':'停止'}, el('input-area-v2'))]
  ]) assert.deepEqual(page(origin, [control]).sent(), [['start']]);
});

test('ignored controls, origins, frames, duplicate injection and prerendering', () => {
  const stop = button('Stop response');
  for (const origin of ['http://chatgpt.com','https://claude.ai.invalid','https://www.google.com'])
    assert.deepEqual(page(origin, [stop]).sent(), []);
  assert.deepEqual(page(chat, [stop], {framed:true}).sent(), []);
  const p = page(gemini, [
    button('Stop recording'), button('Stop reading aloud'), button('음성 입력 중지'), button('録音を停止'),
    button('Stop'), el('button',{class:'stop'}), button('Stop response', el('model-response')),
    button('Stop generating', el('article')), button('Stop generating', el('div', {contenteditable:'true'})),
    button('Stop response', el('section', {'aria-hidden':'true'})),
    button('Stop response', el('div', {'data-testid':'voice-mode'})),
    el('button', {'data-testid':'stop-response-button','aria-label':'Stop dictating'}),
    el('button', {'data-testid':'stop-button'})
  ]);
  p.inject(); p.tick(2000);
  assert.deepEqual(p.sent(), []);
  const q = page(chat, [stop], {prerendering:true});
  assert.deepEqual(q.sent(), []);
  q.document.prerendering = false; q.document.emit('prerenderingchange');
  assert.deepEqual(q.sent(), [['start']]);
});

test('Korean ChatGPT stop control survives a tab switch without matching unrelated actions', () => {
  const label = '생성 중단하기';
  for (const attrs of [{}, {'data-testid':'stop-button'}]) {
    const p = page(chat, [button('메시지 보내기'), button('녹음 중단하기'),
      button('음성 생성 중단하기'), button(label, el('article'))]);
    assert.deepEqual(p.sent(), []);
    p.replace(el('button', {...attrs, 'aria-label':label})); p.tick(200);
    p.document.hidden = true; p.document.emit('visibilitychange'); p.tick(1500);
    assert.deepEqual(p.sent(), [['start']]);
    p.replace(button('메시지 보내기')); p.tick(1100);
    assert.deepEqual(p.sent(), [['start','done']]);
  }
});

test('dynamic visibility, overlapping controls and brief gaps share one port in a background tab', () => {
  const stop = button('Stop response'), other = button('응답 중지');
  stop.visible = false; other.rendered = false;
  const p = page(claude, [stop, other]);
  assert.deepEqual(p.sent(), []);
  stop.visible = true; p.document.emit('transitionend'); p.tick(150);
  p.document.hidden = true; p.document.emit('visibilitychange');
  other.rendered = true; p.replace(stop, other); p.tick(200);
  p.replace(other); p.tick(200); p.replace(); p.tick(420);
  p.replace(stop); p.tick(1800);
  assert.deepEqual(p.sent(), [['start']]);
  stop.attrs['aria-label'] = 'Send'; p.replace(stop); p.tick(1200);
  assert.deepEqual(p.sent(), [['start','done']]);
  p.replace(other); p.tick(150); p.ports[0].disconnect(); p.tick(6000);
  assert.deepEqual(p.sent(), [['start','done'], ['start']]);
});

test('trusted cancellation needs disappearance and nested icons work', () => {
  const stop = button('Stop generating'), icon = el('svg', {}, stop);
  const p = page(chat, [stop]);
  p.click(icon); p.tick(300);
  assert.deepEqual(p.sent(), [['start']]);
  p.replace(); p.tick(1200);
  p.replace(stop); p.tick(150); p.click(icon, false); p.replace(); p.tick(1200);
  p.replace(stop); p.tick(150); p.click(icon); p.tick(9000); p.replace(); p.tick(1200);
  assert.deepEqual(p.sent(), [['start','stop'], ['start','done'], ['start','done']]);
});

test('SPA route creation versus switching, pagehide and BFCache restoration', () => {
  const stop = button('Stop response');
  const p = page(claude, [stop]);
  const go = navigationType => p.window.navigation.emit('currententrychange',
    protect({navigationType}, ['from','destination','url','state']));
  go('replace'); p.tick(1500);
  assert.deepEqual(p.sent(), [['start']]);
  p.click(el('a')); go('push'); p.replace(); p.tick(1200);
  assert.deepEqual(p.sent(), [['start','stop']]);
  p.replace(stop); p.tick(130); p.window.emit('popstate'); p.replace(); p.tick(1200);
  p.replace(stop); p.tick(120); p.window.emit('pagehide', {persisted:true});
  p.ports[2].disconnect(); p.tick(12000);
  assert.deepEqual(p.sent(), [['start','stop'], ['start','stop'], ['start','stop']]);
  p.window.emit('pageshow', {persisted:true}); p.replace(); p.tick(1000);
  assert.deepEqual(p.sent().at(-1), ['start','done']);
});

test('disconnected worker retries slowly while active, never after completion or unload', () => {
  const p = page(chat, [button('Stop generating')]);
  p.ports[0].disconnect(); p.tick(2900); assert.equal(p.ports.length, 1);
  p.tick(200); assert.equal(p.ports.length, 2);
  p.ports[1].disconnect(); p.tick(5900); assert.equal(p.ports.length, 2);
  p.tick(200); p.replace(); p.tick(1000);
  p.ports[2].disconnect(); p.tick(90000);
  assert.deepEqual(p.sent(), [['start'], ['start'], ['start','done']]);
  p.replace(button('Stop streaming')); p.tick(200); p.ports[3].disconnect();
  p.window.emit('pagehide'); p.tick(90000);
  assert.equal(p.ports.length, 4);
});
