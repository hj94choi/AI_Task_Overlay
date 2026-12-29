# Browser setup

**AI Task Overlay 0.12.0** · **Extension 0.12.0** · Windows x64 · [English](#english) · [한국어](#한국어) · [日本語](#日本語) · [Getting started](README.md#get-started)

ChatGPT (`chatgpt.com`) · Gemini (`gemini.google.com`) · Claude (`claude.ai`)

## English

### Open sites with the AI controller

You can open sites without the extension. To follow replies in background tabs, connect the extension in the Chrome or Edge profile you use for each site.

1. Right-click the status panel or the AI Task Overlay icon in the Windows notification area and choose **AI controller…**. You can also open it from the extension setup guide or run `Codex_Buddy.exe --controller` in the installation folder.
2. In the row for a site, choose **Default** (the Windows default browser), **Chrome** or **Edge** and select **Sign in / Open**. Sign in and chat on the official site. Your browser and the site determine whether you stay signed in.
3. Under **Open together**, check the sites you want and choose **Open selected sites**. Each site opens in its assigned browser.

The button for the last site you selected is highlighted. AI Task Overlay automatically saves that choice, the browser for each site and the group selection in `controller.json` on this PC. AI Task Overlay does not check your account or subscription or call the services’ APIs. The `.buddy` file excludes controller settings and sign-in data.

You can also open any of the three sites from the **extension popup**. It uses the browser profile that opened the popup.

### Choose a language and theme

The **AI controller** and **extension popup** each have their own language and theme selectors. Korean, English and Japanese each support **System**, **Dark** and **White**. The default, **System**, follows changes between light and dark mode. Choose **Dark** or **White** to keep a fixed theme.

- The **desktop app** shares its language across the status panel, menus, controller and setup guide. The theme applies to the controller and guide. The app saves the language in `language.txt` and the theme in `appearance.txt`. Changing site choices in `controller.json` leaves both intact.
- The **popup** remembers its language, theme and last site in the current browser profile. Changes leave the app and other profiles untouched. The `.buddy` file excludes language and theme choices for both the app and popup.

### Connect the extension for background replies

The extension comes with the Windows app. Load it yourself once in each Chrome or Edge profile you use.

1. Extract the Windows ZIP and run `AI_Task_Overlay_Setup.exe`. Check **Browser integration (Chrome or Edge extension)** to register the local connection for this Windows account, prepare the extension folder and open the guide. Leaving it unchecked keeps your current settings.
2. **Already installed the app?** Right-click the character’s status panel and choose **AI connections → Web browser → Set up extension…** to open the same guide. Use `Open_AI_Task_Overlay.cmd` if the character is hidden.
3. Choose **Copy Chrome URL** or **Copy Edge URL** in the guide. In the matching browser, press **Ctrl+T → Ctrl+V → Enter** to open the extensions page in a new tab. You can also type `chrome://extensions/` in Chrome or `edge://extensions/` in Edge.
4. Turn on **Developer mode** and drag **AI Task Overlay extension folder** from the guide onto the extensions page. Review any permission prompt for the three sites before allowing access.
5. Open **AI Task Overlay** from the browser’s extensions menu and look for **Connected to this PC**. For chat tabs open before setup, **wait for replies to finish and save your drafts** before refreshing each tab. AI Task Overlay leaves open tabs alone.

**If dragging doesn’t work**, choose **Copy path** in the guide, then **Load unpacked** on the extensions page. Paste the path into the folder picker’s address bar, press Enter and select the `Extension` folder. Use the folder prepared by the app. The separate extension ZIP is for review only.

Drag the guide’s title bar or resize it from the edges to put it beside your browser. Closing the guide keeps the connection active.

### Update or check the connection

- If you use **extension 0.6.0, 0.9.0, 0.10.0, 0.10.1, 0.10.2 or 0.11.0**, open **Set up extension…** in AI Task Overlay 0.12.0. AI Task Overlay updates an unmodified extension in place to 0.12.0. It preserves modified or unfamiliar files. Back up the folder and check for conflicts if the update stops.
- Wait for replies to finish and save your drafts. On the extensions page, click **Reload** once for the existing extension or restart your browser. The old name, Task Pori, may appear until you reload. Check that the version reads 0.12.0, select **Check again** in the popup and refresh existing chat tabs.
- In the guide, **Desktop ready · Waiting for the extension** means the app is ready. **Extension connected** confirms that an extension reached the app. The extension checks automatically on installation or update. If it says **Connect the desktop app**, reopen the setup guide and click **Check again** in the extension popup. Check each browser separately.
- If replies don’t appear, check the extension’s site access. Sleeping tabs and site changes can delay or prevent detection. Follow your organization’s policies if Developer mode or local connections are restricted.

### Simple detection and removal

If you already use **simple detection**, it stays on while you set up the extension. The first successful extension check or valid task signal turns it off for your Windows account to avoid counting a reply twice. Load the extension in each browser you want to keep using.

To use AI Task Overlay without an extension, select **AI connections → Web browser → Enable simple detection…**. This pauses the extension. Windows accessibility temporarily checks the selected tab’s address in each window and looks for a stop button on supported sites. Switching tabs keeps known work open. Completion may take until you return to the tab. After 30 minutes continuously hidden, AI Task Overlay stops tracking the task and marks it as stopped.

To switch off all web detection, choose **Turn off simple detection** and **Disconnect local host…** where available, then remove the extension from each browser. Since version 0.9.0, the desktop app leaves old separate browser profiles unopened and untouched. Keep the legacy data folder below private because it may contain sign-in data.

### Scope and privacy

AI Task Overlay tracks replies separately in regular tabs. It estimates progress from the response stop button appearing and disappearing. Stopping a reply or leaving the conversation may register as stopped. Errors may look like completed replies. Ending tracking does not cancel a request on the site.

The browser may ask for permission to read and change data on the three sites. The extension checks buttons on top-level pages. It sends the service name, a random task ID and status to the local app. Chats, drafts, titles, conversation URLs and cookies stay out of these messages.

## 한국어

[설치하기](README.md#설치하기) · [English](#english) · [日本語](#日本語)

### AI 컨트롤러로 사이트 열기

사이트를 여는 데 확장은 필요하지 않습니다. 다른 탭을 보고 있을 때도 응답 상태를 받으려면 해당 Chrome 또는 Edge 프로필에 확장을 연결하세요.

1. 상태 표시나 Windows 알림 영역의 AI Task Overlay 아이콘을 우클릭하고 **AI 컨트롤러…**를 선택합니다. 확장 설치 안내 창이나 설치 폴더의 `Codex_Buddy.exe --controller`로도 열 수 있습니다.
2. 원하는 사이트의 행에서 **기본 브라우저**(Windows 기본 브라우저), **Chrome**, **Edge** 중 하나를 고르고 **로그인 / 열기**를 누릅니다. 로그인과 대화는 공식 사이트에서 진행합니다. 로그인 유지 여부는 브라우저와 사이트 설정에 따릅니다.
3. **함께 열 사이트**에서 원하는 사이트에 체크하고 **선택한 사이트 모두 열기**를 누르세요. 각 사이트는 지정한 브라우저에서 열립니다.

마지막으로 선택한 사이트의 버튼이 강조됩니다. 사이트 선택, 사이트별 브라우저, 함께 열 목록은 이 PC의 `controller.json`에 자동 저장됩니다. AI Task Overlay는 계정이나 구독 상태를 조회하거나 각 서비스의 API를 호출하지 않습니다. `.buddy` 파일에는 컨트롤러 설정이나 로그인 정보가 포함되지 않습니다.

**확장 팝업**에서도 세 사이트를 열 수 있습니다. 이때는 팝업을 연 브라우저 프로필을 사용합니다.

### 언어와 테마 바꾸기

**AI 컨트롤러**와 **확장 팝업**에 각각 언어와 테마 선택란이 있습니다. 한국어, English, 日本語 중 어느 언어에서든 **시스템**, **다크**, **화이트**를 선택할 수 있습니다. 기본값인 **시스템**은 밝은 모드와 어두운 모드 전환을 따라갑니다. **다크**와 **화이트**는 선택한 테마를 유지합니다.

- **앱**에서 고른 언어는 캐릭터 상태 표시와 메뉴, AI 컨트롤러, 확장 설치 안내 창에 적용됩니다. 테마는 컨트롤러와 안내 창에 적용됩니다. 언어는 `language.txt`, 테마는 `appearance.txt`에 저장되며 `controller.json`의 사이트 설정을 바꿔도 유지됩니다.
- **팝업**에서 고른 언어와 테마, 마지막 사이트는 현재 브라우저 프로필에 저장됩니다. 앱과 다른 프로필의 선택은 그대로 유지됩니다. 앱과 팝업의 언어·테마는 `.buddy` 파일로 옮기지 않습니다.

### 백그라운드 응답 감지 연결하기

확장은 스토어에 게시되지 않았습니다. 사용할 Chrome 또는 Edge 프로필마다 한 번씩 직접 불러오세요.

1. Windows용 ZIP을 풀고 `AI_Task_Overlay_Setup.exe`를 실행합니다. **웹 브라우저 연동 (Chrome · Edge 확장 프로그램)**을 선택하면 현재 Windows 계정에 로컬 연결을 등록하고 확장 폴더를 준비한 뒤 설치 안내를 엽니다. 선택하지 않으면 기존 설정을 유지합니다.
2. **이미 앱을 설치했다면** 캐릭터의 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저 → 확장 프로그램 설치…**를 선택해 같은 안내를 엽니다. 캐릭터가 보이지 않으면 `Open_AI_Task_Overlay.cmd`로 다시 여세요.
3. 안내 창에서 **Chrome 주소 복사** 또는 **Edge 주소 복사**를 누릅니다. 평소 쓰는 해당 브라우저에서 **Ctrl+T → Ctrl+V → Enter**를 차례로 누르세요. 새 탭에 확장 관리 화면이 열립니다. 직접 입력할 주소는 Chrome의 경우 `chrome://extensions/`, Edge의 경우 `edge://extensions/`입니다.
4. **개발자 모드**를 켜고 안내 창의 **AI Task Overlay 확장 폴더**를 브라우저의 확장 관리 화면으로 끌어 놓습니다. 권한을 묻는 경우 대상 사이트를 확인한 뒤 허용하세요.
5. 브라우저의 확장 메뉴에서 **AI Task Overlay**를 열어 **이 PC에 연결됨**을 확인합니다. 설치 전에 열어 둔 채팅 탭은 **응답이 끝나고 초안을 저장한 뒤** 하나씩 새로고침하세요. AI Task Overlay가 탭을 자동으로 새로고침하지 않습니다.

**끌어 놓기가 안 될 때** 안내의 **경로 복사**를 누르세요. 확장 관리 화면에서 **압축해제된 확장 프로그램 로드** 또는 **Load unpacked**를 선택하세요. 폴더 선택 창의 주소창에 경로를 붙여 넣고 Enter를 누른 뒤 `Extension` 폴더를 선택합니다. 별도의 확장 ZIP은 검토용입니다. 브라우저에는 설치 안내에서 준비한 폴더를 지정하세요.

안내 창의 제목 표시줄을 끌거나 가장자리로 크기를 조절해 브라우저와 나란히 둘 수 있습니다. 안내 창을 닫아도 연결은 유지됩니다.

### 업데이트와 연결 확인

- **확장 0.6.0, 0.9.0, 0.10.0, 0.10.1, 0.10.2 또는 0.11.0**을 사용 중이면 앱 0.12.0에서 **확장 프로그램 설치…**를 다시 엽니다. 원본 그대로인 확장은 같은 폴더에서 0.12.0으로 갱신됩니다. 수정한 파일이나 모르는 파일이 있으면 덮어쓰지 않습니다. 갱신이 멈추면 기존 폴더를 백업하고 충돌 원인을 확인하세요.
- 응답이 끝나고 초안을 저장한 뒤 확장 관리 화면에서 기존 확장의 **새로고침** 버튼을 한 번 누르거나 브라우저를 다시 시작하세요. 새로고침 전까지는 이전 이름인 Task Pori로 표시될 수 있습니다. 버전이 0.12.0인지 확인하고 확장 팝업에서 **다시 확인**을 누릅니다. 이전부터 열려 있던 채팅 탭도 새로고침합니다.
- 안내 창의 **PC 준비 완료 · 브라우저 연결 대기 중**은 앱 쪽 준비를 뜻합니다. 안내 창에 **확장 연결 확인됨**이 뜨면 확장과 앱이 통신한 것입니다. 설치·업데이트 직후 자동으로 연결을 확인합니다. **앱 연결 필요**가 표시되면 설치 안내를 다시 열고 해당 브라우저의 확장 팝업에서 **다시 확인**을 누르세요. 두 브라우저를 모두 쓸 때는 각각 확인하세요.
- 연결됐지만 작업이 표시되지 않으면 해당 사이트에서 확장 실행이 허용됐는지 확인하세요. 절전 상태의 탭이나 사이트 변경으로 감지가 늦거나 누락될 수 있습니다. 회사나 학교에서 개발자 모드나 로컬 연결을 제한하는 경우에는 조직 정책을 따르세요.

### 간편 연동과 해제

기존 **간편 연동**은 확장 준비 중에도 계속 작동합니다. 확장의 첫 연결 확인이나 유효한 작업 신호가 도착하면 중복 집계를 막기 위해 자동으로 꺼집니다. 이 전환은 현재 Windows 계정에 적용되므로 다른 브라우저에서도 감지하려면 그곳에도 확장을 불러오세요.

확장을 사용하지 않으려면 **AI 연결 → 웹 브라우저 → 간편 연동 켜기…**를 선택합니다. 이 동안 확장 연결은 일시 중지됩니다. Windows 접근성 기능으로 각 창에서 선택한 탭의 주소를 잠시 확인하고 지원 사이트의 응답 중지 버튼을 찾습니다. 탭을 바꿔도 추적을 이어 가지만 원래 탭으로 돌아올 때까지 완료 표시가 늦어질 수 있습니다. 30분 동안 계속 숨겨진 작업은 추적을 끝내고 중단으로 표시합니다.

웹 감지를 모두 끄려면 같은 메뉴에서 **간편 연동 끄기**와 **로컬 연결 해제…** 중 표시된 항목을 각각 실행한 뒤 각 브라우저에서 확장을 삭제합니다. 앱 0.9.0부터는 이전 버전이 만든 별도 브라우저 프로필을 열거나 삭제하지 않습니다. 아래의 이전 데이터 폴더에는 로그인 정보가 남아 있을 수 있으니 공유하지 마세요.

### 감지 범위와 개인정보

지원 사이트의 일반 채팅 탭에서 응답 중지 버튼이 나타나고 사라지는 변화를 보고 시작과 완료를 추정합니다. 탭마다 작업을 따로 셉니다. 중지 버튼을 직접 누르거나 대화를 떠나면 중단으로 표시할 수 있습니다. 사이트에서 발생한 오류가 완료로 보일 수도 있습니다. AI Task Overlay에서 추적을 끝내도 서버에 보낸 요청은 취소되지 않습니다.

브라우저에 세 사이트의 데이터를 읽고 변경할 수 있다는 권한 안내가 표시될 수 있습니다. 확장은 최상위 페이지에서 버튼을 확인하고 서비스명, 임의의 작업 ID, 상태만 이 PC의 앱으로 보냅니다. 대화, 입력 내용, 제목, 대화 주소, 쿠키는 전송하지 않습니다.

## 日本語

[インストール](README.md#日本語) · [English](#english) · [한국어](#한국어)

### AI コントローラーでサイトを開く

サイトを開くのに拡張機能は不要です。別のタブを見ている間も応答状況を確認するには、そのサイトで使う Chrome または Edge のプロファイルに拡張機能を接続してください。

1. ステータス表示または Windows の通知領域にある AI Task Overlay アイコンを右クリックし、**AI コントローラー…** を選びます。拡張機能の設定ガイドから開くか、インストール先のフォルダーで `Codex_Buddy.exe --controller` を実行することもできます。
2. サイトの行で **既定**（Windows の既定のブラウザー）、**Chrome**、**Edge** のいずれかを選び、**ログイン / 開く** を押します。ログインとチャットは公式サイトで行います。ログイン状態が維持されるかどうかはブラウザーとサイトの設定によります。
3. **まとめて開くサイト** で各サイトにチェックを入れ、**選択したサイトを開く** を押します。サイトごとに指定したブラウザーで開きます。

最後に選んだサイトのボタンが強調表示されます。選んだサイト、サイトごとのブラウザー、まとめて開くサイトは、この PC の `controller.json` に自動保存されます。AI Task Overlay はアカウントや契約状況の照会、各サービスの API 呼び出しを行いません。`.buddy` ファイルにはコントローラーの設定やログイン情報は含まれません。

**拡張機能のポップアップ**からも 3 つのサイトを開けます。その場合はポップアップを開いたブラウザーのプロファイルを使います。

### 言語とテーマを選ぶ

**AI コントローラー**と**拡張機能のポップアップ**には、それぞれ言語とテーマの選択欄があります。韓国語、英語、日本語のどの言語でも **システム**、**ダーク**、**ホワイト** を選べます。既定の **システム** はライトモードとダークモードの切り替えに応じて変わります。テーマを固定するには **ダーク** または **ホワイト** を選びます。

- **アプリ**の言語はステータス表示、メニュー、コントローラー、設定ガイドで共通です。テーマはコントローラーと設定ガイドに適用されます。言語は `language.txt`、テーマは `appearance.txt` に保存され、`controller.json` のサイト設定を変更しても維持されます。
- **ポップアップ**の言語、テーマ、最後に選んだサイトは現在のブラウザーのプロファイルに保存されます。アプリやほかのプロファイルの設定は変わりません。アプリとポップアップの言語やテーマは `.buddy` ファイルに含まれません。

### バックグラウンドの応答を検出する

拡張機能はストア未公開です。利用する Chrome または Edge のプロファイルごとに一度読み込んでください。

1. Windows 用 ZIP を展開し、`AI_Task_Overlay_Setup.exe` を実行します。**ウェブブラウザー連携（Chrome・Edge 拡張機能）** を選ぶと、現在の Windows ユーザーにローカル接続を登録し、拡張機能のフォルダーを準備して設定ガイドを開きます。チェックを入れなければ現在の設定を維持します。
2. **アプリをインストール済みの場合**は、キャラクターのステータスを右クリックし、**AI 連携 → ウェブブラウザー → 拡張機能を設定…** から同じガイドを開きます。キャラクターが表示されていないときは `Open_AI_Task_Overlay.cmd` を実行してください。
3. ガイドで **Chrome の URL をコピー** または **Edge の URL をコピー** を押します。該当するブラウザーで **Ctrl+T → Ctrl+V → Enter** の順に押すと、新しいタブに拡張機能の管理画面が開きます。Chrome では `chrome://extensions/`、Edge では `edge://extensions/` と直接入力することもできます。
4. **デベロッパー モード**をオンにして、ガイドの **AI Task Overlay 拡張機能フォルダー** を管理画面にドラッグ＆ドロップします。権限を求められた場合は、対象の 3 サイトを確認して許可してください。
5. ブラウザーの拡張機能メニューから **AI Task Overlay** を開き、**この PC に接続済み** と表示されることを確認します。インストール前から開いていたチャットは、**応答が終わって下書きを保存してから**、タブごとに再読み込みしてください。自動では再読み込みされません。

**ドラッグできない場合**は、ガイドの **パスをコピー** を押し、管理画面で **パッケージ化されていない拡張機能を読み込む** または **Load unpacked** を選びます。フォルダー選択画面のアドレスバーにパスを貼り付け、Enter キーを押して `Extension` フォルダーを選択してください。別途用意された拡張機能の ZIP はレビュー用です。

ガイドのタイトルバーをドラッグしたり、ウィンドウの端でサイズを調整したりして、ブラウザーと並べて表示できます。ガイドを閉じても接続は維持されます。

### 更新と接続確認

- **拡張機能 0.6.0、0.9.0、0.10.0、0.10.1、0.10.2、0.11.0 のいずれか** を使っている場合は、アプリ 0.12.0 で **拡張機能を設定…** をもう一度開きます。変更されていない拡張機能は同じフォルダーで 0.12.0 に更新されます。変更されたファイルや不明なファイルは上書きされません。更新が止まった場合はフォルダーをバックアップして内容を確認してください。
- 応答が終わり下書きを保存したら、拡張機能の管理画面で既存の拡張機能の **再読み込み** を一度押すか、ブラウザーを再起動します。再読み込みするまでは旧名の Task Pori と表示される場合があります。バージョンが 0.12.0 であることを確認し、ポップアップで **再確認** を押して、以前から開いていたチャットも再読み込みしてください。
- ガイドの **PC の準備完了 · 拡張機能の接続待ち** はアプリ側の準備ができたことを示します。**拡張機能の接続を確認しました** と表示されると、拡張機能とアプリの通信が確認できています。インストールや更新の直後に自動で接続を確認します。**アプリへの接続が必要です** と表示されたら、設定ガイドを開き直し、拡張機能のポップアップで **再確認** を押します。ブラウザーごとに確認してください。
- 接続後も応答状況が表示されない場合は、対象サイトへのアクセスが許可されているか確認してください。タブのスリープやサイトの変更により、検出が遅れたり通知が届かなかったりすることがあります。開発者モードやローカル接続が制限されている場合は、組織のポリシーに従ってください。

### かんたん連携と解除

すでに **かんたん連携** を使っている場合、拡張機能の設定中も検出を続けます。拡張機能の接続確認に成功するか、最初の有効なタスク通知を受け取ると、重複を防ぐため現在の Windows ユーザーのかんたん連携が自動的にオフになります。引き続き使用するブラウザーすべてに拡張機能を読み込んでください。

拡張機能を使わない場合は **AI 連携 → ウェブブラウザー → かんたん連携をオンにする…** を選びます。その間、拡張機能の連携は一時停止します。Windows のアクセシビリティ機能で各ウィンドウの選択中のタブのアドレスを一時的に確認し、対象サイトの応答停止ボタンを検出します。タブを切り替えても追跡を続けますが、元のタブに戻るまで完了通知が遅れることがあります。30 分間連続で非表示になると追跡を終了して中断と表示します。

すべてのウェブ連携を解除するには、同じメニューに **かんたん連携をオフにする** と **ローカル接続を解除…** があれば選び、各ブラウザーから拡張機能を削除します。アプリ 0.9.0 以降は旧版が作成した別のプロファイルを開いたり削除したりしません。ログイン情報が残っている可能性があるため、下記の旧版のデータフォルダーは共有しないでください。

### 検出範囲とプライバシー

通常のタブごとに応答停止ボタンの表示と消失から進行状況を推定します。応答を止めたり会話から離れたりすると中断と表示される場合があります。エラーでも完了と表示されることがあります。追跡を終了してもサイトへのリクエストは取り消されません。

ブラウザーから 3 サイトのデータの読み取りと変更を許可するよう求められることがあります。拡張機能は最上位ページのボタンを確認し、サービス名、ランダムなタスク ID、状態だけをこの PC のアプリに送ります。会話、入力内容、タイトル、会話の URL、Cookie は送信しません。

## Paths and references · 경로와 참고 자료 · パスと参考資料

| Item · 항목 · 項目 | Value · 값 · 値 |
| --- | --- |
| Controller settings · 컨트롤러 설정 · コントローラー設定 | `%LOCALAPPDATA%\Codex_Buddy\controller.json` |
| App language · 앱 언어 · アプリの言語 | `%LOCALAPPDATA%\Codex_Buddy\language.txt` |
| App theme · 앱 테마 · アプリのテーマ | `%LOCALAPPDATA%\Codex_Buddy\appearance.txt` |
| Extension folder · 확장 폴더 · 拡張機能フォルダー | `%LOCALAPPDATA%\Codex_Buddy\Browser\Extension` |
| Legacy data · 이전 데이터 · 旧版のデータ | `%LOCALAPPDATA%\Codex_Buddy\WebProfiles` |
| Extension ID · 확장 ID · 拡張機能 ID | `gdgbjnlanjoaakemigmlkjdilcmnepjj` |
| Native host · 로컬 연결 · ローカル接続 | `com.codex_buddy.web` |

- [Chrome · Load unpacked](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world) · [Edge · Load unpacked](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading)
- [Chrome · Native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) · [Edge · Native messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging)
