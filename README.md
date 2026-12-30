# AI Task Overlay

AI Task Overlay shows **Working**, **Done** and **Stopped** task counts on your Windows desktop while you use other apps. A small robot follows activity in Codex, coding tools and web chats. Choose your own character and assign different sounds to each event.

**[Download for Windows x64 · v0.12.0](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip)** · [SHA-256](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip.sha256) · [Release notes](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.12.0)

[한국어](#한국어) · [日本語](#日本語) · [AI connections](AI.md) · [Browser setup](WEB.md#english) · [Build from source](#build-and-verify)

## Get started

1. Extract the Windows ZIP and run `AI_Task_Overlay_Setup.exe`. It installs for your Windows account, includes the .NET runtime and adds a startup shortcut for the helper. The installer is unsigned, so Windows may display a warning.
2. Choose **Browser integration (Chrome or Edge extension)** if you want updates from background tabs. Follow the setup guide to load the extension once per browser profile.
3. Show the character at the end of setup, or run `Open_AI_Task_Overlay.cmd` from the extracted folder. Drag the **status panel** to move the character. Right-click the panel for settings. Clicks on the character go through to the window behind it.

If you already use Task Pori 0.11.0, [back up your settings before upgrading](#upgrade-or-remove). Setup leaves a different existing installation in place.

<details>
<summary>Verify the download in PowerShell</summary>

Save the ZIP and its SHA-256 file in the same folder. Run this command there before extraction. A result of `True` means the ZIP matches the published checksum.

```powershell
$file = 'AI_Task_Overlay-v0.12.0-windows-x64.zip'
(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -eq ((Get-Content -LiteralPath "$file.sha256" -Raw) -split '\s+')[0]
```

</details>

## Connect an AI tool

| Where you work | How to connect |
| --- | --- |
| Codex desktop from the Microsoft Store | Open Codex. The helper starts the overlay automatically. It closes with Codex unless another tracked task is active. |
| Claude Code, Gemini CLI or GitHub Copilot | Right-click the status panel and choose **AI connections**. See [supported events and limitations](AI.md). |
| ChatGPT, Gemini or Claude on the web | Use **AI controller…** to open the official site in your browser. For background updates, [connect the extension](WEB.md#english). |
| Ollama or another command-line tool | Run a task with the included [PowerShell helper](AI.md). |

Browser detection estimates progress from the stop button. The extension sends the service, a random task ID and the state to the local app. Simple detection starts tracking only in a selected tab. A site redesign or a sleeping tab can delay or prevent an update.

## Customize the overlay

Click the status panel to clear completed and stopped alerts. Right-click the panel or the notification area icon for settings. Use **Status position** to place the panel above, below or on either side of the character. Adjust **Character size**, **Always on top** and **Reduce motion** independently.

- **Change character…** accepts a transparent PNG sprite sheet you have permission to use. Use 8 columns and 9 or 11 rows of 192 × 208 px cells, up to 20 MiB. Each used cell must contain both visible and transparent pixels. **Restore default character** brings back the built-in robot.
- **Character sounds** lets you pick local WAV or MP3 files for start, completion and interruption. Clips are limited to 16 MiB and play for up to 10 seconds. The starting volume is 25%.
- **Codex task sounds** controls Codex notifications for completion, questions and approval requests together. Turning it off preserves the banner setting. Restart Codex if the change takes time to apply. If both sound options are enabled, a completion may play twice.

### Language and theme

Select English, Korean or Japanese. Choose **System**, **Dark** or **White** in the controller. The menu and status panel use the selected language. The setup guide follows the app. The extension popup saves its own choices for each browser profile. Sign-in stays in the browser.

### Settings transfer

On your current PC, choose **Export settings…**. Transfer the `.buddy` file privately. Install the Windows ZIP on the other PC, choose **Import settings…**, review the changes and apply them. A current `.buddy` file carries the character, sound clips, volume, size, pinning, reduced motion, panel position and Codex sound switch. Screen coordinates, language, theme, connections, controller preferences and browser accounts stay on each PC.

Keep exports private. They can contain the original images, audio and file metadata and are unencrypted.

## Upgrade or remove

These steps also apply when moving from Task Pori 0.11.0. Export your settings and save drafts first. For a full uninstall, disconnect any hooks you enabled under **AI connections**, follow the [browser removal steps](WEB.md#simple-detection-and-removal) and restore your preferred Codex sound setting.

1. Choose **Exit**. Open `%LOCALAPPDATA%\Programs\Codex_Buddy` and run `.\Codex_Buddy_Link.exe --stop` in PowerShell from that folder.
2. Open `shell:startup` in Windows Run. Remove only `Codex_Buddy_Link.lnk`. Remove `Codex_Buddy.exe` and `Codex_Buddy_Link.exe` from the installation folder. Keep the separate settings folder at `%LOCALAPPDATA%\Codex_Buddy`.
3. To upgrade, run `AI_Task_Overlay_Setup.exe`. If you use the extension, select browser integration and [reload the extension](WEB.md#update-or-check-the-connection). Your controller choices, custom media and existing `.buddy` files remain compatible.

### Local data and compatibility

AI Task Overlay reads local Codex session events under `CODEX_HOME` or `%USERPROFILE%\.codex`. The Codex sound switch updates the desktop notification setting in `config.toml`. App settings and media live under `%LOCALAPPDATA%\Codex_Buddy`. Keep this folder private.

The installer keeps the existing folder and executable names, startup shortcut, browser extension ID and native host `com.codex_buddy.web`. The AI controller stores its site and browser choices in `controller.json` on this PC.

<details>
<summary>Project and file names</summary>

| Purpose | Name |
| --- | --- |
| Product and repository | `AI Task Overlay` and [AI_Task_Overlay](https://github.com/hj94choi/AI_Task_Overlay) |
| Version and Windows assembly | `Version` in `Codex_Buddy.csproj`, assembly `Codex_Buddy` |
| Build and launcher | `Build_AI_Task_Overlay.cmd`, `Open_AI_Task_Overlay.cmd` |
| Installer | `AI_Task_Overlay_Setup.exe` |
| Windows release | `AI_Task_Overlay-v0.12.0-windows-x64.zip` |
| Local review archives | `AI_Task_Overlay-v0.12.0-source.zip`, `AI_Task_Overlay-v0.12.0-extension.zip` |
| Private settings export | `AI_Task_Overlay-Settings-yyyyMMdd-HHmmss.buddy` |

</details>

## Build and verify

The normal Windows build recompiles the application and its self-tests for the bootstrap, development publish and self-contained publish stages. Compiler and MSBuild warnings fail the build. Inspect the current run's private logs in `.build/bootstrap.log`, `.build/publish.log` and `.build/portable.log`. A failure can leave logs from an earlier run for stages that did not start.

The Windows entry point is `_project/src/Program.cs`. Application code in `_project/src/` and self-tests in `_project/tests/` are grouped by feature. Both compile into the same assembly so the tests can exercise private state. The extension in `Browser/` is separate from its Windows integration in `_project/src/Browser/`.

Use Git, .NET 10 SDK, Node.js 22 or later, Python 3.11 or later, Visual Studio Build Tools with x64 C++ and the Windows SDK on an interactive Windows x64 desktop.

```powershell
dotnet restore Codex_Buddy.csproj -r win-x64 -p:SelfContained=true --source https://api.nuget.org/v3/index.json
.\Build_AI_Task_Overlay.cmd --setup
```

The build tests the app, browser integration and installer. Run `.\Build_AI_Task_Overlay.cmd --lifecycle` with the overlay closed to verify start and exit behavior. See [release verification](RELEASE.md#release-build) for the release checks and packaging steps.

AI Task Overlay is an independent project. The [MIT license](LICENSE) covers the project code. You retain responsibility for permission to use any custom artwork or audio.

---

## 한국어

[Windows x64 다운로드](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip) · [SHA-256](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip.sha256) · [릴리스 노트](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.12.0) · [AI 연결](AI.md#한국어) · [브라우저 연결](WEB.md#한국어) · [English](#ai-task-overlay)

Windows에서 다른 앱을 쓰는 동안 여러 AI의 작업 상태를 보여 주는 작은 캐릭터입니다. 작업이 겹치면 한 패널에 **작업 중 2**, **완료 1**, **중단 1**처럼 한 줄씩 표시합니다. 처음에는 기본 로봇이 보이며, 직접 준비한 닷(Dot) 캐릭터의 투명 PNG 스프라이트 시트로 바꿀 수 있습니다.

**AI 컨트롤러**와 **확장 팝업**에서 각각 언어와 테마를 바로 바꿀 수 있습니다. 앱 언어는 상태 표시의 **언어 / Language / 言語** 메뉴에서도 바꿀 수 있습니다. 기존 설치는 저장된 언어를 유지하고 새 설치는 Windows의 표시 언어를 따릅니다. 지원하지 않는 언어는 영어로 표시됩니다. Windows가 제공하는 공용 대화상자 버튼은 시스템 언어를 따릅니다.

Codex 데스크톱은 자동으로 감지합니다. Claude Code, Gemini CLI, GitHub Copilot은 상태 표시를 우클릭하고 **AI 연결**에서 선택하세요. Ollama와 다른 명령줄 작업은 [AI 연결 가이드](AI.md#한국어)를 참고하세요.

개인이 만든 독립 프로젝트입니다. OpenAI 또는 닷의 공식 연동이나 캐릭터 다운로드 서비스는 제공하지 않습니다.

### 설치하기

**일반 사용자는 Windows ZIP 하나만 받으면 됩니다.** 프로그램은 모든 PC에서 동일합니다. 캐릭터와 소리는 설치 후 바꿀 수 있습니다. 개인 설정 파일에는 원본 이미지와 소리가 들어가므로 배포 파일에 함께 넣지 마세요.

1. Windows x64에서 ZIP을 풀고 `AI_Task_Overlay_Setup.exe`를 실행합니다. .NET 런타임이 포함되어 있습니다. 설치 프로그램은 현재 사용자에게만 설치하고 시작프로그램 폴더에 도우미 바로 가기를 만듭니다. 기존 설치본과 파일이 다르면 덮어쓰지 않습니다. Task Pori 0.11.0 사용자는 먼저 [업데이트 절차](#업데이트하거나-제거하기)를 확인하세요.
2. 웹 채팅도 감지하려면 **웹 브라우저 연동 (Chrome · Edge 확장 프로그램)**을 선택합니다. 설치가 끝나면 아래 안내에 따라 브라우저에서 확장 프로그램을 직접 불러오세요. 선택하지 않으면 기존 웹 설정은 그대로 유지됩니다.
3. 설치 마지막 단계에서 캐릭터를 엽니다. 나중에는 `Open_AI_Task_Overlay.cmd`로 다시 열 수 있습니다. Codex 없이도 다른 AI를 연결할 수 있습니다.
4. Microsoft Store 패키지로 설치한 Codex 데스크톱은 앱을 열면 자동 연결됩니다. 최소화하거나 트레이로 보내도 캐릭터가 유지됩니다. Codex가 종료되면 다른 AI가 작업 중인 경우에만 계속 표시됩니다. 연결한 다른 AI는 작업을 시작할 때 캐릭터를 부릅니다.

설치 프로그램은 서명되지 않아 Windows에서 경고가 표시될 수 있습니다. 소스에서 설치 파일을 만들려면 [빌드와 검사](#빌드와-검사)를 참고하세요.

### AI 컨트롤러로 ChatGPT · Gemini · Claude 열기

1. **상태 표시**나 **Windows 알림 영역의 AI Task Overlay 아이콘**을 우클릭하고 **AI 컨트롤러…**를 선택합니다. 확장 설치 안내 창에서도 열 수 있습니다. 설치 폴더에서 직접 실행할 때는 `Codex_Buddy.exe --controller`를 사용하세요.
2. 열려는 사이트의 행에서 **기본 브라우저**, **Chrome**, **Edge** 중 하나를 선택합니다. 옆의 **로그인 / 열기**를 눌러 공식 사이트에서 직접 로그인하고 대화하세요. 사이트를 여는 데 확장은 필요하지 않습니다.
3. **함께 열 사이트**에서 체크박스를 선택한 뒤 **선택한 사이트 모두 열기**를 누릅니다. 예를 들어 ChatGPT는 Chrome에서, Gemini는 Edge에서 함께 열 수 있습니다.

마지막으로 고른 사이트, 사이트별 브라우저와 함께 열 목록은 `%LOCALAPPDATA%\Codex_Buddy\controller.json`에 자동 저장됩니다. 로그인 유지 여부는 브라우저와 사이트 설정에 따릅니다. AI Task Overlay는 계정이나 구독 상태를 조회하지 않으며, 채팅을 대신 보내거나 각 서비스의 API를 호출하지 않습니다.

### 언어와 테마 바꾸기

AI 컨트롤러에서 **언어**와 **테마**를 선택하세요. 한국어, English, 日本語 중 어느 언어에서든 세 가지 테마를 쓸 수 있습니다. 기본값인 **시스템**은 Windows의 밝은 모드와 어두운 모드 전환을 따라갑니다. 항상 같은 배경을 쓰려면 **다크** 또는 **화이트**를 고르세요.

| 바꾸는 곳 | 언어 적용 범위 | 테마 적용 범위 |
| --- | --- | --- |
| AI 컨트롤러 | 캐릭터 상태 표시·메뉴, 컨트롤러, 확장 설치 안내 창 | 컨트롤러와 확장 설치 안내 창 |
| 브라우저의 AI Task Overlay 확장 팝업 | 현재 브라우저 프로필의 팝업 | 현재 브라우저 프로필의 팝업 |

앱은 `%LOCALAPPDATA%\Codex_Buddy` 폴더의 `language.txt`와 `appearance.txt`에 언어와 테마를 각각 저장합니다. 사이트 선택을 바꿔도 두 설정은 유지됩니다. 확장 팝업의 선택은 앱이나 다른 프로필에 영향을 주지 않습니다.

### 웹 채팅의 백그라운드 응답 감지

평소 쓰는 Chrome이나 Edge에서 로그인한 채로 여러 탭의 응답 상태를 확인할 수 있습니다. 설치 프로그램은 확장 폴더와 이 PC의 연결을 준비합니다. **사용하는 브라우저의 프로필마다 한 번씩 직접 확장을 불러와야 합니다.**

1. 설치 안내에서 **Chrome 주소 복사** 또는 **Edge 주소 복사**를 누릅니다. 평소 쓰는 해당 브라우저에서 **Ctrl+T → Ctrl+V → Enter**를 차례로 눌러 새 탭에 확장 관리 화면을 여세요. 나중에 설정하려면 상태 표시를 우클릭하고 **AI 연결 → 웹 브라우저 → 확장 프로그램 설치…**를 선택합니다.
2. 브라우저 확장 관리 화면에서 **개발자 모드**를 켜고 안내 창의 **AI Task Overlay 확장 폴더**를 관리 화면으로 끌어 놓습니다. 드래그가 안 되면 **경로 복사**를 누르고 브라우저에서 **압축해제된 확장 프로그램 로드**를 선택한 뒤 붙여 넣으세요.
3. 브라우저의 확장 메뉴에서 **AI Task Overlay**를 열고 **이 PC에 연결됨**을 확인합니다. 설치 전에 열어 둔 채팅은 응답이 끝나고 초안을 저장한 뒤 새로고침하세요.

확장 팝업에서도 세 사이트를 열 수 있습니다. 이때는 팝업을 연 브라우저 프로필을 사용하며 마지막 사이트와 언어, 테마를 해당 프로필에 따로 저장합니다.

확장은 스토어에 게시되지 않았습니다. 기존 **간편 연동**은 확장이 처음 연결되면 자동으로 꺼집니다. 확장을 쓰지 않는 경우에는 간편 연동으로 각 창에서 선택한 탭을 감지할 수 있습니다. 두 방식 모두 응답 중지 버튼으로 상태를 추정하며, 사이트 변경이나 탭 절전으로 알림이 늦거나 빠질 수 있습니다. [업데이트·연결 확인·해제 방법](WEB.md#한국어)을 참고하세요.

### 다른 PC로 설정 옮기기

1. 원래 PC에서 상태 표시를 우클릭하고 **설정 내보내기…**를 선택합니다. 저장한 `.buddy` 파일 하나를 새 PC로 복사합니다.
2. 새 PC에서 AI Task Overlay를 실행합니다. 상태 표시를 우클릭하고 **설정 불러오기…**에서 파일을 엽니다.
3. 변경할 설정을 확인한 뒤 적용합니다. 알림음이 ‘없음’인 동작은 무음으로 바뀝니다. 표시 설정은 즉시 적용되고 재실행해도 유지됩니다.

선택한 PNG와 실제 WAV·MP3 데이터가 포함됩니다. 이전 버전에서 이미지가 담긴 설정을 내보냈다면 그 파일도 불러올 수 있습니다. 기본 로봇은 파일에 종류를 기록하고 앱에서 그립니다. 원본 파일이나 기존 PC의 폴더 경로는 필요하지 않습니다. 내보낸 뒤 변경한 설정은 다시 내보내야 합니다.

**캐릭터를 기준으로 한 상태 표시 방향**은 함께 옮깁니다. **모니터에서 캐릭터가 놓인 좌표**는 각 PC에 따로 저장합니다. 불러올 때 받는 PC의 캐릭터 오른쪽 아래 기준점을 유지하고, 화면을 벗어나는 경우에만 작업 영역 안으로 조정합니다.

| 내보낸 앱 버전 | 파일 형식 | 0.12.0에서 불러오는 설정 |
| --- | --- | --- |
| 0.4.0 | V1 | 캐릭터, 작업 시작·완료·중단별 음원과 음량 |
| 0.5.0~0.7.0 | V2 | V1 항목과 캐릭터 크기, 항상 위에 표시, 동작 줄이기, Codex 작업 알림 소리 켜기·끄기 |
| 0.8.0~0.12.0 | V3 | V2 항목과 상태 표시 방향 |

이전 파일에 없는 설정은 현재 PC의 값을 유지합니다. 불러오기를 취소하거나 손상된 파일을 선택해도 기존 설정은 유지됩니다. Codex의 배너와 알림음 종류는 해당 PC의 선택을 따릅니다. Codex가 없는 PC에는 Codex 설정 폴더를 만들지 않습니다. 이후 Codex를 설치하면 해당 PC의 Codex 설정이 우선합니다.

`.buddy` 파일에는 AI 연결, AI 컨트롤러 설정, 앱과 확장의 언어·테마, 확장에서 마지막으로 선택한 사이트, 브라우저 프로필, 로그인 정보가 포함되지 않습니다.

**개인 파일입니다.** 음원 이름과 이미지·음원 원본의 메타데이터도 포함될 수 있습니다. 암호화되지 않으므로 저장소나 공개 자료에 첨부하지 마세요. 계정, 대화, 세션 로그, Codex 설정 파일은 포함하지 않습니다.

### 조작

캐릭터 그림을 클릭하면 뒤에 있는 앱이 입력을 받습니다. **상태 표시**를 우클릭하고 **상태 표시 위치 → 왼쪽 / 오른쪽 / 위 / 아래**에서 방향을 선택하세요. 기본값은 아래입니다. 단일 상태와 여러 상태에 같은 방향을 적용하며 다음 실행에도 유지합니다.

| 동작 | 결과 |
| --- | --- |
| 왼쪽 버튼으로 한 번 클릭 | 완료·중단 표시를 확인하고 지웁니다. 진행 중인 작업은 유지됩니다. |
| 왼쪽 버튼을 누른 채 드래그 | 캐릭터와 상태 표시를 함께 옮깁니다. |
| 우클릭 | AI 컨트롤러, 표시 방향, 크기, 항상 위에 표시, 동작 줄이기, 알림음, AI 연결, 숨기기, 종료 등을 선택합니다. |
| 메뉴 바깥 클릭 또는 Esc | 메뉴를 닫습니다. |
| 알림 영역 아이콘 왼쪽 클릭 | 숨긴 캐릭터를 다시 표시합니다. 아이콘 우클릭으로도 메뉴를 열 수 있습니다. |

여러 상태가 겹치면 아이콘 옆에 상태 이름과 건수를 표시합니다. 파란 막대는 작업 중, 민트색 체크는 완료, 주황색 사각형은 중단입니다. 세 언어 모두 수량은 숫자만 씁니다. 항목이 늘어도 글자 크기는 같습니다. 상태별로 100개부터는 `99+`로 표시합니다. 우클릭 메뉴의 **AI별 작업 상태**에서 도구별 내역을 볼 수 있습니다. 완료·중단 표시는 직접 지우거나 진행 중인 작업이 모두 끝난 뒤 새 작업을 시작하면 사라집니다.

### 내 닷 캐릭터 사용하기

**캐릭터 바꾸기…**에서 직접 사용 권한이 있는 투명 PNG 스프라이트 시트를 선택합니다. 192 × 208 픽셀 셀을 가로 8개, 세로 9개 또는 11개로 배치한 1536 × 1872 또는 1536 × 2288 이미지가 필요합니다. 최대 20 MiB이며 사용하는 동작 칸마다 투명 부분과 캐릭터가 있어야 합니다. 단일 사진이나 계정 링크는 지원하지 않습니다.

**기본 캐릭터로 복원**을 누르면 기본 로봇으로 돌아갑니다. 선택한 원본 파일은 보존합니다. 사용자 캐릭터는 Windows 사용자 설정에 저장되어 다음 실행 때 자동으로 표시됩니다. 다른 PC에서도 같은 설치 파일을 사용한 뒤 [설정 불러오기](#다른-pc로-설정-옮기기)로 옮기세요.

### 소리 설정

- **Codex 작업 알림 소리**는 완료·승인 요청·질문이 공유하는 설정입니다. 배너 설정과 Windows 볼륨은 유지합니다. 변경이 바로 반영되지 않으면 Codex를 완전히 종료한 뒤 다시 여세요. 알 수 없는 형식의 사용자 지정 설정은 수정하지 않습니다.
- **캐릭터 알림음**에서 작업 시작·작업 완료·작업 중단마다 로컬 WAV 또는 MP3를 선택할 수 있습니다. 처음에는 각 항목이 비어 있습니다. 지정한 파일을 미리 듣거나 선택 해제할 수 있습니다. 캐릭터 전용 음량은 25%로 시작하며 음소거도 가능합니다. 파일 하나당 최대 16 MiB, 한 번에 최대 10초만 재생합니다.
- 두 소리 설정을 모두 켜면 완료 시 소리가 두 번 날 수 있습니다. 캐릭터 소리만 쓰려면 **Codex 작업 알림 소리**를 해제합니다. 이미 시작된 작업은 프로그램이 처음 나타날 때 소리로 다시 알리지 않습니다.

### 로컬 데이터

- 앱은 현재 사용자의 `CODEX_HOME` 또는 `%USERPROFILE%\.codex`에서 세션 이벤트를 읽습니다. 대화 파일을 외부로 보내거나 이 저장소에 복사하지 않습니다. 이벤트 형식이나 앱 패키지가 바뀌면 감지에 영향을 줄 수 있습니다. 오랫동안 활동이 기록되지 않는 세션은 진행 중 집계에서 빠질 수 있습니다.
- Codex 알림음을 변경할 때만 해당 폴더의 `config.toml`에서 `[desktop]`의 `notifications-sound`를 수정합니다. 끄기 전 값은 복원용 주석에 남깁니다. 필요하면 제거 전에 메뉴에서 원래 소리로 돌려놓으세요.
- 표시 설정은 `%LOCALAPPDATA%\Codex_Buddy\preferences.json`에 있습니다. 처음에는 같은 폴더의 `pet`과 `sounds`에 캐릭터와 알림음을 보관합니다. 설정을 불러오면 `profiles` 아래 새 폴더에 저장하고 `active-profile.txt`에서 선택합니다. 이전 폴더는 자동 삭제하지 않습니다.
- 0.9.0부터는 평소 쓰는 브라우저 프로필을 사용합니다. 이전 버전의 `%LOCALAPPDATA%\Codex_Buddy\WebProfiles`에 남아 있는 로그인 정보와 방문 기록은 자동으로 가져오거나 삭제하지 않습니다. 이 폴더를 공유하지 마세요.

### 업데이트하거나 제거하기

1. 개인 설정을 내보내고 진행 중인 응답이 끝나면 초안을 저장합니다. 이전 버전에서 별도로 연 브라우저 창은 모두 닫으세요. 앱을 완전히 제거할 때는 **AI 연결**에서 직접 연결한 도구를 해제하고 [브라우저 연결도 해제](WEB.md#간편-연동과-해제)하세요. Codex 알림 소리도 원하는 설정으로 돌려놓으세요.
2. 캐릭터 메뉴에서 **종료**를 누르고 설치 폴더 `%LOCALAPPDATA%\Programs\Codex_Buddy`에서 PowerShell로 `.\Codex_Buddy_Link.exe --stop`을 실행합니다. Windows 실행 창에서 `shell:startup`을 열고 `Codex_Buddy_Link.lnk`만 삭제합니다. 설치 폴더에서 `Codex_Buddy.exe`와 `Codex_Buddy_Link.exe`를 지우고 폴더가 비면 제거합니다.
3. 업데이트할 때는 개인 설정 폴더를 남겨 두고 새 버전을 설치합니다. 기존 확장을 계속 쓰려면 웹 브라우저 연동을 선택하고 [확장 업데이트 절차](WEB.md#업데이트와-연결-확인)에 따라 0.12.0을 다시 로드하세요.

### 빌드와 검사

Windows x64, Git, .NET 10 SDK, Node.js 22 이상, Python 3.11 이상, Visual Studio Build Tools의 x64 C++ 도구와 Windows SDK가 필요합니다. 프로젝트의 NuGet 설정은 로컬 캐시로 복원합니다. 새 개발 PC라면 한 번만 다음 명령으로 필요한 팩을 준비합니다.

```powershell
dotnet restore Codex_Buddy.csproj -r win-x64 -p:SelfContained=true --source https://api.nuget.org/v3/index.json
```

| 루트에서 실행할 명령 | 결과 |
| --- | --- |
| `.\Build_AI_Task_Overlay.cmd` | 개발용 앱, 배포용 앱과 설치 프로그램을 빌드하고 기능·창·설치를 검사 |
| `.\Build_AI_Task_Overlay.cmd --setup` | 기본 빌드와 같은 절차로 런타임을 포함한 `.build\setup\AI_Task_Overlay_Setup.exe` 생성, 임시 폴더 설치 검사 |
| `.\Build_AI_Task_Overlay.cmd --lifecycle` | 실행 중인 오버레이가 없는 상태에서 호스트 시작·교체·종료 및 재실행 검사 |
| `.\_project\build\Verify_Source.ps1` | Git 이력 내 파일 경로와 민감 정보 패턴 점검 |

창 테스트는 로그인된 대화형 Windows 세션에서 실행합니다. 기본 빌드의 `--guide-test`가 만든 `.build\guide.png`, `.build\guide.controller.png`와 각각의 `.dark.png`에서 두 창의 제목 표시줄과 버튼을 포함한 전체 모습을 확인하세요. 세 언어와 세 테마의 9가지 조합, 실제 버튼 동작과 배율별 점검 방법은 [RELEASE.md](RELEASE.md)에 있습니다.

`.build\publish`의 작은 실행 파일에는 .NET 10 데스크톱 런타임이 필요합니다. 설치 파일은 `.build\portable`의 자체 포함 실행 파일과 도우미를 사용합니다.

[배포 절차](RELEASE.md#release-build)에 따라 설치 프로그램과 사용 안내, MIT 라이선스, 런타임 고지를 묶습니다. 소스와 확장 검토용 압축 파일은 같은 버전에서 생성합니다.

## 日本語

AI Task Overlay は AI の作業状況をデスクトップに表示する Windows 用アプリです。作業中・完了・中断の件数を確認でき、通知音も個別に設定できます。

[Windows x64 版をダウンロード](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip) · [SHA-256](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip.sha256) · [リリースノート](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.12.0) · [AI 連携](AI.md#日本語) · [ブラウザー連携](WEB.md#日本語) · [English](#ai-task-overlay)

1. ZIP を展開して `AI_Task_Overlay_Setup.exe` を実行します。.NET ランタイムは同梱されています。インストーラーは未署名のため、Windows が警告を表示する場合があります。
2. Chrome や Edge のバックグラウンドタブを検出する場合は、インストール時にブラウザー連携を選び、使うプロファイルごとに一度だけ拡張機能を読み込みます。
3. ステータス表示をドラッグして移動し、右クリックで設定を開きます。キャラクターをクリックすると、背後のウィンドウに入力が届きます。

あとから起動するには、展開したフォルダーで `Open_AI_Task_Overlay.cmd` を実行します。**AI コントローラー…** で言語とテーマを変更できます。ブラウザーの拡張機能はプロファイルごとに設定を保存します。

Task Pori 0.11.0 から更新する場合は、先に設定を書き出してください。アプリを終了し、インストール先の `%LOCALAPPDATA%\Programs\Codex_Buddy` で PowerShell から `.\Codex_Buddy_Link.exe --stop` を実行します。`shell:startup` の `Codex_Buddy_Link.lnk` とインストール先の `Codex_Buddy.exe`、`Codex_Buddy_Link.exe` だけを削除し、設定フォルダー `%LOCALAPPDATA%\Codex_Buddy` は残します。新版をインストールして、必要に応じて[拡張機能を再読み込み](WEB.md#更新と接続確認)します。

別の PC に移す場合は **設定を書き出す** を選び、移行先で **設定を読み込む** を選びます。画面上の座標は移行しません。設定ファイルには選んだ画像や音声が含まれるため、公開しないでください。
