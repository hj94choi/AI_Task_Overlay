'use strict';
const copy = {
  ko: {
    title: 'AI 컨트롤러', recent: '최근 선택',
    language: '언어', theme: '테마', modes: {system: '시스템', dark: '다크', white: '화이트'},
    intro: '이 프로필의 새 탭에서 엽니다. 로그인이 필요하면 해당 사이트에서 직접 하세요.',
    wait: '연결 확인 중…', yes: '이 PC에 연결됨', no: '앱 연결 필요', again: '다시 확인',
    help: '진행 중인 웹 응답　{n}\n설치나 업데이트 전에 연 채팅 탭은 응답이 끝나고 초안을 저장한 뒤 직접 새로고침하세요.',
    setup: '상태 표시를 우클릭하고 AI 연결 → 웹 브라우저 → 확장 프로그램 설치…를 선택하세요.',
    privacy: '응답 상태만 이 PC의 앱으로 보냅니다.'
  },
  en: {
    title: 'AI controller', recent: 'Last selected',
    language: 'Language', theme: 'Theme', modes: {system: 'System', dark: 'Dark', white: 'White'},
    intro: 'Open a new tab in this profile. Sign in on the site if needed.',
    wait: 'Checking connection…', yes: 'Connected to this PC', no: 'Connect the desktop app', again: 'Check again',
    help: 'Web responses in progress　{n}\nFor tabs open before setup or an update, wait for replies to finish and save drafts before refreshing.',
    setup: 'Right-click the status panel and choose AI connections → Web browser → Set up extension…',
    privacy: 'Only response status goes to the app on this PC.'
  },
  ja: {
    title: 'AI コントローラー', recent: '前回の選択',
    language: '言語', theme: 'テーマ', modes: {system: 'システム', dark: 'ダーク', white: 'ホワイト'},
    intro: 'このプロファイルの新しいタブで開きます。必要に応じて各サイトでログインしてください。',
    wait: '接続を確認中…', yes: 'この PC に接続済み', no: 'アプリへの接続が必要です', again: '再確認',
    help: '応答中のタブ　{n}\nインストールや更新の前から開いているチャットは、応答を待って下書きを保存してから、手動で再読み込みしてください。',
    setup: 'ステータスを右クリックし、AI 連携 → ウェブブラウザー → 拡張機能を設定… を選んでください。',
    privacy: '応答状態だけをこの PC のアプリに送信します。'
  }
};
const el = id => document.getElementById(id);
const language = el('language');
const theme = el('theme');
const systemDark = matchMedia('(prefers-color-scheme: dark)');
const services = ['chatgpt', 'gemini', 'claude'].map(el);
function saved(key) {
  try { return localStorage.getItem(key); } catch { return null; }
}
function remember(key, value) {
  try { localStorage.setItem(key, value); } catch { /* Keep the popup usable without storage. */ }
}
const preferred = saved('language') || navigator.language.split('-')[0];
language.value = Object.hasOwn(copy, preferred) ? preferred : 'en';
const mode = saved('theme');
theme.value = Object.hasOwn(copy.en.modes, mode) ? mode : 'system';
function applyTheme() {
  document.documentElement.dataset.theme = theme.value === 'system'
    ? (systemDark.matches ? 'dark' : 'white') : theme.value;
}
theme.addEventListener('change', () => {
  remember('theme', theme.value);
  applyTheme();
});
systemDark.addEventListener('change', applyTheme);
applyTheme();
// The browser follows fixed links. A stored value can only mark an existing link.
let recent = saved('service');
let result;
function render() {
  document.documentElement.lang = language.value;
  const {title, intro, wait, yes, no, again, help, setup, privacy} = copy[language.value];
  for (const field of [theme, language]) {
    const label = copy[language.value][field.id];
    el(field.id + '-label').textContent = label;
    field.title = label;
    field.setAttribute('aria-label', label);
  }
  for (const option of theme.options) option.textContent = copy[language.value].modes[option.value];
  el('title').textContent = title;
  el('intro').textContent = intro;
  for (const link of services) {
    link.dataset.recent = String(link.id === recent);
    link.querySelector('small').textContent = link.id === recent ? copy[language.value].recent : '';
  }
  el('state').textContent = result ? (result.ok ? yes : no) : wait;
  el('hint').textContent = result ? (result.ok ? help.replace('{n}', result.active) : setup) : '';
  el('check').disabled = !result;
  el('check').textContent = again;
  el('privacy').textContent = privacy;
  document.body.dataset.ok = result ? String(result.ok) : '';
}
async function check() {
  result = undefined;
  render();
  try {
    result = await Promise.race([
      chrome.runtime.sendMessage({kind:'ping'}),
      new Promise(resolve => setTimeout(() => resolve({ok:false}), 5000))
    ]) || {ok:false};
  } catch { result = {ok:false}; }
  render();
}
language.addEventListener('change', () => {
  remember('language', language.value);
  render();
});
for (const link of services) {
  link.addEventListener('click', () => {
    recent = link.id;
    remember('service', recent);
    render();
  });
  if (link.id === recent) link.focus();
}
el('check').addEventListener('click', check);
check();
