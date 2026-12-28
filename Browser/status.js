'use strict';
const copy = {
  ko: ['연결 확인 중…','이 PC에 연결됨','앱 연결 필요','다시 확인',
       '진행 중인 웹 응답　{n}\n설치나 업데이트 전에 연 채팅 탭은 응답이 끝나고 초안을 저장한 뒤 직접 새로고침하세요.',
       '상태 표시를 우클릭하고 AI 연결 → 웹 브라우저 → 확장 프로그램 설치…를 선택하세요.',
       '응답 상태만 이 PC의 앱으로 보냅니다.'],
  en: ['Checking connection…','Connected to this PC','Connect the desktop app','Check again',
       'Web responses in progress　{n}\nFor chat tabs open before installation or update, wait for replies to finish and save drafts before refreshing each tab.',
       'Right-click the status panel and choose AI connections → Web browser → Set up extension…',
       'Only response status goes to the app on this PC.'],
  ja: ['接続を確認中…','この PC に接続済み','アプリへの接続が必要です','再確認',
       '応答中のタブ　{n}\nインストールや更新の前から開いているチャットは、応答を待って下書きを保存してから、手動で再読み込みしてください。',
       'ステータスを右クリックし、AI 連携 → ウェブブラウザー → 拡張機能を設定… を選んでください。',
       '応答状態だけをこの PC のアプリに送信します。']
};
const el = id => document.getElementById(id);
const language = el('language');
el('hint').style.whiteSpace = 'pre-line';
const preferred = localStorage.getItem('language') || navigator.language.split('-')[0];
language.value = Object.hasOwn(copy, preferred) ? preferred : 'en';
let result;
function render() {
  document.documentElement.lang = language.value;
  const [wait, yes, no, again, help, setup, privacy] = copy[language.value];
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
  localStorage.setItem('language', language.value);
  render();
});
el('check').addEventListener('click', check);
check();
