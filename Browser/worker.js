'use strict';

// One native process per browser profile while work is in flight. Content
// scripts don't pick providers, supply identifiers or request native actions.
const providers = new Map([
  ['https://chatgpt.com', 'chatgpt-web'],
  ['https://gemini.google.com', 'gemini-web'],
  ['https://claude.ai', 'claude-web']
]);
const sessions = new Map();
const requests = [];
let host;

function reset(port) {
  if (!port || port !== host) return;
  host = undefined;
  const abandoned = requests.splice(0);
  const pages = Array.from(sessions.keys());
  sessions.clear();
  try { port.disconnect(); } catch {}
  for (const page of pages) page.disconnect();
  for (const respond of abandoned) respond(false);
}

function send(signal, respond) {
  try {
    if (!host) {
      const port = chrome.runtime.connectNative('com.codex_buddy.web');
      host = port;
      port.onDisconnect.addListener(() => {
        void chrome.runtime.lastError;
        reset(port);
      });
      port.onMessage.addListener(answer => {
        if (port !== host) return;
        const finish = requests.shift();
        if (!finish || answer?.ok !== true) {
          if (finish) finish(false);
          reset(port);
          return;
        }
        finish(true);
        if (!sessions.size && !requests.length) reset(port);
      });
    }
    requests.push(respond);
    host.postMessage(signal);
  } catch {
    if (host) reset(host);
    else respond(false);
  }
}

chrome.runtime.onConnect.addListener(page => {
  const sender = page.sender;
  const provider = providers.get(sender?.origin);
  if (!provider || sender.id !== chrome.runtime.id || sender.frameId !== 0 ||
      !Number.isInteger(sender.tab?.id) || page.name !== 'buddy-v1') {
    page.disconnect();
    return;
  }
  let ended = false;
  function end(kind) {
    if (ended) return;
    ended = true;
    const id = sessions.get(page);
    sessions.delete(page);
    if (id) send({provider, id, kind}, () => {});
    page.disconnect();
  }
  page.onDisconnect.addListener(() => end('stop'));
  page.onMessage.addListener(message => {
    if (ended) return;
    const kind = message?.kind;
    if (Object.keys(message ?? {}).length !== 1) return end('stop');
    if (kind === 'start' && !sessions.has(page)) {
      const id = crypto.randomUUID().replaceAll('-', '');
      sessions.set(page, id);
      send({provider, id, kind}, () => {});
    } else if (kind === 'done' || kind === 'stop') end(kind);
    else if (kind !== 'start') end('stop');
  });
});

// Confirm setup once without inspecting, reloading or injecting into open tabs.
chrome.runtime.onInstalled.addListener(({reason}) => {
  if (reason === 'install' || reason === 'update') send({kind: 'ping'}, () => {});
});

// Only the packaged popup may request a manual connection test.
chrome.runtime.onMessage.addListener((message, sender, respond) => {
  if (sender.id !== chrome.runtime.id || sender.url !== chrome.runtime.getURL('status.html')
      || message?.kind !== 'ping') return false;
  send({kind: 'ping'}, ok => respond({ok, active: sessions.size}));
  return true;
});
