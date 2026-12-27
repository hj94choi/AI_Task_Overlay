# Web chat · 웹 채팅 · ウェブチャット

Windows x64 · Chrome / Edge · ChatGPT (`chatgpt.com`), Gemini (`gemini.google.com`), Claude (`claude.ai`)

## 설치할 때 한 번 선택하기

ZIP을 풀고 **Codex_Buddy_Setup.exe → 웹 브라우저 연동 → 설치**를 선택하세요. Chrome과 Edge 모두에 적용됩니다. 확장 설치, 개발자 모드, 추가 로그인은 필요 없습니다. 설치 화면에서 선택하지 않으면 기존 설정을 유지하며 새 PC에서는 기본적으로 꺼져 있습니다.

캐릭터 아래 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저 → 간편 연동 켜기 / 끄기**에서 언제든 변경할 수 있습니다. 캐릭터가 보이지 않으면 `Open_Codex_Buddy.cmd`를 사용하세요.

- **감지 범위**　일반 브라우저 창마다 선택된 탭을 확인합니다. 다른 프로그램을 사용 중이어도 브라우저 창을 열어 두면 됩니다. 여러 채팅을 지켜보려면 각각 별도 창에서 여세요. 같은 창의 숨겨진 탭, 절전이나 최소화로 접근성 정보가 없는 탭, 사이드바는 감지를 보장하지 않습니다.
- **동작**　응답 중지 버튼이 나타나면 시작, 잠시 사라졌다가 계속 보이지 않으면 완료로 추정합니다. 중지 버튼의 실행 이벤트를 받거나 창을 닫으면 중단으로 처리합니다. 탭을 바꾸거나 접근성 연결이 오래 끊겨도 추적은 중단됩니다. 실제 서버 요청을 취소하지 않습니다. 사이트와 브라우저에 따라 감지가 늦거나 빠질 수 있고 오류나 취소가 완료로 보일 수 있습니다.
- **개인정보**　현재 Windows 사용자 권한으로 [Windows UI 자동화](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-threading-issues)를 사용합니다. 선택된 페이지의 주소를 일시적으로 확인해 세 HTTPS 사이트에서만 중지 버튼을 찾습니다. 주소와 대화 내용을 기록하거나 외부로 보내지 않습니다. 로그인할 때 도우미가 이 PC의 선택을 읽습니다. 간편 연동을 끄면 전용 감지 프로세스가 종료됩니다.
- **기존 확장 사용자**　간편 연동 중에는 중복 표시를 막기 위해 확장 연결을 일시 중지합니다. 확장에서 연결 필요라고 표시될 수 있습니다. 숨겨진 탭도 감지하려면 간편 연동을 끄고 아래 확장 방식을 사용하세요.

## Quick setup

Extract the ZIP, run **Codex_Buddy_Setup.exe**, check **Enable web browser integration** and install. No extension or Developer mode is required. Right-click the status and use **AI connections → Web browser** to change this later. A fresh install starts with the option unchecked.

Windows accessibility checks the selected page address in each Chrome and Edge window and looks for response stop buttons on the three supported sites. No addresses or chat content are saved or sent externally. Detection is approximate. Switching tabs, minimizing a window or site changes can interrupt tracking. Use separate windows to watch multiple chats. Simple detection pauses the optional extension. Turn it off before following the advanced steps below.

## かんたん設定

ZIP を展開し、**Codex_Buddy_Setup.exe** を実行して **ウェブブラウザー連携** にチェックを入れ、インストールします。拡張機能や開発者モードは不要です。初期状態はオフです。ステータスを右クリックし、**AI 連携 → ウェブブラウザー** から後で変更できます。

Windows のアクセシビリティ機能で Chrome と Edge の各ウィンドウの選択中のページのアドレスを一時的に確認し、対象サイトの停止ボタンを検出します。アドレスや会話は保存・外部送信しません。タブの切り替え、最小化、画面の変更などで追跡が途切れる場合があります。複数の会話を確認する場合は別のウィンドウを使ってください。かんたん連携中は拡張機能の連携を一時停止します。以下の手順を使うときは先にオフにしてください。

---

## 선택 사항 · Optional extension for background tabs · 拡張機能による連携

### 한국어

1. ZIP을 풀고 `Codex_Buddy_Setup.exe`를 실행합니다. 설치 마지막에 캐릭터를 열거나 나중에 `Open_Codex_Buddy.cmd`로 엽니다. 캐릭터 아래 상태 표시를 우클릭하고 **언어 / Language / 言語 → 한국어**를 선택할 수 있습니다.
2. 같은 메뉴의 **AI 연결 → 웹 브라우저 → Chrome · Edge 연결…**을 선택하고 로컬 등록을 승인합니다. 이미 등록한 경우 **확장 폴더 및 설치 안내…**로 폴더를 다시 엽니다.
3. 사용할 브라우저 주소창에 `chrome://extensions/` 또는 `edge://extensions/`를 입력합니다. 개발자 모드를 켜고 **압축해제된 확장 프로그램을 로드합니다**를 선택한 뒤 아래의 **Extension** 폴더를 지정합니다. 설치용 ZIP을 선택하면 안 됩니다.
4. 이미 열어 둔 채팅 탭을 새로고침합니다. 브라우저 도구 모음에서 확장을 열어 **이 PC에 연결됨**을 확인합니다. 확장 언어는 오른쪽 위에서 따로 선택합니다. 이 표시는 로컬 프로그램과의 통신 성공을 뜻합니다. 해당 사이트의 접근 권한과 실제 응답 감지는 별도로 확인하세요.

### English

1. Extract the ZIP, run `Codex_Buddy_Setup.exe` and open the character. You can reopen it with `Open_Codex_Buddy.cmd`. Right-click the status under the character and choose **언어 / Language / 言語 → English**.
2. Select **AI connections → Web browser → Connect Chrome and Edge…** and confirm local registration. If already registered, choose **Extension folder and setup…**.
3. Open `chrome://extensions/` or `edge://extensions/`. Enable **Developer mode**, choose **Load unpacked**, then select the **Extension** directory below. Refresh any open chat tabs. The toolbar popup has its own language selector. **Connected to this PC** checks the local host only.
4. This experimental detector watches visible stop controls. Site changes, errors and background tabs may delay or misclassify completion. The extension sends the service name, a random task identifier and status to the local app. Chat text, titles and conversation URLs are not sent. To disconnect, use **Disconnect local host…**, then remove the extension from each browser.

### 日本語

1. ZIP を展開し、`Codex_Buddy_Setup.exe` を実行してキャラクターを開きます。あとから `Open_Codex_Buddy.cmd` でも開けます。キャラクターの下のステータスを右クリックし、**언어 / Language / 言語 → 日本語** を選びます。
2. **AI 連携 → ウェブブラウザー → Chrome・Edge に接続…** からローカル接続を許可します。登録済みの場合は **拡張機能フォルダーと設定…** を開きます。
3. `chrome://extensions/` または `edge://extensions/` でデベロッパーモードを有効にし、**パッケージ化されていない拡張機能を読み込む** から下の **Extension** フォルダーを選択します。開いているチャットを再読み込みします。拡張機能の言語はポップアップから選びます。接続済みの表示はローカル接続のみを確認します。
4. 停止ボタンの表示から応答状態を推定する試験機能です。サイトの変更やエラー、バックグラウンドタブでは誤判定や遅延が起こることがあります。ローカルアプリに渡すのはサービス名、ランダムな作業 ID、状態だけです。会話の内容、タイトル、会話の URL は送信しません。解除時は **ローカル接続を解除…** を選び、各ブラウザーから拡張機能を削除します。

## Extension folder · 확장 폴더 · 拡張機能フォルダー

```text
%LOCALAPPDATA%\Codex_Buddy\Browser\Extension
```

ID `gdgbjnlanjoaakemigmlkjdilcmnepjj` · Host `com.codex_buddy.web`

## 확장의 감지 방식과 한계

- 실험 기능입니다. 웹페이지의 응답 중지 버튼이 보이면 작업을 시작합니다. 버튼이 잠시 사라졌다가 돌아오는 경우를 거르고, 계속 사라져 있으면 완료로 추정합니다. 직접 중지하거나 대화에서 이탈하면 중단으로 처리합니다. 실제 서버 작업이 계속되는지, 답변이 정상인지까지는 판별할 수 없습니다.
- 같은 사이트를 여러 탭에서 열면 탭마다 별도 작업으로 셉니다. 사이트 변경, 특수한 도구 모드, 버튼이 없는 응답, 절전, 백그라운드 탭 제한 등에 따라 감지가 늦거나 누락될 수 있습니다. Chrome·Edge의 일반 탭에서 사용합니다. 사이드바나 내장 앱은 지원 범위에서 제외됩니다.
- 앱과 브라우저를 같은 Windows 사용자 및 권한 수준으로 실행하세요. 조직 정책으로 개발자 모드나 로컬 프로그램 연결이 차단된 환경은 지원하지 않습니다. 정책을 변경하지 마세요. 이 버전은 직접 로드하는 확장입니다. 스토어에 게시하지 않았습니다.

## 확장의 개인정보 처리 및 해제

확장은 위 세 HTTPS 사이트의 최상위 페이지에서 버튼 속성과 표시 여부만 관찰합니다. 브라우저가 사이트의 데이터를 읽고 변경할 수 있는 권한을 표시합니다. 동작 중에는 서비스 구분, 상태와 임의의 작업 ID만 Windows 로컬 연결로 전달합니다. 대화 내용, 입력값, 제목, 대화 주소, 쿠키를 수집하지 않으며 외부 서버로 전송하지 않습니다. 확장 언어만 브라우저의 로컬 저장소에 보관합니다.

호스트는 현재 사용자의 Chrome 및 Edge `NativeMessagingHosts`에 등록되고 이 확장의 고정 ID만 허용합니다. 확장 로드는 브라우저 프로필마다 별도로 승인합니다. 연결을 끄려면 **AI 연결 → 웹 브라우저 → 로컬 연결 해제…**를 선택하고 각 브라우저의 확장 관리에서 삭제합니다. 변경한 파일이 있을 경우 연결 해제 후 기존 폴더를 백업해 별도로 보관하고 다시 연결하세요. 앱을 제거하기 전에 로컬 연결부터 해제합니다.

[Chrome 설치](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world) · [Edge 설치](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading) · [Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) · [Edge Native Messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging)
