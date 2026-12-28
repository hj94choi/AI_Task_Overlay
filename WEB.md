# 웹 채팅 연결 · Web setup · ウェブチャットの設定

**Codex Buddy 0.9.1** · **Extension 0.9.0** · Windows x64 · Chrome / Edge · [한국어](#한국어) · [English](#english) · [日本語](#日本語)

ChatGPT (`chatgpt.com`) · Gemini (`gemini.google.com`) · Claude (`claude.ai`)

## 한국어

평소 쓰는 브라우저에 **Codex Buddy 확장 프로그램**을 추가하면 다른 탭으로 이동해도 응답 상태를 확인할 수 있습니다. 기존 로그인 상태를 사용합니다. 확장은 스토어에 게시되지 않았고 브라우저에 자동 설치되지 않습니다. 사용할 브라우저와 프로필마다 한 번씩 직접 불러오세요.

### 처음 연결하기

1. Windows용 ZIP을 풀고 `Codex_Buddy_Setup.exe`를 실행합니다. **웹 브라우저 연동 (Chrome · Edge 확장 프로그램)**을 선택하면 현재 Windows 계정에 로컬 연결을 등록하고 확장 폴더를 준비한 뒤 설치 안내를 엽니다. 선택하지 않으면 기존 설정을 유지합니다.
2. **이미 앱을 설치했다면** 캐릭터의 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저 → 확장 프로그램 설치…**를 선택해 같은 안내를 엽니다. 캐릭터가 보이지 않으면 `Open_Codex_Buddy.cmd`로 다시 여세요.
3. 안내 창에서 **Chrome 주소 복사** 또는 **Edge 주소 복사**를 누릅니다. 평소 쓰는 해당 브라우저에서 **Ctrl+T → Ctrl+V → Enter**를 차례로 누르세요. 새 탭에 확장 관리 화면이 열립니다. 직접 입력할 주소는 Chrome의 경우 `chrome://extensions/`, Edge의 경우 `edge://extensions/`입니다.
4. **개발자 모드**를 켜고 안내 창의 **Codex Buddy 확장 폴더**를 브라우저의 확장 관리 화면으로 끌어 놓습니다. 권한을 묻는 경우 대상 사이트를 확인한 뒤 허용하세요.
5. 브라우저의 확장 메뉴에서 **Codex Buddy**를 열어 **이 PC에 연결됨**을 확인합니다. 설치 전에 열어 둔 채팅 탭은 **응답이 끝나고 초안을 저장한 뒤** 하나씩 새로고침하세요. Buddy가 탭을 자동으로 새로고침하지 않습니다.

**끌어 놓기가 안 될 때** 안내의 **경로 복사**를 누르세요. 확장 관리 화면에서 **압축해제된 확장 프로그램 로드** 또는 **Load unpacked**를 선택하세요. 폴더 선택 창의 주소창에 경로를 붙여 넣고 Enter를 누른 뒤 `Extension` 폴더를 선택합니다. 별도의 확장 ZIP은 검토용입니다. 브라우저에는 설치 안내에서 준비한 폴더를 지정하세요.

안내 창의 제목 표시줄을 끌거나 가장자리로 크기를 조절해 브라우저와 나란히 둘 수 있습니다. 안내 창을 닫아도 연결은 유지됩니다.

### 업데이트와 연결 확인

- **확장 0.9.0**은 앱 0.9.1에서도 그대로 씁니다. 앱만 갱신했다면 확장 팝업에서 **다시 확인**을 누르세요.
- **확장 0.6.0**은 앱에서 **확장 프로그램 설치…**를 다시 열면 같은 폴더에서 0.9.0으로 갱신됩니다. 응답이 끝나고 초안을 저장한 뒤 확장 관리 화면에서 Codex Buddy의 **새로고침** 버튼을 한 번 누르거나 브라우저를 다시 시작하세요. 확장 팝업에서 **다시 확인**을 누르고, 이전부터 열려 있던 채팅 탭도 새로고침합니다. 수정한 파일이나 모르는 파일이 있으면 덮어쓰지 않습니다. 기존 폴더를 백업하고 충돌 원인을 확인하세요.
- 안내 창의 **PC 준비 완료 · 브라우저 연결 대기 중**은 앱 쪽 준비를 뜻합니다. 안내 창에 **확장 연결 확인됨**이 뜨면 확장과 앱이 통신한 것입니다. 설치·업데이트 직후 자동으로 연결을 확인합니다. **앱 연결 필요**가 표시되면 설치 안내를 다시 열고 해당 브라우저의 확장 팝업에서 **다시 확인**을 누르세요. 두 브라우저를 모두 쓸 때는 각각 확인하세요.
- 연결됐지만 작업이 표시되지 않으면 해당 사이트에서 확장 실행이 허용됐는지 확인하세요. 절전 상태의 탭이나 사이트 변경으로 감지가 늦거나 누락될 수 있습니다. 회사나 학교에서 개발자 모드나 로컬 연결을 제한하는 경우에는 조직 정책을 따르세요.
- 앱 언어는 상태 표시 우클릭 → **언어 / Language / 言語**에서, 확장 언어는 팝업에서 따로 바꿀 수 있습니다.

### 간편 연동과 해제

기존 **간편 연동**은 확장 준비 중에도 계속 작동합니다. 확장의 첫 연결 확인이나 유효한 작업 신호가 도착하면 중복 집계를 막기 위해 자동으로 꺼집니다. 이 전환은 현재 Windows 계정에 적용되므로 다른 브라우저에서도 감지하려면 그곳에도 확장을 불러오세요.

확장을 사용하지 않으려면 **AI 연결 → 웹 브라우저 → 간편 연동 켜기…**를 선택합니다. 이 동안 확장 연결은 일시 중지됩니다. Windows 접근성 기능으로 각 창에서 선택한 탭의 주소를 잠시 확인하고 지원 사이트의 응답 중지 버튼을 찾습니다. 탭을 바꿔도 추적을 이어 가지만 원래 탭으로 돌아올 때까지 완료 표시가 늦어질 수 있습니다. 30분 동안 계속 숨겨진 작업은 추적을 끝내고 중단으로 표시합니다.

웹 감지를 모두 끄려면 같은 메뉴에서 **간편 연동 끄기**와 **로컬 연결 해제…** 중 표시된 항목을 각각 실행한 뒤 각 브라우저에서 확장을 삭제합니다. 앱 0.9.0부터는 이전 버전이 만든 별도 브라우저 프로필을 열거나 삭제하지 않습니다. 아래의 이전 데이터 폴더에는 로그인 정보가 남아 있을 수 있으니 공유하지 마세요.

### 감지 범위와 개인정보

지원 사이트의 일반 채팅 탭에서 응답 중지 버튼이 나타나고 사라지는 변화를 보고 시작과 완료를 추정합니다. 탭마다 작업을 따로 셉니다. 중지 버튼을 직접 누르거나 대화를 떠나면 중단으로 표시할 수 있습니다. 사이트에서 발생한 오류가 완료로 보일 수도 있습니다. Buddy에서 추적을 끝내도 서버에 보낸 요청은 취소되지 않습니다.

브라우저에 세 사이트의 데이터를 읽고 변경할 수 있다는 권한 안내가 표시될 수 있습니다. 확장은 최상위 페이지에서 버튼을 확인하고 서비스명, 임의의 작업 ID, 상태만 이 PC의 앱으로 보냅니다. 대화, 입력 내용, 제목, 대화 주소, 쿠키는 전송하지 않습니다. 확장의 언어 선택은 브라우저에 저장합니다.

## English

Add **Codex Buddy** to your usual browser to follow replies across tabs with your current sign-in. The extension is unpublished. Load it yourself once in each browser profile you use. Setup leaves existing browser profiles and login data in place.

### Connect for the first time

1. Extract the Windows ZIP and run `Codex_Buddy_Setup.exe`. Check **Browser integration (Chrome or Edge extension)** to register the local connection for this Windows account, prepare the extension folder and open the guide. Leaving it unchecked keeps your current settings.
2. **Already installed the app?** Right-click the character’s status panel and choose **AI connections → Web browser → Set up extension…** to open the same guide. Use `Open_Codex_Buddy.cmd` if the character is hidden.
3. Choose **Copy Chrome URL** or **Copy Edge URL** in the guide. In the matching browser, press **Ctrl+T → Ctrl+V → Enter** to open the extensions page in a new tab. You can also type `chrome://extensions/` in Chrome or `edge://extensions/` in Edge.
4. Turn on **Developer mode** and drag **Codex Buddy extension folder** from the guide onto the extensions page. Review any permission prompt for the three sites before allowing access.
5. Open **Codex Buddy** from the browser’s extensions menu and look for **Connected to this PC**. For chat tabs open before setup, **wait for replies to finish and save your drafts** before refreshing each tab. Buddy leaves open tabs alone.

**If dragging doesn’t work**, choose **Copy path** in the guide, then **Load unpacked** on the extensions page. Paste the path into the folder picker’s address bar, press Enter and select the `Extension` folder. Use the folder prepared by the app. The separate extension ZIP is for review only.

Drag the guide’s title bar or resize it from the edges to put it beside your browser. Closing the guide keeps the connection active.

### Update or check the connection

- **Extension 0.9.0** stays the same in Buddy 0.9.1. If you updated only the desktop app, select **Check again** in the popup.
- **Extension 0.6.0** users can open **Set up extension…** again. Buddy updates unmodified 0.6.0 files in place to 0.9.0. Once replies have finished and drafts are saved, click **Reload** once on the Codex Buddy card on the extensions page or restart your browser. Open the popup, select **Check again** and refresh your existing chat tabs. Buddy preserves modified or unfamiliar files. Back up the folder and check for conflicts if the update stops.
- In the guide, **Desktop ready · Waiting for the extension** means the app is ready. **Extension connected** confirms that an extension reached the app. The extension checks automatically on installation or update. If it says **Connect the desktop app**, reopen the setup guide and click **Check again** in the extension popup. Check each browser separately.
- If replies don’t appear, check the extension’s site access. Sleeping tabs and site changes can delay or prevent detection. Follow your organization’s policies if Developer mode or local connections are restricted.
- Right-click the status panel to choose **언어 / Language / 言語 → English**. The extension popup has a separate language selector.

### Simple detection and removal

If you already use **simple detection**, it stays on while you set up the extension. The first successful extension check or valid task signal turns it off for your Windows account to avoid counting a reply twice. Load the extension in each browser you want to keep using.

To use Buddy without an extension, select **AI connections → Web browser → Enable simple detection…**. This pauses the extension. Windows accessibility temporarily checks the selected tab’s address in each window and looks for a stop button on supported sites. Switching tabs keeps known work open. Completion may take until you return to the tab. After 30 minutes continuously hidden, Buddy stops tracking the task and marks it as stopped.

To switch off all web detection, choose **Turn off simple detection** and **Disconnect local host…** where available, then remove the extension from each browser. Since version 0.9.0, the desktop app leaves old separate browser profiles unopened and untouched. Keep the legacy data folder below private because it may contain sign-in data.

### Scope and privacy

Buddy tracks replies separately in regular tabs. It estimates progress from the response stop button appearing and disappearing. Stopping a reply or leaving the conversation may register as stopped. Errors may look like completed replies. Ending tracking does not cancel a request on the site.

The browser may ask for permission to read and change data on the three sites. The extension checks buttons on top-level pages. It sends the service name, a random task ID and status to the local app. Chats, drafts, titles, conversation URLs and cookies stay out of these messages. The browser stores your extension language choice.

## 日本語

普段使っているブラウザーに **Codex Buddy** を追加すると、ログインしたまま複数のタブで応答状況を確認できます。拡張機能はストア未公開です。自動ではインストールされないため、利用するブラウザーのプロファイルごとに一度読み込んでください。

### 初めて接続する

1. Windows 用 ZIP を展開し、`Codex_Buddy_Setup.exe` を実行します。**ウェブブラウザー連携（Chrome・Edge 拡張機能）** を選ぶと、現在の Windows ユーザーにローカル接続を登録し、拡張機能のフォルダーを準備して設定ガイドを開きます。チェックを入れなければ現在の設定を維持します。
2. **アプリをインストール済みの場合**は、キャラクターのステータスを右クリックし、**AI 連携 → ウェブブラウザー → 拡張機能を設定…** から同じガイドを開きます。キャラクターが表示されていないときは `Open_Codex_Buddy.cmd` を実行してください。
3. ガイドで **Chrome の URL をコピー** または **Edge の URL をコピー** を押します。該当するブラウザーで **Ctrl+T → Ctrl+V → Enter** の順に押すと、新しいタブに拡張機能の管理画面が開きます。Chrome では `chrome://extensions/`、Edge では `edge://extensions/` と直接入力することもできます。
4. **デベロッパー モード**をオンにして、ガイドの **Codex Buddy 拡張機能フォルダー** を管理画面にドラッグ＆ドロップします。権限を求められた場合は、対象の 3 サイトを確認して許可してください。
5. ブラウザーの拡張機能メニューから **Codex Buddy** を開き、**この PC に接続済み** と表示されることを確認します。インストール前から開いていたチャットは、**応答が終わって下書きを保存してから**、タブごとに再読み込みしてください。自動では再読み込みされません。

**ドラッグできない場合**は、ガイドの **パスをコピー** を押し、管理画面で **パッケージ化されていない拡張機能を読み込む** または **Load unpacked** を選びます。フォルダー選択画面のアドレスバーにパスを貼り付け、Enter キーを押して `Extension` フォルダーを選択してください。別途用意された拡張機能の ZIP はレビュー用です。

ガイドのタイトルバーをドラッグしたり、ウィンドウの端でサイズを調整したりして、ブラウザーと並べて表示できます。ガイドを閉じても接続は維持されます。

### 更新と接続確認

- **拡張機能 0.9.0** はアプリ 0.9.1 でもそのまま使えます。アプリだけを更新した場合は、拡張機能のポップアップで **再確認** を押してください。
- **拡張機能 0.6.0** を使っている場合は、アプリから **拡張機能を設定…** をもう一度開きます。変更されていないファイルは同じフォルダーで 0.9.0 に更新されます。応答が終わり下書きを保存したら、拡張機能の管理画面で Codex Buddy の **再読み込み** を一度押すか、ブラウザーを再起動します。拡張機能のポップアップで **再確認** を押して、以前から開いていたチャットも再読み込みしてください。変更されたファイルや不明なファイルは上書きされません。更新が止まった場合はフォルダーをバックアップして内容を確認してください。
- ガイドの **PC の準備完了 · 拡張機能の接続待ち** はアプリ側の準備ができたことを示します。**拡張機能の接続を確認しました** と表示されると、拡張機能とアプリの通信が確認できています。インストールや更新の直後に自動で接続を確認します。**アプリへの接続が必要です** と表示されたら、設定ガイドを開き直し、拡張機能のポップアップで **再確認** を押します。ブラウザーごとに確認してください。
- 接続後も応答状況が表示されない場合は、対象サイトへのアクセスが許可されているか確認してください。タブのスリープやサイトの変更により、検出が遅れたり通知が届かなかったりすることがあります。開発者モードやローカル接続が制限されている場合は、組織のポリシーに従ってください。
- アプリの言語はステータスを右クリックして **언어 / Language / 言語 → 日本語** から、拡張機能の言語はポップアップから変更できます。

### かんたん連携と解除

すでに **かんたん連携** を使っている場合、拡張機能の設定中も検出を続けます。拡張機能の接続確認に成功するか、最初の有効なタスク通知を受け取ると、重複を防ぐため現在の Windows ユーザーのかんたん連携が自動的にオフになります。引き続き使用するブラウザーすべてに拡張機能を読み込んでください。

拡張機能を使わない場合は **AI 連携 → ウェブブラウザー → かんたん連携をオンにする…** を選びます。その間、拡張機能の連携は一時停止します。Windows のアクセシビリティ機能で各ウィンドウの選択中のタブのアドレスを一時的に確認し、対象サイトの応答停止ボタンを検出します。タブを切り替えても追跡を続けますが、元のタブに戻るまで完了通知が遅れることがあります。30 分間連続で非表示になると追跡を終了して中断と表示します。

すべてのウェブ連携を解除するには、同じメニューに **かんたん連携をオフにする** と **ローカル接続を解除…** があれば選び、各ブラウザーから拡張機能を削除します。アプリ 0.9.0 以降は旧版が作成した別のプロファイルを開いたり削除したりしません。ログイン情報が残っている可能性があるため、下記の旧版のデータフォルダーは共有しないでください。

### 検出範囲とプライバシー

通常のタブごとに応答停止ボタンの表示と消失から進行状況を推定します。応答を止めたり会話から離れたりすると中断と表示される場合があります。エラーでも完了と表示されることがあります。追跡を終了してもサイトへのリクエストは取り消されません。

ブラウザーから 3 サイトのデータの読み取りと変更を許可するよう求められることがあります。拡張機能は最上位ページのボタンを確認し、サービス名、ランダムなタスク ID、状態だけをこの PC のアプリに送ります。会話、入力内容、タイトル、会話の URL、Cookie は送信しません。拡張機能の言語設定はブラウザーに保存します。

## 경로와 참고 자료 · Paths and references · パスと参考資料

| 항목 · Item · 項目 | 값 · Value · 値 |
| --- | --- |
| 확장 폴더 · Extension folder · 拡張機能フォルダー | `%LOCALAPPDATA%\Codex_Buddy\Browser\Extension` |
| 이전 데이터 · Legacy data · 旧版のデータ | `%LOCALAPPDATA%\Codex_Buddy\WebProfiles` |
| 확장 ID · Extension ID · 拡張機能 ID | `gdgbjnlanjoaakemigmlkjdilcmnepjj` |
| 로컬 연결 · Native host · ローカル接続 | `com.codex_buddy.web` |

- [Chrome · Load unpacked](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world) · [Edge · Load unpacked](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading)
- [Chrome · Native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) · [Edge · Native messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging)
