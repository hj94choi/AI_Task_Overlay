# Web chat · 웹 채팅 · ウェブチャット

Windows x64 · Chrome / Edge · ChatGPT (`chatgpt.com`), Gemini (`gemini.google.com`), Claude (`claude.ai`)

## 한국어

ZIP을 풀고 `Codex_Buddy_Setup.exe`를 실행하세요. 설치 후 캐릭터가 보이지 않으면 `Open_Codex_Buddy.cmd`로 엽니다. 상태 표시를 우클릭하면 **언어 / Language / 言語**와 **상태 표시 위치 → 왼쪽 / 오른쪽 / 위 / 아래**를 선택할 수 있습니다. 기본 위치는 아래입니다.

### 평소 쓰는 창에서 감지하기

설치할 때 **웹 브라우저 연동**을 체크하거나, 나중에 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저 → 간편 연동 켜기…**를 선택하세요. 새 설치에서는 기본적으로 꺼져 있습니다. 체크하지 않고 설치하면 기존 선택을 유지합니다. 두 브라우저 모두에 적용되며, 확장이나 개발자 모드가 필요 없습니다.

- 각 일반 창에서 선택한 탭의 응답 시작을 감지합니다. 다른 탭으로 이동해도 그 이유만으로 중단으로 표시하지 않습니다. 시작을 감지한 탭을 다시 확인하며, 숨겨진 탭에서 상태를 읽을 수 없으면 원래 탭을 선택할 때까지 완료 알림이 늦어질 수 있습니다.
- 30분 동안 계속 숨겨진 작업은 추적을 끝내고 중단으로 표시합니다. 탭이나 창을 닫은 경우에도 중단으로 표시할 수 있습니다. 사이트에 보낸 요청은 취소하지 않습니다.
- [Windows UI 자동화](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-threading-issues)로 페이지 주소를 일시적으로 확인하고 위 세 사이트에서 응답 중지 버튼을 찾습니다. 간편 연동을 켜면 기존 확장 연결은 일시 중지됩니다. **간편 연동 끄기**로 일반 창 감지를 중지할 수 있습니다.

### 여러 탭을 확인할 전용 창 열기

1. 상태 표시를 우클릭하고 **웹 AI 열기 → ChatGPT · Chrome** 또는 **Claude · Edge**처럼 원하는 서비스와 브라우저를 선택하세요. 간편 연동을 켜거나 확장을 설치할 필요가 없습니다.
2. 선택한 브라우저의 Buddy 전용 프로필에서 처음에 직접 로그인하세요. 기존 프로필에서 쿠키나 로그인 정보를 복사하지 않습니다. 같은 브라우저를 다시 선택하면 전용 프로필에 새 탭이 열립니다.
3. 전용 창에서는 백그라운드 탭도 감지합니다. 우클릭 메뉴의 **AI별 작업 상태**에서 ‘전용 창’ 표시를 확인하세요. **캐릭터나 Codex를 종료해도 전용 창은 열려 있습니다.** 감지를 끝내려면 해당 브라우저의 전용 창을 모두 닫으세요.

전용 창은 브라우저가 제공하는 로컬 디버깅 파이프로 연결됩니다. Buddy는 전용 창의 탭 주소를 일시적으로 확인하고 지원 사이트의 최상위 페이지에서 버튼 상태를 읽습니다. 네트워크 디버깅 포트는 열지 않습니다. Buddy는 대화나 방문 주소를 기록하거나 외부에 보내지 않습니다. 브라우저 자체는 전용 프로필에 쿠키, 로그인 세션, 방문 기록을 저장할 수 있습니다. 아래 프로필 폴더는 비공개로 보관하세요. `.buddy` 파일에는 포함되지 않습니다.

응답 중지 버튼이 나타나면 시작, 사라진 상태가 이어지면 완료로 추정합니다. 직접 중지하거나 오류가 난 응답도 완료로 보일 수 있습니다. 사이트 변경, 절전, 최소화, 탭 폐기, 조직 정책에 따라 감지가 늦거나 누락될 수 있습니다. 전용 창 메뉴에는 지원되는 설치 위치와 정책을 확인한 브라우저만 나타납니다. 연결 오류가 나면 전용 창을 닫은 후 다시 여세요.

## English

Extract the ZIP and run `Codex_Buddy_Setup.exe`. Reopen the character with `Open_Codex_Buddy.cmd`. Right-click the status to choose **언어 / Language / 言語 → English** or **Status position → Left / Right / Above / Below**. The default is Below.

### Use your regular browser windows

Check **Enable web browser integration** during setup, or right-click the status and choose **AI connections → Web browser → Enable simple detection…**. A fresh install starts with this option off. Leaving it unchecked preserves an existing choice. This works with both browsers without an extension or Developer mode.

- Buddy detects new responses in the selected tab of each regular window. Switching tabs keeps a known task open. Buddy checks it again in the background when possible. If accessibility information is unavailable, the alert may wait until you return to that tab.
- After 30 minutes continuously hidden, tracking ends and Buddy marks the task as stopped. Closing a tab or window can also mark it as stopped. This does not cancel the request on the website.
- Windows UI Automation checks page addresses temporarily and looks for response stop buttons on the three sites above. Simple detection pauses the optional extension. Choose **Turn off simple detection** to stop monitoring regular windows.

### Follow multiple tabs in a dedicated window

1. Right-click the status, choose **Open web AI**, then select a service and browser such as **ChatGPT · Chrome** or **Claude · Edge**. This works independently of simple detection and needs no extension.
2. Sign in to the site yourself the first time. Buddy uses a separate profile for each browser and does not copy cookies or logins from your regular profile. Selecting the same browser again opens a new tab in its dedicated profile.
3. Buddy monitors supported background tabs in that window. Look for “(Buddy)” under **Status by AI**. **Closing the character or Codex leaves the browser open.** Close all dedicated windows for that browser to end tracking.

Buddy uses a local browser debugging pipe without opening a network debugging port. It temporarily checks tab addresses and reads button states on supported top-level pages. Buddy does not log or transmit conversations or browsing addresses externally. The browser itself may retain cookies, sign-in sessions and history. Keep the profile folders below private. They are excluded from `.buddy` exports.

Buddy infers activity from the response stop button appearing and disappearing. Errors and cancellations may look like completed replies. Site changes, sleeping or discarded tabs, minimized windows and browser policies may delay or prevent detection. Only supported browser installations allowed by policy appear in the menu. If the connection fails, close the dedicated windows and try again.

## 日本語

ZIP を展開し、`Codex_Buddy_Setup.exe` を実行します。キャラクターは `Open_Codex_Buddy.cmd` で再表示できます。ステータスを右クリックして **언어 / Language / 言語 → 日本語** または **ステータスの位置 → 左 / 右 / 上 / 下** を選びます。初期位置は下です。

### 普段使っているブラウザーで検出する

インストール時に **ウェブブラウザー連携** を選ぶか、ステータスを右クリックして **AI 連携 → ウェブブラウザー → かんたん連携をオンにする…** を選びます。初回はオフです。チェックを入れなければ既存の設定を維持します。Chrome と Edge の両方に適用され、拡張機能や開発者モードは不要です。

- 通常の各ウィンドウで選択中のタブから応答の開始を検出します。タブを切り替えても、検出済みのタスクはそのまま追跡します。非表示のタブを再確認しますが、アクセシビリティ情報を取得できない場合は、元のタブに戻るまで完了通知が遅れることがあります。
- 30 分間連続で非表示になると追跡を終了し、中断と表示します。タブやウィンドウを閉じた場合も中断と表示されることがあります。サイトへのリクエストは取り消しません。
- Windows UI オートメーションでページのアドレスを一時的に確認し、上記 3 サイトの応答停止ボタンを検出します。かんたん連携中は拡張機能の連携を一時停止します。通常のウィンドウでの検出は **かんたん連携をオフにする** で停止できます。

### 専用ウィンドウで複数のタブを確認する

1. ステータスを右クリックして **ウェブ AI を開く** を選び、**ChatGPT · Chrome** や **Claude · Edge** など、サービスとブラウザーの組み合わせを選びます。かんたん連携の有効化や拡張機能のインストールは不要です。
2. 初回は各サイトにご自身でログインしてください。ブラウザーごとに Buddy 専用のプロファイルを使用し、普段のプロファイルから Cookie やログイン情報をコピーしません。同じブラウザーを再度選ぶと、専用プロファイルに新しいタブが開きます。
3. 専用ウィンドウではバックグラウンドのタブも検出します。**AI 別のタスク状況** で「専用」の表示を確認できます。**キャラクターや Codex を終了しても専用ウィンドウは開いたままです。** 追跡を終了するには、そのブラウザーの専用ウィンドウをすべて閉じてください。

Buddy はローカルのデバッグパイプでブラウザーに接続します。ネットワークのデバッグポートは開きません。タブのアドレスを一時的に確認し、対象サイトの最上位ページでボタンの状態を読み取ります。会話や閲覧先のアドレスを記録したり外部に送信したりしません。ブラウザー自体は Cookie、ログイン情報、閲覧履歴を保存する場合があります。以下の専用プロファイルは非公開で管理してください。`.buddy` ファイルには含まれません。

応答停止ボタンの表示と消失から状態を推定します。エラーやキャンセルが完了と表示される場合があります。サイトの変更、タブのスリープや破棄、最小化、組織のポリシーにより検出が遅れたり、検出できなかったりすることがあります。メニューには、対応する場所にインストールされ、ポリシーで許可されたブラウザーだけが表示されます。接続に失敗した場合は専用ウィンドウを閉じてから再度開いてください。

### 전용 프로필 · Dedicated profiles · 専用プロファイル

```text
%LOCALAPPDATA%\Codex_Buddy\WebProfiles\Chrome
%LOCALAPPDATA%\Codex_Buddy\WebProfiles\Edge
```

---

## 고급 설정 · Optional extension for existing profiles · 拡張機能による連携

### 한국어

1. 기존 브라우저 프로필에서 백그라운드 탭도 감지하려면 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저**에서 간편 연동을 먼저 끄세요. 이 확장은 스토어에 등록되지 않은 실험 기능입니다.
2. 같은 메뉴의 **AI 연결 → 웹 브라우저 → Chrome · Edge 연결…**을 선택하고 로컬 등록을 승인합니다. 이미 등록한 경우 **확장 폴더 및 설치 안내…**로 폴더를 다시 엽니다.
3. 사용할 브라우저 주소창에 `chrome://extensions/` 또는 `edge://extensions/`를 입력합니다. 개발자 모드를 켜고 **압축해제된 확장 프로그램을 로드합니다**를 선택한 뒤 아래의 **Extension** 폴더를 지정합니다. 설치용 ZIP을 선택하면 안 됩니다.
4. 이미 열어 둔 채팅 탭을 새로고침합니다. 브라우저 도구 모음에서 확장을 열어 **이 PC에 연결됨**을 확인합니다. 확장 언어는 오른쪽 위에서 따로 선택합니다. 이 표시는 로컬 프로그램과의 통신 성공을 뜻합니다. 해당 사이트의 접근 권한과 실제 응답 감지는 별도로 확인하세요.

### English

1. To follow background tabs in your regular profile, first turn off simple detection under **AI connections → Web browser**. This experimental extension is loaded manually and has no store listing.
2. Select **AI connections → Web browser → Connect Chrome and Edge…** and confirm local registration. If already registered, choose **Extension folder and setup…**.
3. Open `chrome://extensions/` or `edge://extensions/`. Enable **Developer mode**, choose **Load unpacked**, then select the **Extension** directory below. Refresh any open chat tabs. The toolbar popup has its own language selector. **Connected to this PC** checks the local host only.
4. This experimental detector watches visible stop controls. Site changes, errors and background tabs may delay or misclassify completion. The extension sends the service name, a random task identifier and status to the local app. Chat text, titles and conversation URLs are not sent. To disconnect, use **Disconnect local host…**, then remove the extension from each browser.

### 日本語

1. 普段のプロファイルでバックグラウンドのタブも検出する場合は、**AI 連携 → ウェブブラウザー** でかんたん連携をオフにします。この試験用の拡張機能はストア未公開で、手動で読み込みます。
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
