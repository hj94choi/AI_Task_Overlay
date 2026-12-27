'use strict';
const copy = {
  ko: ['연결 확인 중…','이 PC에 연결됨','앱 연결 필요','다시 확인',
       '진행 중인 웹 응답 {n}개. 열어 둔 채팅 탭은 처음 설치한 후 새로고침하세요.',
       '캐릭터 아래 상태를 우클릭하고 AI 연결 → 웹 브라우저에서 연결을 켜세요.',
       '응답 상태만 이 PC의 앱으로 보냅니다.'],
  en: ['Checking connection…','Connected to this PC','Connect the desktop app','Check again',
       'Web responses in progress: {n}. Refresh open chat tabs after the first installation.',
       'Right-click the status below the character and enable AI connections → Web browser.',
       'Only response status goes to the app on this PC.'],
  ja: ['接続を確認中…','この PC に接続済み','アプリへの接続が必要です','再確認',
       '応答中のタブは {n} 件です。初回のインストール後に、開いているチャットを再読み込みしてください。',
       'キャラクターの下のステータスを右クリックして、AI 連携 → ウェブブラウザーで接続を有効にしてください。',
       '応答状態だけをこの PC のアプリに送信します。']
};
const el = id => document.getElementById(id);
const language = el('language');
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
