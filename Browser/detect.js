// Isolated content script. Match controls only. No transcript, editor,
// history entry, address, page title or conversation identifier is read.
(() => {
  'use strict';
  if (window !== window.top) return;
  const markers = {
    'https://chatgpt.com': '[data-testid="stop-button"],[data-testid="composer-stop-button"]',
    'https://gemini.google.com': 'button.stop,button.stop-button,[data-testid="stop-response-button"]',
    'https://claude.ai': '[data-testid="chat-input-stop"],[data-testid="stop-response-button"]'
  }[location.origin];
  if (!markers || globalThis.__buddyDetectorV1) return;
  globalThis.__buddyDetectorV1 = true;

  // Match complete accessible names. A substring like "Stop" also matches
  // dictation, voice conversations, read-aloud controls and recordings.
  const labels = names => names.map(name => '[aria-label="' + name + '" i]').join(',');
  const generation = labels([
    'Stop generating', 'Stop generation', 'Stop streaming', 'Stop response',
    'Stop responding', 'Stop generating response', 'Stop generating answer',
    '생성 중지', '생성 중단', '생성 중단하기', '응답 중지', '응답 중단', '응답 생성 중지', '응답 생성 중단',
    '스트리밍 중지', '대답 중지', '답변 중지', '답변 생성 중지', '답변 생성 중단',
    '生成を停止', '生成を中止', '応答を停止', '応答を中止', '回答を停止', '回答を中止',
    '回答の生成を停止', '応答の生成を停止', 'ストリーミングを停止'
  ]);
  const short = labels(['Stop', '중지', '중단', '停止', '中止']);
  const buttons = 'button,[role="button"]';
  const exclude = [
    '[hidden]', '[inert]', '[aria-hidden="true"]', '[contenteditable="true"]', '[role="textbox"]',
    'article', 'pre', 'code', 'blockquote', '[data-message-author-role]', '[data-is-streaming]',
    '[data-testid^="conversation-turn-"]', '[data-testid="user-message"]', '[data-testid="assistant-message"]',
    '[data-testid^="chat-message-"]', '.font-claude-message', '.markdown', '.user-message',
    'message-content', 'model-response', 'user-query', 'audio', 'video', 'rich-textarea',
    '[data-testid*="voice" i]', '[data-testid*="dictat" i]', '[data-testid*="recording" i]'
  ].join(',');
  const candidates = generation + ',' + markers;

  function isStop(button) {
    if (!button?.matches(buttons) || button.closest(exclude)) return false;
    if (!button.matches(generation)) {
      if (!button.matches(markers)) return false;
      if (button.matches('[aria-label]') && !button.matches(short)) return false;
      // A generic .stop class alone is not evidence of a Gemini response.
      if (button.matches('button.stop,button.stop-button') &&
          !button.closest('input-area-v2,input-area,.send-button-container,button.send-button')) return false;
    }
    return button.getClientRects().length > 0 &&
      (!button.checkVisibility || button.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true }));
  }
  function busy() {
    for (const button of document.querySelectorAll(candidates)) if (isStop(button)) return true;
    return false;
  }

  let job = null;
  let paused = true, scanTimer = 0, switchTimer = 0, nextScan = 0, linkUntil = 0;

  function reconnect(task) {
    if (job !== task || task.retry || paused) return;
    task.retry = setTimeout(() => {
      task.retry = 0;
      if (!paused && job === task && !task.ending && busy()) connect(task);
    }, task.delay);
    task.delay = Math.min(task.delay * 2, 60000);
  }
  function connect(task) {
    try {
      const port = chrome.runtime.connect({ name: 'buddy-v1' });
      task.port = port;
      port.onDisconnect.addListener(() => {
        void chrome.runtime.lastError;
        if (job !== task || task.port !== port) return;
        task.port = null;
        reconnect(task);
      });
      port.postMessage({ kind: 'start' });
    } catch {
      try { task.port?.disconnect(); } catch { /* Extension reloaded. */ }
      task.port = null;
      reconnect(task);
    }
  }
  function finish(kind) {
    const task = job;
    if (!task) return;
    job = null;
    clearTimeout(task.retry);
    clearTimeout(task.ending);
    // The worker retires the port after consuming this one terminal event.
    try { task.port?.postMessage({ kind }); } catch { /* The worker already disconnected. */ }
  }
  function scan() {
    clearTimeout(scanTimer);
    scanTimer = 0;
    if (paused || switchTimer) return;
    const now = performance.now();
    nextScan = now + 100;
    if (busy()) {
      if (!job) {
        job = { port: null, retry: 0, delay: 3000, ending: 0, started: now, stopUntil: 0 };
        connect(job);
      } else {
        clearTimeout(job.ending);
        job.ending = 0;
        if (!job.port && !job.retry) reconnect(job);
      }
    } else if (job && !job.ending) {
      // A framework can replace the control or show overlapping composers
      // during a render. Only a stable disappearance ends this turn.
      const task = job;
      const stopped = now < task.stopUntil;
      task.ending = setTimeout(() => {
        if (job !== task) return;
        task.ending = 0;
        if (busy()) scan();
        else finish(stopped || performance.now() < task.stopUntil ? 'stop' : 'done');
      }, 750);
    }
  }
  function requestScan() {
    if (paused || scanTimer || switchTimer) return;
    const wait = nextScan - performance.now();
    if (wait <= 0) scan();
    else scanTimer = setTimeout(scan, wait);
  }
  document.addEventListener('click', event => {
    if (paused || !event.isTrusted || !event.target?.closest) return;
    const button = event.target.closest(buttons);
    if (isStop(button)) {
      if (!job) scan();
      // The site can ask for a second confirmation. A click alone is not
      // terminal while the generator is still visibly running.
      if (job) job.stopUntil = performance.now() + 8000;
    } else if (event.target.closest('a,[role="link"],nav,aside') && !event.target.closest(exclude)) {
      linkUntil = performance.now() + 1500;
    }
  }, true);

  function routeChange(type) {
    if (paused || !job) return;
    const now = performance.now();
    if (type === 'traverse' || now < linkUntil) {
      finish('stop');
      switchTimer = setTimeout(() => { switchTimer = 0; scan(); }, 600);
    } else if (type === 'push' || type === 'replace') {
      // A first prompt can create a history entry without changing the
      // conversation. Keep the same port when its stop control persists.
      if (job.ending || !busy() || now - job.started > 1500) job.stopUntil = now + 1100;
      requestScan();
    }
  }
  window.navigation?.addEventListener('currententrychange', event => routeChange(event.navigationType));
  window.addEventListener('popstate', () => routeChange('traverse'));
  const observer = new MutationObserver(requestScan);
  function resume() {
    if (!paused || document.prerendering) return;
    paused = false;
    observer.observe(document, {
      childList: true, subtree: true, attributes: true,
      attributeFilter: ['aria-label', 'aria-hidden', 'data-testid', 'class', 'hidden', 'inert', 'style', 'role']
    });
    scan();
  }
  window.addEventListener('pagehide', () => {
    paused = true;
    observer.disconnect();
    clearTimeout(scanTimer);
    clearTimeout(switchTimer);
    scanTimer = switchTimer = linkUntil = 0;
    finish('stop');
  });
  window.addEventListener('pageshow', resume);
  document.addEventListener('prerenderingchange', resume);
  document.addEventListener('visibilitychange', scan);
  document.addEventListener('transitionend', requestScan);
  window.addEventListener('resize', requestScan);
  resume();
})();
