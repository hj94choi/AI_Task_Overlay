# 공개 및 배포 점검

## 데스크톱 0.11.0 · 브라우저 확장 0.11.0

아래 항목은 검증 절차입니다. 실행 환경, 결과, 실행하지 못한 항목은 배포 기록에 따로 남깁니다. 합성 입력을 이용한 검사, 브라우저에서의 오프라인 재현, 실제 서비스 사용 결과를 구분합니다. 브라우저 검사는 개인 계정이나 평소 쓰는 프로필에 접근하지 않고 격리된 테스트 환경에서 진행합니다.

### 창 전체와 제목 표시줄

`--guide-test`는 별도 데스크톱에서 설치 안내와 AI 컨트롤러를 열어 최소화·최대화·복원·닫기를 검사합니다. 일반 빌드가 `.build`에 만든 전체 창 이미지를 아래 표와 대조합니다. 자체 포함 빌드에서는 파일명 앞부분이 `guide`에서 `guide-portable`로 바뀝니다.

| 창과 테마 | 한국어 | English | 日本語 |
| --- | --- | --- | --- |
| 설치 안내 · 화이트 | `guide.png` | `guide.en.png` | `guide.ja.png` |
| 설치 안내 · 다크 | `guide.dark.png` | `guide.dark.en.png` | `guide.dark.ja.png` |
| AI 컨트롤러 · 화이트 | `guide.controller.png` | `guide.controller.en.png` | `guide.controller.ja.png` |
| AI 컨트롤러 · 다크 | `guide.controller.dark.png` | `guide.controller.dark.en.png` | `guide.controller.dark.ja.png` |

버튼 그림을 지운 복사본이 검사에서 실패하는지도 확인합니다. 강조색이나 복원 기호를 검사할 때 오류가 나면 같은 폴더에 남긴 `*.hover.png` 또는 `*.restore.png`를 확인하세요.

전체 빌드는 로그인된 Windows 데스크톱에서 실행하세요. 기존 `--window-test`는 다른 프로세스의 창이 입력을 받는지 확인하므로 전체 빌드를 숨겨진 데스크톱으로 옮기면 이 검사에 실패할 수 있습니다.

- **검사 범위**　앱이 직접 만드는 모든 창에서 제목 표시줄, 창 버튼, 본문, 네 가장자리까지 한 화면에서 확인합니다. `_project\build\Build.cmd`는 `--guide-test .build\guide.png`를 호출합니다. `PrintWindow`로 캡처한 두 창의 전체 모습이 각각 새 이미지에 보이는지 확인합니다. 본문만 보이거나 빈 부분이 있으면 다시 검사합니다. 다른 앱이나 바탕 화면은 캡처하지 않습니다.
- **버튼 디자인**　`GuideFrame.cs`에서 그리는 제목 표시줄은 창과 같은 테마를 따릅니다. 100% 배율 기준으로 28 × 28px 버튼 중앙에 9px 기호를 놓고 버튼 사이 2px, 오른쪽 끝 13px를 비웁니다. 포인터를 올리거나 키보드 초점을 주면 기호만 밝은 바탕에서는 더 어둡게, 어두운 바탕에서는 더 밝게 바뀌고 배경 강조나 테두리는 생기지 않아야 합니다.
- **실제 조작**　안내 창을 최소화한 뒤 작업 표시줄로 다시 엽니다. 최대화와 이전 크기로 복원을 차례로 눌러 실제 창 상태와 위치·크기, 버튼 기호가 함께 바뀌는지 확인합니다. 제목 표시줄의 빈 곳을 두 번 클릭해 같은 동작을 확인합니다. 제목 표시줄을 끌어 옮기고 가장자리와 모서리로 크기를 조절합니다. 닫기를 누르면 안내 창만 닫히고 연동은 유지되어야 합니다.
- **키보드와 언어**　Tab과 Shift+Tab으로 버튼 간에 초점을 옮기고 Enter 또는 Space로 실행합니다. Esc와 Alt+F4로 각각 닫아 봅니다. 접근성 이름은 한국어·영어·일본어에서 최소화 / Minimize / 最小化, 최대화 / Maximize / 最大化, 닫기 / Close / 閉じる와 일치해야 합니다. 최대화하면 가운데 버튼의 이름이 이전 크기로 복원 / Restore / 元のサイズに戻す로 바뀌어야 합니다.
- **화면 배율**　100%, 125%, 150%, 200% 및 배율이 다른 화면 간 이동에서 기호와 클릭 영역이 일치하고 제목·본문·버튼이 겹치거나 잘리지 않는지 확인합니다. 이미지 검토와 실제 입력 결과를 각각 기록합니다.

### Panel design checks

Use the same Windows UI font and script fallback when switching languages. The desktop controller and setup guide share `PanelFonts` and `PanelSurface`. The extension uses the equivalent system font. Keep the overlay status surface borderless.

| Role at 100% | Expected appearance |
| --- | --- |
| Body, ordinary controls | 12 logical px (9 pt), regular |
| Primary action, service name | 12 px, semibold or nearest available emphasis weight |
| Section heading and secondary text | 15 px semibold and 11 px regular |
| Buttons and selectors | 6 px radius, 1 px neutral line, 5 px inner space plus indicator room, 28–32 px high |

Run `--guide-test` in both the normal and standalone builds. Compare the full window captures above. Check the actual typeface, text fit and spacing, corners, selection, keyboard focus, hover, press and disabled states in both palettes. The browser choice retains its native list height. The tests reject square corners, missing controls, missing edges and 10 pt or bold ordinary actions. Offscreen DPI samples check shape and interaction colors separately from physical monitor changes.

Run the Node tests below, then inspect the extension in isolated Chrome and Edge profiles. Compare computed styles against this table with the last site selected and with no selection. Check that focus and hover keep the same label position. Reopen the popup after each language and theme change.

### AI 컨트롤러와 확장 팝업

**배포 전 필수 확인**　AI 컨트롤러와 확장 팝업 **각각**에서 아래 3개 언어 × 3개 테마의 9가지 조합을 검사합니다. 매번 두 선택란이 모두 보이고 마우스와 키보드로 선택할 수 있어야 합니다. 한쪽이라도 언어나 테마 선택란이 없거나, 잘리거나, 동작하지 않으면 배포를 보류합니다.

| 언어 | 시스템 설정 따르기 | 어두운 테마 고정 | 밝은 테마 고정 |
| --- | --- | --- | --- |
| 한국어 | 시스템 | 다크 | 화이트 |
| English | System | Dark | White |
| 日本語 | システム | ダーク | ホワイト |

- **테마 전환**　새 설정의 기본값이 시스템인지 확인합니다. 격리된 테스트 환경에서 밝은 모드와 어두운 모드를 양방향으로 전환해 시스템을 선택한 경우에만 따라가는지 확인합니다. 위의 고정 테마 이미지 검사와 전환 결과를 구분해 기록합니다.
- **공유 범위**　언어를 바꾸면 앱의 상태 표시·메뉴, AI 컨트롤러와 설치 안내가 같은 언어를 사용하는지 확인합니다. 테마는 컨트롤러와 안내 창에서 확인합니다. 언어와 테마를 바꿔도 `controller.json`의 사이트·브라우저·함께 열 목록은 유지되고, 사이트 설정을 바꿔도 `language.txt`와 `appearance.txt`가 유지되어야 합니다. 앱을 재실행해 세 설정을 다시 확인합니다.

- **열기와 재실행**　한국어·영어·일본어에서 상태 표시와 알림 영역 아이콘의 최상위 메뉴, 확장 설치 안내, `Codex_Buddy.exe --controller`로 각각 엽니다. 이미 열린 창이 있으면 다시 표시하고, 창을 열기만 해서는 사이트를 실행하지 않아야 합니다. 버튼 이름과 안내 문구를 [WEB.md](WEB.md)와 대조합니다.
- **선택과 저장**　임시 설정 폴더와 모의 실행 함수를 사용합니다. 사이트마다 브라우저를 다르게 선택하고 단일 실행과 함께 열기를 검사합니다. 체크한 사이트만 지정한 브라우저로 한 번씩 열리고 선택이 없으면 함께 열기 버튼이 비활성화되어야 합니다. 컨트롤러를 닫고 다시 실행해 최근 선택, 사이트별 브라우저, 함께 열 목록이 유지되는지 확인합니다. 저장 실패, 손상된 `controller.json`, 선택한 브라우저가 없는 경우도 확인합니다.
- **허용 주소**　앱과 팝업 모두 `https://chatgpt.com/`, `https://gemini.google.com/app`, `https://claude.ai/new`만 열도록 대조합니다. 임의 주소나 실행 경로가 설정 파일, 명령줄, 팝업 저장값을 통해 사용되지 않아야 합니다. 사이트 열기에는 확장 연결이 필요하지 않으며, 버튼 색상이나 연결 상태는 로그인 또는 구독 여부를 뜻하지 않습니다.
- **팝업**　세 언어에서 각 링크가 현재 프로필의 새 탭을 대상으로 하는지 확인합니다. 팝업을 닫고 다시 열었을 때 마지막 사이트와 언어, 테마가 유지되고 다른 프로필과 데스크톱 설정에 영향을 주지 않아야 합니다. 호스트 연결에 실패해도 사이트를 열 수 있어야 합니다. 모의 검사에서는 링크 대상과 요청만 확인하고 로그인하지 않습니다.

### 웹·설치 점검

- **설치 선택**　설치기의 `--test-install-dialog`는 확인창만 표시합니다. 기본값은 미선택이며, 설치 동의 시 미선택 0·선택 10, 취소 2, 확인창 표시 실패 3을 구분합니다. `--self-test`에서 미선택 시 기존 웹 설정이 유지되고, 선택한 경우에만 도우미 시작 후 `--browser-enable`이 한 번 호출되는지 확인합니다. 준비에 성공하면 캐릭터를 열지 않아도 마지막 질문 뒤에 `--browser-guide`를 한 번 엽니다. 준비나 안내 실행에 실패해도 앱 설치는 유지하고 수동 재시도 방법을 표시해야 합니다.
- **설치 안내**　[웹 연결 안내](WEB.md)의 한국어·영어·일본어 메뉴를 실제 UI와 대조합니다. Windows 배율에 따라 안내가 잘리지 않아야 합니다. **Chrome 주소 복사**와 **Edge 주소 복사**는 각각 `chrome://extensions/`와 `edge://extensions/`만 복사하고 브라우저를 자동으로 열지 않아야 합니다. 해당 브라우저에서 **Ctrl+T → Ctrl+V → Enter**로 확장 관리 화면을 엽니다. 개발자 모드와 확장 로드는 사용자가 직접 승인합니다. 폴더를 끌어 놓는 방법과 **경로 복사 → Load unpacked** 방법을 각각 확인합니다. 설치 프로그램과 앱이 브라우저의 프로필, 로그인 정보, 정책, 열려 있는 채팅 탭을 임의로 변경하지 않는지 확인합니다.
- **기존 사용자**　`--web-window`는 인수에 관계없이 종료 코드 2를 반환하고 창이나 별도 프로필을 만들지 않아야 합니다. 기존 `WebProfiles` 데이터가 그대로 남는지 확인합니다. 원본 확장 0.6.0, 0.9.0, 0.10.0, 0.10.1, 0.10.2를 각각 같은 폴더에서 0.11.0으로 갱신하고, 저장 실패 시 원래 파일로 복구해야 합니다. 수정한 파일, 알 수 없는 추가 파일, 링크 및 다른 호스트 등록은 덮어쓰지 않습니다. 기존 확장을 한 번 다시 로드하거나 브라우저를 재시작한 후 이전과 같은 확장 ID, 새 버전, 팝업의 **다시 확인** 결과를 확인합니다.
- **연결과 모드 전환**　호스트 등록, 해당 브라우저의 실제 연결, 채팅 탭의 작업 감지를 각각 확인합니다. 기존 간편 연동은 확장 준비만으로 꺼지지 않아야 합니다. 설치·업데이트 직후의 자동 연결 확인, 팝업의 수동 확인, 최초 유효한 작업 시작 신호로 전환되는 경우를 각각 검사합니다. 잘못된 출처·형식이나 시작 없는 종료 신호로 전환되지 않아야 합니다. 간편 연동을 수동으로 켜면 확장 감지를 일시 중지하고, 로컬 연결을 해제하면 추가 전달을 중단해야 합니다.
- **탭과 개인정보**　`node --test _project/browser/Detect.test.cjs _project/browser/Worker.test.cjs`로 사이트·언어별 중지 버튼, 잘못된 발신자와 데이터, 탭 종료를 검사합니다. 격리된 Chrome과 Edge에서 두 작업을 겹쳐 실행하고 탭 전환, 백그라운드 완료, 직접 중지, 새로고침, 탭 닫기와 중복 방지를 확인합니다. 세 HTTPS 사이트의 최상위 페이지만 허용하고, 응답 상태 신호에 서비스명·임의 ID·상태만 포함해야 합니다. 대화, 주소, 제목, 쿠키, 로그인 정보, 브라우저 프로필을 검사 기록이나 배포물에 포함하지 않습니다.
- **간편 연동**　앱의 `--test`에서 WebMonitor 상태 전이를, LinkTest의 `--web`에서 로그인 시 실행과 종료를 검사합니다. 탭 전환만으로 중단되거나 접근성 조회 실패만으로 완료되지 않아야 합니다. 원래 탭 복귀, 탭·창 닫기, 30분 연속 숨김 시 추적 종료를 확인합니다. 시간 경과는 합성 시계로 검사할 수 있습니다.

## Release build

Use a full checkout at the reviewed commit. Follow [the build prerequisites](README.md#빌드와-검사) and prepare Pillow for the reference check. On the 96 DPI reference desktop, set $env:AGENT_CORE to a verified Agent Core checkout supporting both desktop and design validation. From PowerShell in the repository, choose an unused output folder outside the source tree.

~~~
.\Build_Task_Pori.cmd --setup
python -I -B .\_project\build\Check_Design.py
python -I -B .\_project\build\Package_Release.py ..\Task_Pori-v0.11.0 --core "$env:AGENT_CORE\Tools\core.py"
~~~

Stop on any failure. The normal build runs browser and packaging tests, generates the robot icon from code, checks the runtime resources and both app builds, and exercises installer extraction. The AI controller and browser setup guide each require minimize, maximize, restore and close checks in [Desktop_Windows.json](Desktop_Windows.json). The passive sprite and status panel have no title bar. Windows supplies native file pickers and message boxes. Check all four sides of the status panel separately. Compare both full windows against [Design_Reference.json](Design_Reference.json) and inspect the product title and folder label manually.

For releases, pass the verified Core tool to the packaging command. It checks desktop and design results, runs the source history scan, matches the tested binaries and robot icons to the installer, and reads the runtime notices from the resolved packages. Reopen all three archives and check their SHA-256 sidecars. Publish only the Windows ZIP with its checksum for ordinary users. The source and extension archives support independent review. Never upload a settings export or a local build folder.

Keep the existing Windows IDs and extension key on upgrades. Back up custom media using the settings menu first. After upgrading, import personal settings or select a local sheet in the character menu. Confirm that a fresh user sees the built-in robot. The build never needs access to those files.

## 배포 파일

- `Task_Pori-v0.11.0-windows-x64.zip`에는 다음 10개 파일만 넣습니다. 설치 프로그램은 개인 리소스가 없는 빌드에서 만듭니다. 압축을 다시 풀어 경로, 파일 수, 원본과의 해시 일치를 확인합니다.
  - `Task_Pori_Setup.exe`, `Open_Task_Pori.cmd`, `Invoke_BuddyTask.ps1`
  - `README.md`, `AI.md`, `WEB.md`
  - `LICENSE`, `LICENSE-DotNet.txt`, `THIRD-PARTY-NOTICES.txt`, `LICENSE-WindowsDesktop.txt`
- `Task_Pori-v0.11.0-extension.zip`은 별도 검토용 파일입니다. `manifest.json`, `worker.js`, `detect.js`, `status.html`, `status.css`, `status.js` 6개를 앱 내장본과 대조하고 검토용 ZIP에만 일곱 번째 파일로 프로젝트의 `LICENSE`를 추가합니다. 버전은 0.11.0, 확장 ID는 `gdgbjnlanjoaakemigmlkjdilcmnepjj`, 호스트는 `com.codex_buddy.web`입니다. 확장 ID, 호스트 허용 목록과 `nativeMessaging` 권한을 확인합니다. 사용자 설치에는 앱이 준비한 폴더를 사용합니다. 검토용 ZIP은 직접 설치용으로 안내하거나 스토어에 게시하지 않습니다.
- `Task_Pori-v0.11.0-source.zip`은 검토한 커밋에서 만듭니다. `Browser/manifest.json`과 BrowserLink의 기대 버전, 프로젝트 버전을 대조합니다. 향후 스토어 게시를 검토한다면 별도로 발급되는 ID, 호스트 허용 목록, 심사와 개인정보 공지 요건을 다시 확인합니다.

공개 범위와 배포 권한은 저장소 소유자가 결정합니다. 공개 저장소로 전환하는 작업과 별도 파일을 배포하는 작업은 각각 확인합니다. 프로젝트 코드는 [MIT 라이선스](LICENSE)로 제공합니다. 라이선스와 저작권 고지를 유지합니다. .NET과 Windows Desktop 런타임에는 해당 버전의 라이선스와 제3자 고지를 함께 제공합니다. 사용자 이미지와 음원은 별도 권리가 필요한 개인 데이터입니다.

## 소스 검토

1. `git diff --cached --check`와 `git diff --cached`로 파일명과 실제 내용을 검토합니다. `.\_project\build\Verify_Source.ps1 -Index`로 스테이징한 파일을 검사합니다.
2. 전체 이력이 있는 복제본에서 `.\_project\build\Verify_Source.ps1`로 로컬 참조에서 도달할 수 있는 커밋을 검사합니다. 얕은 복제본에서는 이력 검사가 중단되며 `-Index`로 스테이징한 파일만 검사할 수 있습니다. 출력에서 검사 범위와 파일 수를 확인하세요. 계정 정보, 로컬 경로, 인증 자료, 세션 내용, 개인 이미지·음원·아이콘, 설치본, 주석·커밋 작성자 이메일도 직접 확인합니다.
3. 원격 저장소의 브랜치·태그와 이력, 이슈·PR·댓글, 릴리스, 빌드 기록·첨부 파일, 위키를 확인합니다. 공개에 부적합한 내용이 발견되면 전환을 보류합니다. 공개 여부는 직접 변경하기 전까지 유지합니다.

## 재현 및 검증

- 개인 파일이 전혀 없는 새 체크아웃에서 `.\Build_Task_Pori.cmd --setup`을 실행합니다. 기본 로봇이 표시되어야 합니다. 이번 빌드에서 생성한 기본 로봇 미리보기와 설치 파일만 확인합니다.
- 앱의 `--test`와 `--badge-preview <png>`로 기본 로봇과 한국어·영어·일본어의 상태 표시를 검사합니다. 왼쪽·오른쪽·위·아래에서 단일 상태와 2~3행 복합 상태를 확인합니다. 작은 크기와 높은 배율에서 상태명, 색과 모양이 다른 아이콘, 단위 없는 숫자와 100건 이상의 `99+` 표시가 겹치거나 잘리지 않아야 합니다. 상태 수에 따라 글자를 줄이지 않고 테두리나 하이라이트가 없어야 합니다.
- `--window-test`에서 작업 중, 완료, 복합 상태의 불투명한 캐릭터 부분이 뒤쪽 창으로 입력을 전달하는지 확인합니다. 상태 표시만 이동과 메뉴를 받으며 하위 메뉴 안쪽 클릭, 바깥 클릭, Esc, 앱 전환, 재열기, 드래그를 검사합니다. 화면 가장자리의 위치 보정과 알림을 지운 후 캐릭터 기준점 복원, 고정 해제 후 숨기기·다시 표시, 방향 저장과 재시작도 확인합니다.
- 깨끗한 세션에서 `.\Build_Task_Pori.cmd --lifecycle`로 시작·교체·종료를 확인합니다. 설치기의 `--self-test`는 임시 위치에서 두 번 설치를 준비하고 실행 파일의 실제 바이트와 바로 가기 대상을 확인합니다. 별도 PC에서 처음 실행하는 검사는 따로 기록합니다.
- 설정 이전 검사는 보내는 쪽 원본을 지운 뒤 새 사용자 폴더에서 가져오기와 재실행을 확인합니다. 손상된 파일이나 저장 실패가 기존 캐릭터·음원에 영향을 주지 않아야 합니다. 개인용 `.buddy` 파일은 모든 배포본에서 제외합니다.
- 화면 좌표, 언어, 테마 또는 컨트롤러 설정만 바꿔 내보낸 파일이 이전과 동일한지 확인합니다. 0.8.0~0.11.0의 V3 파일은 크기·고정·동작 줄이기·Codex 소리·상태 표시 방향을 복원합니다. V2(0.5.0~0.7.0)는 받는 PC의 방향을 유지하고, V1(0.4.0)은 다섯 설정 모두 유지해야 합니다. 모든 형식에서 캐릭터 좌표, 언어, 테마, AI 연결, 컨트롤러 설정, 확장 팝업 설정, 브라우저 프로필과 로그인 정보는 해당 PC에 그대로 남아야 합니다.
- 외부 AI 연결은 테스트 폴더의 합성 설정에서 등록·해제·충돌을 확인합니다. 예시 JSON을 실제 실행 파일의 표준 입력으로 전달해 각 이벤트의 수신을 확인합니다. 모의 검사와 실제 서비스 사용 결과는 구분합니다.
- 릴리스가 필요하면 코드에 대한 라이선스 방침과 포함된 런타임 등의 재배포 조건·고지 파일을 검토합니다. 앱에서 캐릭터를 선택해도 그 캐릭터의 배포 권한이 생기지 않습니다. 사용자 제공 콘텐츠는 저장소와 공개용 빌드에서 제외합니다.
- 버전은 프로젝트 파일에서 읽고 README의 파일명을 맞춥니다. 소스는 검토한 커밋에서 `git archive`로 내보냅니다. 동일한 이름의 이전 배포본을 교체하지 않습니다. 배포 파일별로 파일명 끝에 `.sha256`을 붙여 해시를 제공합니다.
