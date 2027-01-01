# AI connections

**AI Task Overlay 0.12.0** · Windows x64 · [English](#english) · [한국어](#한국어) · [日本語](#日本語) · [Getting started](README.md#get-started)

## English

Run AI Task Overlay and the connected tool in the same Windows sign-in session at the same privilege level. If the character is hidden, run `Open_AI_Task_Overlay.cmd` in the extracted Windows package. The built-in robot works without any personal files.

### Web chat

Right-click the status panel or notification icon and choose **AI controller…**. For ChatGPT, Gemini or Claude, choose **Default**, **Chrome** or **Edge** and select **Sign in / Open**. For multiple sites, check the ones you want under **Open together** and select **Open selected sites**. AI Task Overlay saves your choices locally. Sign in and chat on each official site.

Opening sites needs no extension. To see replies in background tabs, choose **Browser integration (Chrome or Edge extension)** during installation, then load the extension once in each browser profile. For an existing installation, choose **AI connections → Web browser → Set up extension…**. Check for **Connected to this PC** in the extension popup.

**Enable simple detection…** works without an extension. It detects new replies in the selected tab of each Chrome or Edge window. Completion can be delayed until you return to the tab. If a tab stays hidden for 30 minutes, AI Task Overlay marks the task as stopped. The request continues on the site. The first successful extension connection turns simple detection off. Both methods depend on the site's stop button and can miss replies. See [web setup and removal](WEB.md#english) and [language and theme](README.md#language-and-theme).

### Desktop and command-line tools

The Microsoft Store edition of Codex Desktop connects automatically. For the tools below, right-click the status panel, open **AI connections** and choose the tool. Review the settings path and executable before confirming. User-level hooks apply across projects. Reopen the tool and approve its hook if prompted.

| Integration | Events used | Default user configuration |
| --- | --- | --- |
| [Claude Code](https://code.claude.com/docs/en/hooks) | Prompt, stop, failure, interrupt, session end | `~/.claude/settings.json` |
| [Gemini CLI](https://geminicli.com/docs/hooks/reference/) | Before and after the agent, session end | `~/.gemini/settings.json` |
| [GitHub Copilot CLI](https://docs.github.com/en/copilot/reference/hooks-reference) | Prompt, agent stop, unrecoverable error, session end | `~/.copilot/hooks/Codex_Buddy.json` |

[VS Code Copilot sessions](https://code.visualstudio.com/docs/agent-customization/hooks) can use the Copilot hook where user hooks are enabled. Legacy Local mode and remote or cloud sessions are outside this integration. Gemini's shell integration expects Windows PowerShell. Hook availability depends on the tool version and organization policy. Check the path in the confirmation dialog if you use a custom configuration directory. Remove hooks from the same menu before uninstalling. AI Task Overlay leaves conflicting or edited entries in place.

### Status and sounds

**Codex Desktop usage.** A health bar stays above the character on every side of the status panel. The fill shrinks as the reported allowance is consumed. For example, `7d 28% used` leaves 72% of the bar filled. Each reported window has its own bar. Clicks go through to the window underneath. The bar disappears at reset or after an hour without a fresh sample.

When a task finishes, a decrease such as `−2 pp` means that the reported balance fell by two percentage points during the task. Other devices may share the allowance. The overlay does not estimate an individual task's share of an account limit from its token count. It omits the change when the balance stays the same, the window resets, local tasks overlap or the readings are incomplete.

Right-click the **status panel** for the remaining allowance and the last completed task's recorded token count when available. Dismiss the alert to clear the change and token count. The bars remain.

Both readings come from existing local events. The overlay makes no model request, sends no usage data and saves no usage history. Browser and other tool connections continue to report status only.

- A task can open the character automatically. It stays visible for about 30 seconds after the last external task ends, or longer if you opened it yourself or Codex is connected. Other active tasks remain visible when one finishes.
- Use **Status by AI** to distinguish providers and **Status position** to place the panel on any side. Counts above 99 appear as `99+`.
- Start, completion and interruption sounds apply to all connected tools. The Codex sound setting affects only Codex's own alerts.
- Hooks track tasks that start after setup. If the tool exits without sending a final event, AI Task Overlay marks the task stopped after six hours without a signal.

### Ollama and custom commands

Run `Invoke_BuddyTask.ps1` from the extracted package or `_project\build` in a checkout. Use it only where your PowerShell execution policy permits. The first example tests the overlay without calling any model. For the second, replace `MODEL` with a model already listed by [Ollama](https://docs.ollama.com/cli) in `ollama ls`.

```powershell
.\Invoke_BuddyTask.ps1 -Provider custom -Task { Start-Sleep -Seconds 3 }
.\Invoke_BuddyTask.ps1 -Provider ollama -CommandName ollama -Arguments @('run','MODEL','Hello')
```

The helper tracks one synchronous command, including the whole lifetime of an interactive process. Native commands report their exit code. In a script block, throw on failure of nested commands. The selected tool handles the actual request and any charges.

For another application, use the installed `Codex_Buddy.exe --ai-event PROVIDER start ID`. Wait for its exit, then send `done` or `stop` with the same provider and ID when the task ends. Use a fresh random ID and a provider matching `[a-z][a-z0-9_-]{0,23}`. Exit codes are `0` for delivery, `1` for delivery failure and `2` for invalid arguments. Keep prompts and personal information out of command lines.

### Privacy and transfer

A tool may send hook JSON containing a prompt on standard input. AI Task Overlay extracts event and session fields without retaining chats. The local pipe carries the provider, a hashed identifier and the task state. Malformed hook data and inputs larger than 1 MiB are ignored.

Keep `.buddy` files private because they can include personal artwork and audio. Each export excludes window position, hooks, controller choices, language, theme, extension site choices, browser profiles and sign-in data. Files from version 0.8.0 onward include the status panel side. See [settings transfer](README.md#settings-transfer).

## 한국어

[설치하기](README.md#설치하기) · [English](#english) · [日本語](#日本語)

AI Task Overlay와 연결할 도구를 같은 Windows x64 계정과 로그인 세션에서 같은 권한으로 실행하세요. 기본 로봇으로 바로 시작할 수 있습니다. 캐릭터가 보이지 않으면 Windows ZIP을 푼 폴더에서 `Open_AI_Task_Overlay.cmd`를 실행하세요.

### ChatGPT · Gemini · Claude 웹 채팅

상태 표시나 알림 영역 아이콘을 우클릭해 **AI 컨트롤러…**를 엽니다. 사이트별로 Windows 기본 브라우저, Chrome 또는 Edge를 선택하고 **로그인 / 열기**를 누르세요. **선택한 사이트 모두 열기**로 여러 사이트를 함께 열 수도 있습니다. 브라우저 선택과 함께 열 목록은 자동 저장됩니다. 로그인과 대화는 공식 사이트에서 진행합니다.

AI 컨트롤러와 확장 팝업에서 각각 **언어**와 **테마**를 바꿀 수 있습니다. 기본값인 **시스템**은 밝은 모드와 어두운 모드 전환을 따라갑니다. **다크** 또는 **화이트**를 선택하면 해당 테마를 유지합니다. [언어와 테마 적용 범위](README.md#언어와-테마-바꾸기)를 참고하세요.

사이트를 여는 데 확장은 필요하지 않습니다. 작업 상태도 보려면 아래에서 감지 방법을 선택하세요.

| 사용하려는 환경 | 시작 방법 | 감지 범위 |
| --- | --- | --- |
| 기존 Chrome·Edge에서 여러 탭 사용 | 설치 시 **웹 브라우저 연동** 선택 또는 상태 표시 우클릭 → **AI 연결 → 웹 브라우저 → 확장 프로그램 설치…** | 브라우저에서 확장을 직접 불러온 뒤 선택한 탭과 백그라운드 탭의 응답을 각각 감지합니다. |
| 확장 없이 사용 | 상태 표시 우클릭 → **AI 연결 → 웹 브라우저 → 간편 연동 켜기…** | 각 창에서 선택한 탭의 응답 시작을 감지합니다. 다른 탭으로 이동하면 이미 감지한 작업만 추적합니다. |

**확장 프로그램**은 평소 브라우저와 기존 로그인 상태를 사용합니다. 안내에서 **Chrome 주소 복사** 또는 **Edge 주소 복사**를 누르고 해당 브라우저에서 **Ctrl+T → Ctrl+V → Enter**를 차례로 누르세요. 개발자 모드를 켠 뒤 안내 창의 **AI Task Overlay 확장 폴더**를 확장 관리 화면으로 끌어 놓으세요. 확장 메뉴에서 **AI Task Overlay → 다시 확인**을 눌러 **이 PC에 연결됨**을 확인합니다. 설치 전부터 열려 있던 탭은 응답이 끝나고 초안을 저장한 뒤 새로고침하세요.

**간편 연동**을 쓰던 경우 확장이 처음 연결될 때 자동으로 꺼집니다. 간편 연동 중 탭을 바꾸면 원래 탭으로 돌아올 때까지 완료 알림이 늦어질 수 있습니다. 탭을 30분 동안 계속 숨겨 두면 추적을 끝내고 중단으로 표시합니다. 사이트에서 진행 중인 요청은 취소하지 않습니다.

웹 감지는 응답 중지 버튼의 변화를 기준으로 합니다. 사이트 화면이 바뀌거나 탭이 절전 상태가 되면 알림이 늦거나 누락될 수 있습니다. 자세한 동작과 해제 방법은 [웹 연결 안내](WEB.md#한국어)를 참고하세요.

### 데스크톱과 명령줄 도구 연결하기

1. Microsoft Store 패키지로 설치한 Codex 데스크톱은 앱을 열면 자동으로 연결됩니다.
2. Claude Code, Gemini CLI, GitHub Copilot은 상태 표시를 우클릭하고 **AI 연결**에서 사용할 도구를 고릅니다. 설정 파일 경로와 실행할 프로그램을 확인한 뒤 승인하세요. 선택한 도구의 사용자 설정에 적용되어 다른 프로젝트에서도 동작합니다.
3. 도구를 다시 열고 필요한 경우 도구 안에서도 연결을 승인합니다. 연결 해제는 같은 메뉴에서 할 수 있습니다. 설정 형식이 다르거나 직접 수정한 연결 항목이 있으면 덮어쓰지 않습니다.

| 사용 환경 | 연결 방법 | 감지하는 작업 |
| --- | --- | --- |
| Codex 데스크톱 | 설치 시 자동 감지 | Windows 패키지 앱의 로컬 세션 이벤트 |
| [Claude Code](https://code.claude.com/docs/en/hooks) | AI 연결 → Claude Code | 프롬프트 제출, 응답 종료, 실패·중단, 세션 종료 |
| [Gemini CLI](https://geminicli.com/docs/hooks/reference/) | AI 연결 → Gemini CLI | 에이전트 시작·종료, 세션 종료 |
| [GitHub Copilot CLI](https://docs.github.com/en/copilot/reference/hooks-reference) | AI 연결 → GitHub Copilot | 프롬프트 제출, 에이전트 종료, 복구 불가 오류, 세션 종료 |
| [VS Code의 Copilot 세션](https://code.visualstudio.com/docs/agent-customization/hooks) | GitHub Copilot과 같은 사용자 훅 | Copilot 세션 대상에서 사용자 훅이 활성화된 경우. 기존 Local 모드와 원격·클라우드 세션은 제외 |
| [Ollama CLI](https://docs.ollama.com/cli) 및 사용자 명령 | 아래의 PowerShell 도우미 | 도우미로 실행한 한 명령의 시작과 종료 결과 |

같은 이름의 웹 채팅 탭이나 다른 데스크톱 앱에는 CLI 연결이 적용되지 않습니다. 도구 버전과 조직 정책에 따라 훅 사용 가능 여부가 달라집니다. 셸을 통하는 Gemini 연결은 Windows PowerShell을 사용하는 환경용입니다.

### 표시와 소리

- 다른 AI가 작업을 시작할 때 캐릭터가 꺼져 있으면 열립니다. 외부 작업이 자동으로 연 창은 마지막 작업이 끝난 뒤 약 30초 동안 결과를 보여 줍니다. 직접 열었거나 Codex가 연결된 경우는 계속 표시됩니다.
- **상태 표시 위치**에서 왼쪽·오른쪽·위·아래를 선택합니다. 기본값은 아래입니다. 여러 상태가 겹치면 **작업 중 2**, **완료 1**, **중단 1**처럼 한 줄씩 표시합니다. 100개부터는 `99+`로 표시합니다.
- **AI별 작업 상태**에서 웹과 명령줄 작업을 구분할 수 있습니다. 한 작업이 끝나거나 Codex가 종료돼도 다른 도구의 진행 중인 작업은 남습니다.
- 작업 시작·완료·중단 음원은 모든 연결에서 공유합니다. **Codex 작업 알림 소리**는 Codex 자체 소리에만 적용됩니다. 다른 도구의 알림음은 해당 도구에서 설정합니다.
- 명령줄 작업은 도구가 보내는 종료 이벤트를 기준으로 표시합니다. 강제 종료 등으로 종료 신호가 누락되면 표시가 남을 수 있습니다. 6시간 동안 새 신호가 없는 명령줄 작업은 중단으로 정리합니다. 작업 중간에 처음 연결하면 다음 시작부터 표시됩니다.

### Ollama 및 명령줄 작업

Windows ZIP의 PowerShell 도우미를 사용할 수 있습니다. 소스에서는 `_project\build` 아래에 있습니다. 도우미는 도구 이름, 작업 상태와 임의 식별자만 AI Task Overlay로 보냅니다. 실제 명령은 사용자가 선택한 도구에서 실행되며 비용과 데이터 처리는 해당 도구의 설정을 따릅니다.

```powershell
# 모델 호출 없이 표시를 시험합니다.
.\Invoke_BuddyTask.ps1 -Provider custom -Task { Start-Sleep -Seconds 3 }

# ollama ls로 이미 설치한 모델 이름을 확인하고 바꾸세요.
.\Invoke_BuddyTask.ps1 -Provider ollama -CommandName ollama -Arguments @('run','MODEL','Hello')
```

명령이 성공하면 완료로 표시합니다. 외부 실행 파일은 종료 코드로 실패를 구분합니다. 스크립트 블록 안에서 실행한 별도 명령의 실패는 예외로 알려 주세요. 대화형 명령은 전체 프로세스를 한 작업으로 봅니다. PowerShell 실행 정책이 허용하는 경우에만 사용하세요.

다른 프로그램에서는 `Codex_Buddy.exe --ai-event PROVIDER start ID`를 보내고 같은 제공자와 ID로 `done` 또는 `stop`을 보냅니다. 실행 파일은 설치 폴더에 있습니다. 작업마다 다른 임의 ID를 사용하고 명령줄에 개인 정보나 프롬프트를 넣지 마세요. 제공자 이름은 영문 소문자로 시작하고 영문 소문자·숫자·밑줄·하이픈으로 최대 24자입니다. 시작 요청이 먼저 처리되도록 종료 코드를 기다립니다. 0은 신호 수신, 1은 전달 실패, 2는 인수 오류입니다. 신호 처리 실패가 원래 작업을 중단시킬 필요는 없습니다.

### 개인정보와 제거

명령줄 도구의 훅은 실행 파일의 표준 입력으로 프롬프트 등을 포함한 JSON을 전달할 수 있습니다. AI Task Overlay는 세션 식별자와 이벤트 구분에 필요한 필드만 읽고 대화 내용을 보관하지 않습니다. 캐릭터에는 로컬 파이프로 도구 이름, 세션 식별자의 해시, 작업 상태만 전달합니다. 같은 Windows 계정과 로그인 세션, 같은 권한 수준에서 실행하세요. 1 MiB를 넘는 훅 입력이나 잘못된 형식은 무시합니다.

0.8.0 이상에서 내보낸 `.buddy` 파일에는 캐릭터 기준 상태 표시 방향이 포함됩니다. 화면 좌표, AI 연결, AI 컨트롤러 설정, 앱과 확장의 언어·테마, 확장의 사이트 선택, 브라우저 프로필, 로그인 정보는 옮기지 않습니다. [이전 파일과의 호환성](README.md#다른-pc로-설정-옮기기)을 확인하세요.

사용자 설정의 기본 위치는 Claude Code의 `~/.claude/settings.json`, Gemini CLI의 `~/.gemini/settings.json`, Copilot의 `~/.copilot/hooks/Codex_Buddy.json`입니다. 경로를 바꾼 환경에서는 연결 확인 창의 실제 경로를 확인하세요. 제거 전에 **AI 연결**에서 직접 켰던 연결을 해제하세요. 파일 경로나 훅은 다른 PC로 내보내지 않습니다.

## 日本語

[インストール](README.md#日本語) · [ブラウザー連携](WEB.md#日本語) · [English](#english) · [한국어](#한국어)

AI Task Overlay と連携先のツールを同じ Windows アカウント、ログインセッション、権限で実行してください。キャラクターが表示されない場合は、ZIP を展開したフォルダーで `Open_AI_Task_Overlay.cmd` を実行します。

### AI ツールを接続する

- Microsoft Store 版の Codex は起動すると自動で接続されます。
- Claude Code、Gemini CLI、GitHub Copilot は、ステータス表示を右クリックして **AI 連携** から選びます。設定ファイルと実行先を確認してから接続し、ツールを再起動してください。ユーザー単位のフックは複数のプロジェクトに適用されます。アンインストール前に同じメニューで接続を解除します。
- ChatGPT、Gemini、Claude は **AI コントローラー…** から公式サイトを開いてログインします。バックグラウンドタブの応答状況も表示するには、使う Chrome または Edge のプロファイルごとに[拡張機能を設定](WEB.md#日本語)してください。
- Ollama などのコマンドは、Windows ZIP に含まれる `Invoke_BuddyTask.ps1` で実行します。[PowerShell の例](#ollama-and-custom-commands)の `MODEL` を `ollama ls` に表示されるモデル名に置き換えてください。対話型のコマンドはプロセス全体を 1 件として扱います。

### 表示とデータ

**AI 別のタスク状況** で連携先ごとの状態を確認できます。**キャラクターの通知音** は各ツールの作業開始、完了、中断に共通です。**Codex のタスク通知音** は Codex 自体の通知音だけを変更します。

フックの入力にはプロンプトが含まれる場合があります。アプリは会話を保存せず、ローカル接続にはツール名、識別子のハッシュ、状態を送ります。`.buddy` ファイルには画像や音声が含まれるため、公開しないでください。画面座標、AI 連携、コントローラーの選択、言語とテーマ、ブラウザーのプロファイルやログイン情報は移行しません。
