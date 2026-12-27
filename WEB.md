# Web chat · 웹 채팅 · ウェブチャット

Windows x64 · Chrome / Edge · ChatGPT (`chatgpt.com`), Gemini (`gemini.google.com`), Claude (`claude.ai`)

## 한국어

1. ZIP을 풀고 `Codex_Buddy_Setup.exe`를 실행합니다. 설치 마지막에 캐릭터를 열거나 나중에 `Open_Codex_Buddy.cmd`로 엽니다. 캐릭터 아래 상태 표시를 우클릭하고 **언어 / Language / 言語 → 한국어**를 선택할 수 있습니다.
2. 같은 메뉴의 **AI 연결 → 웹 브라우저 → Chrome · Edge 연결…**을 선택하고 로컬 등록을 승인합니다. 이미 등록한 경우 **확장 폴더 및 설치 안내…**로 폴더를 다시 엽니다.
3. 사용할 브라우저 주소창에 `chrome://extensions/` 또는 `edge://extensions/`를 입력합니다. 개발자 모드를 켜고 **압축해제된 확장 프로그램을 로드합니다**를 선택한 뒤 아래의 **Extension** 폴더를 지정합니다. 설치용 ZIP을 선택하면 안 됩니다.
4. 이미 열어 둔 채팅 탭을 새로고침합니다. 브라우저 도구 모음에서 확장을 열어 **이 PC에 연결됨**을 확인합니다. 확장 언어는 오른쪽 위에서 따로 선택합니다. 이 표시는 로컬 프로그램과의 통신 성공을 뜻합니다. 해당 사이트의 접근 권한과 실제 응답 감지는 별도로 확인하세요.

## English

1. Extract the ZIP, run `Codex_Buddy_Setup.exe` and open the character. You can reopen it with `Open_Codex_Buddy.cmd`. Right-click the status under the character and choose **언어 / Language / 言語 → English**.
2. Select **AI connections → Web browser → Connect Chrome and Edge…** and confirm local registration. If already registered, choose **Extension folder and setup…**.
3. Open `chrome://extensions/` or `edge://extensions/`. Enable **Developer mode**, choose **Load unpacked**, then select the **Extension** directory below. Refresh any open chat tabs. The toolbar popup has its own language selector. **Connected to this PC** checks the local host only.
4. This experimental detector watches visible stop controls. Site changes, errors and background tabs may delay or misclassify completion. The extension sends the service name, a random task identifier and status to the local app. Chat text, titles and conversation URLs are not sent. To disconnect, use **Disconnect local host…**, then remove the extension from each browser.

## 日本語

1. ZIP を展開し、`Codex_Buddy_Setup.exe` を実行してキャラクターを開きます。あとから `Open_Codex_Buddy.cmd` でも開けます。キャラクターの下のステータスを右クリックし、**언어 / Language / 言語 → 日本語** を選びます。
2. **AI 連携 → ウェブブラウザー → Chrome・Edge に接続…** からローカル接続を許可します。登録済みの場合は **拡張機能フォルダーと設定…** を開きます。
3. `chrome://extensions/` または `edge://extensions/` でデベロッパーモードを有効にし、**パッケージ化されていない拡張機能を読み込む** から下の **Extension** フォルダーを選択します。開いているチャットを再読み込みします。拡張機能の言語はポップアップから選びます。接続済みの表示はローカル接続のみを確認します。
4. 停止ボタンの表示から応答状態を推定する試験機能です。サイトの変更やエラー、バックグラウンドタブでは誤判定や遅延が起こることがあります。ローカルアプリに渡すのはサービス名、ランダムな作業 ID、状態だけです。会話の内容、タイトル、会話の URL は送信しません。解除時は **ローカル接続を解除…** を選び、各ブラウザーから拡張機能を削除します。

## Extension folder · 확장 폴더 · 拡張機能フォルダー

```text
%LOCALAPPDATA%\Codex_Buddy\Browser\Extension
```

ID `gdgbjnlanjoaakemigmlkjdilcmnepjj` · Host `com.codex_buddy.web`

## 감지 방식과 한계

- 실험 기능입니다. 웹페이지의 응답 중지 버튼이 보이면 작업을 시작합니다. 버튼이 잠시 사라졌다가 돌아오는 경우를 거르고, 계속 사라져 있으면 완료로 추정합니다. 직접 중지하거나 대화에서 이탈하면 중단으로 처리합니다. 실제 서버 작업이 계속되는지, 답변이 정상인지까지는 판별할 수 없습니다.
- 같은 사이트를 여러 탭에서 열면 탭마다 별도 작업으로 셉니다. 사이트 변경, 특수한 도구 모드, 버튼이 없는 응답, 절전, 백그라운드 탭 제한 등에 따라 감지가 늦거나 누락될 수 있습니다. Chrome·Edge의 일반 탭에서 사용합니다. 사이드바나 내장 앱은 지원 범위에서 제외됩니다.
- 앱과 브라우저를 같은 Windows 사용자 및 권한 수준으로 실행하세요. 조직 정책으로 개발자 모드나 로컬 프로그램 연결이 차단된 환경은 지원하지 않습니다. 정책을 변경하지 마세요. 이 버전은 직접 로드하는 확장입니다. 스토어에 게시하지 않았습니다.

## 개인정보 및 해제

확장은 위 세 HTTPS 사이트의 최상위 페이지에서 버튼 속성과 표시 여부만 관찰합니다. 브라우저가 사이트의 데이터를 읽고 변경할 수 있는 권한을 표시합니다. 동작 중에는 서비스 구분, 상태와 임의의 작업 ID만 Windows 로컬 연결로 전달합니다. 대화 내용, 입력값, 제목, 대화 주소, 쿠키를 수집하지 않으며 외부 서버로 전송하지 않습니다. 확장 언어만 브라우저의 로컬 저장소에 보관합니다.

호스트는 현재 사용자의 Chrome 및 Edge `NativeMessagingHosts`에 등록되고 이 확장의 고정 ID만 허용합니다. 확장 로드는 브라우저 프로필마다 별도로 승인합니다. 연결을 끄려면 **AI 연결 → 웹 브라우저 → 로컬 연결 해제…**를 선택하고 각 브라우저의 확장 관리에서 삭제합니다. 변경한 파일이 있을 경우 연결 해제 후 기존 폴더를 백업해 별도로 보관하고 다시 연결하세요. 앱을 제거하기 전에 로컬 연결부터 해제합니다.

[Chrome 설치](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world) · [Edge 설치](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading) · [Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) · [Edge Native Messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging)
