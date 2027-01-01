# AI Task Overlay release checklist

Desktop 0.13.2 · Browser extension 0.13.2 · [Release v0.13.2](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.13.2)

Give Windows users the [Windows ZIP and its SHA-256 file](#release-archives). The app includes the browser extension. The other two archives are for review.

Record the environment, results and skipped checks for each release. Distinguish synthetic tests, offline browser tests and live service use. Use isolated browser profiles without personal accounts.

## Public pages and downloads

Run the [Core public release check](https://github.com/hj94choi/Agent_Core/blob/main/QUICKSTART.md#verify-a-public-application-release) against the final release notes and the directory containing the Windows archive. Supply the actual repository description. Repeat with the published text and downloaded files before closing the release.

    python -I -B <core>/Tools/core.py public-release --repo . --notes <notes.md> --repository hj94choi/AI_Task_Overlay --version v0.13.2 --asset AI_Task_Overlay-v0.13.2-windows-x64.zip --description "<repository description>" --purpose overlay --artifacts <directory>

- Open the repository home page and release page as a new visitor. Check that the description, first steps, download instructions and release notes start in English. Keep translations in labeled language sections or guides. Follow each language link to its intended destination and check the way back.
- Follow the README download link to the intended release. Compare the `v0.13.2` tag, Windows ZIP name and checksum filename with the actual assets. Verify the downloaded ZIP against its checksum. Check that the installation guide matches the extracted files.
- Follow links to the AI, browser and build guides from the repository. Check that links intended for offline use also work after extraction. Compare localized menu names with the app. Keep the default instructions in one language.

### Motion preview

Keep the three introductions in sync. Check the release link, first frame, localized descriptions and playback at narrow and wide widths. Use the default kitten and synthetic counts for the animation. Generate both previews from the tested build after an artwork or timing change. FFmpeg is needed only to encode the GIF.

~~~powershell
.\.build\portable\Codex_Buddy.exe --preset-preview .build\Presets.png | Out-Null
.\.build\portable\Codex_Buddy.exe --motion-preview .build\motion.png | Out-Null
ffmpeg -framerate 10/47 -i .build\motion.png -vf "untile=1x47,split[a][b];[a]palettegen[p];[b][p]paletteuse=dither=none" -loop 0 docs/assets/AI_Task_Overlay.gif
git hash-object .build/Presets.png docs/assets/AI_Task_Overlay.gif
~~~

Inspect all four states, the two jumps and the wave. Compare the preset preview with the A–D menu order. Review both files for personal data. Copy the reviewed `.build/Presets.png` to `docs/assets/Presets.png` and register the reviewed Git blob IDs for their respective paths in `Verify_Source.ps1`. Preserve reviewed IDs for history. The GIF must fit within 2 MiB. Run `python -I -B _project/build/Test_Package.py` and check links and playback in the extracted Windows ZIP offline.

## Source review

1. Review names and content with `git diff --cached --check` and `git diff --cached`. Run `.\_project\build\Verify_Source.ps1 -Index` for staged files.
2. In a full clone, run `.\_project\build\Verify_Source.ps1` to inspect commits reachable from local refs. A shallow clone supports the staged check only. Read the reported scope and file count. Check account details, local paths, credentials, session contents, personal images, sounds, icons, installed files, comments and commit author emails manually.
3. Before changing visibility, inspect remote branches, tags, history, issues, pull requests, comments, releases, build logs, attachments and the wiki. Resolve anything unsuitable for public distribution first. Repository visibility and release publication are separate actions.

## Release build

Use a clean, full checkout of the reviewed commit without personal files. Follow [Build and verify](../README.md#build-and-verify) and prepare Pillow for the reference check. On the 96 DPI reference desktop, set `$env:AGENT_CORE` to a verified Agent Core checkout with desktop and design validation. Run the following commands in PowerShell from the repository root. Choose an unused output directory outside the source tree. Stop on any failure.

~~~powershell
.\Build_AI_Task_Overlay.cmd --setup
python -I -B .\_project\build\Check_Design.py
python -I -B .\_project\build\Package_Release.py ..\AI_Task_Overlay-v0.13.2 --core "$env:AGENT_CORE\Tools\core.py"
~~~

Use a signed-in, interactive Windows desktop. The full build includes `--window-test`, which checks input received by another process. Moving the entire build to a hidden desktop can cause that check to fail.

The setup build runs browser and packaging tests, generates the cat icon from code, checks runtime resources and both app builds, and exercises installer extraction. Inspect the cat previews and installer from this run. The packaging command uses the supplied Core tool for desktop and design checks. It scans source history, compares the installer with the tested executables and cat icons, and reads runtime notices from the resolved packages.

Check the theme and language dropdowns, the three browser selectors and the seven live theme transitions against [Desktop_Interactions.json](../Desktop_Interactions.json). Run `python -I -B "$env:AGENT_CORE\Tools\core.py" verify --repo . --desktop-interactions --design` and require both desktop and interaction checks to pass. The fixture sends system theme events to the running test window using an isolated preference source. It leaves the host theme unchanged.

Check minimize, maximize, restore and close for both windows in [Desktop_Windows.json](../Desktop_Windows.json). Compare the full windows with [Design_Reference.json](../Design_Reference.json). Inspect the product title and folder label manually. The passive character and interactive status panel have no title bar. Windows supplies native file pickers and message boxes. Check all four status panel positions separately.

## Release archives

Read the version from the project file and compare the filenames with the README. Reopen all three archives and check paths, file counts and contents against the originals. Verify each checksum in the file named by appending `.sha256` to the full ZIP filename. Keep existing releases intact.

### Windows download

Publish only `AI_Task_Overlay-v0.13.2-windows-x64.zip` and `AI_Task_Overlay-v0.13.2-windows-x64.zip.sha256` for ordinary users. Keep previous releases, including v0.13.1, v0.13.0 and v0.12.0, intact. The Windows ZIP includes 18 files, with all nine guides at the archive root.

| Purpose | Files |
| --- | --- |
| Setup and launch | `AI_Task_Overlay_Setup.exe`, `Open_AI_Task_Overlay.cmd`, `Invoke_BuddyTask.ps1` |
| Guides | README, AI and WEB in English (.md), Korean (.ko.md) and Japanese (.ja.md) |
| Character previews | `docs/assets/AI_Task_Overlay.gif`, `docs/assets/Presets.png` |
| Licenses and notices | `LICENSE`, `LICENSE-DotNet.txt`, `THIRD-PARTY-NOTICES.txt`, `LICENSE-WindowsDesktop.txt` |

### Review archives

- `AI_Task_Overlay-v0.13.2-extension.zip` contains the six files embedded in the app and a seventh file, the project `LICENSE`. Compare `manifest.json`, `worker.js`, `detect.js`, `status.html`, `status.css` and `status.js` with the embedded copies. Verify version `0.13.2`, extension ID `gdgbjnlanjoaakemigmlkjdilcmnepjj`, host `com.codex_buddy.web`, the host allowlist and the `nativeMessaging` permission. Users load the folder prepared by the app. Keep the review ZIP out of installation instructions and store submissions.
- `AI_Task_Overlay-v0.13.2-source.zip` comes from `git archive` at the reviewed commit. Compare `Browser/manifest.json`, the version expected by `BrowserLink` and the project version. For any future store submission, recheck the issued extension ID, host allowlist, review requirements and privacy disclosures.

Keep the [MIT license](../LICENSE) and copyright notice with the project code. Check redistribution terms and include the licenses and third-party notices for the bundled .NET and Windows Desktop versions. Selecting a character in the app grants no redistribution rights. Keep user artwork, audio and settings exports out of Git and all archives. Never upload a loose installer or local build directory.

## Windows and title bars

`_project\build\Build.cmd` runs `--guide-test .build\guide.png`. This test opens the browser setup guide and AI controller on a separate desktop. It checks minimize, maximize, restore and close. Review the new `PrintWindow` captures under `.build`. For the self-contained build, replace the `guide` filename prefix with `guide-portable`.

| Window and theme | English | Korean | Japanese |
| --- | --- | --- | --- |
| Setup guide, White | `guide.en.png` | `guide.png` | `guide.ja.png` |
| Setup guide, Dark | `guide.dark.en.png` | `guide.dark.png` | `guide.dark.ja.png` |
| AI controller, White | `guide.controller.en.png` | `guide.controller.png` | `guide.controller.ja.png` |
| AI controller, Dark | `guide.controller.dark.en.png` | `guide.controller.dark.png` | `guide.controller.dark.ja.png` |

- Inspect the entire title bar, buttons, body and four edges of each app window. Repeat incomplete or blank captures. Exclude other apps and the desktop. Confirm that a copy with erased button symbols fails the check. For hover or restore symbol failures, inspect `*.hover.png` or `*.restore.png` in the same folder.
- Check that [GuideFrame.cs](../_project/src/UI/GuideFrame.cs) follows the window theme. At 100% scaling, each 28 × 28 px button centers a 9 px symbol. Allow 2 px between buttons and 13 px at the right edge. On hover or keyboard focus, only the symbol changes. It darkens on light backgrounds and brightens on dark ones. Check for unwanted borders or background highlights.
- Minimize the window, reopen it from the taskbar, maximize it and restore it. Verify the actual state, position, size and symbol. Double-click a blank title bar area to toggle maximization. Drag the title bar and resize from edges and corners. Closing the guide should leave the browser connection intact.
- Move focus with Tab and Shift+Tab. Activate controls with Enter or Space. Test Esc and Alt+F4 separately. Check accessible names against the table below. When maximized, the middle button changes to Restore.
- Check 100%, 125%, 150% and 200% scaling and move between displays with different scaling. Confirm that symbols align with hit targets and nothing overlaps or clips. Record visual review and actual input results separately.

| English | Korean | Japanese |
| --- | --- | --- |
| Minimize | 최소화 | 最小化 |
| Maximize | 최대화 | 最大化 |
| Restore | 이전 크기로 복원 | 元のサイズに戻す |
| Close | 닫기 | 閉じる |

## Panel design checks

Use the same Windows UI font and script fallback when switching languages. The desktop controller and setup guide share `PanelFonts` and `PanelSurface`. The extension uses the equivalent system font. Keep the overlay status surface borderless.

| Role at 100% | Expected appearance |
| --- | --- |
| Body, ordinary controls | 12 logical px (9 pt), regular |
| Primary action, service name | 12 px, semibold or nearest available emphasis weight |
| Section heading and secondary text | 15 px semibold and 11 px regular |
| Buttons and selectors | 6 px radius, 1 px neutral line, 5 px inner space plus indicator room, 28–32 px high |

Run `--guide-test` in both the normal and standalone builds. Compare the full window captures above. Check the actual typeface, text fit and spacing, corners, selection, keyboard focus, hover, press and disabled states in both palettes. Keep the edge width and label position fixed during interaction. Use fill for selected menu rows, hover and press. Verify keyboard cues independently. Hover the folder actions and shortened sound names to check their full values. The browser choice retains its native list height. The tests reject square corners, missing controls, missing edges and 10 pt or bold ordinary actions. Offscreen DPI samples check shape and interaction colors separately from physical monitor changes.

Run the Node tests below, then inspect the extension in isolated Chrome and Edge profiles. Compare computed styles against this table with the last site selected and with no selection. Check that focus and hover keep the same label position. Reopen the popup after each language and theme change.

## AI controller and extension popup

Test all nine combinations on **each** surface before release. Confirm that the **Theme** dropdown precedes **Language**. Open both lists with the mouse and keyboard, check that every option is readable, then change one setting at a time. Confirm the other setting stays unchanged.

| Language | Follow system | Fixed dark | Fixed light |
| --- | --- | --- | --- |
| English | System | Dark | White |
| Korean | 시스템 | 다크 | 화이트 |
| Japanese | システム | ダーク | ホワイト |

- Check that fresh settings default to System. In isolation, switch the system theme in both directions. Only System should follow. Record live switching separately from fixed-theme screenshots.
- Check the language across the status panel, menus, controller and setup guide, and the theme in both windows. Changing either must preserve the site, browser and group selections in `controller.json`. Changing those selections must preserve `language.txt` and `appearance.txt`. Restart and recheck all three files.
- In each language, open the controller from the top-level status and tray menus, the extension setup guide and `Codex_Buddy.exe --controller`. Reuse an open window without launching a site. Compare labels and instructions with [the browser guide](WEB.md).
- Use a temporary settings folder and simulated launches. Assign different browsers to sites. Test single and group launches. Open each checked site once in its selected browser. Disable the group action when none are checked. Reopen the controller and verify the last selection, browser choices and group list. Test failed saves, damaged `controller.json` and a missing browser.
- Both surfaces may open only `https://chatgpt.com/`, `https://gemini.google.com/app` and `https://claude.ai/new`. Reject arbitrary URLs and executable paths in settings, command arguments and popup storage. Site opening works independently of extension connectivity. Button colors and connection state reveal nothing about login or subscription status.
- In each language, verify that popup links target a new tab in the current profile even if the host connection fails. Reopen the popup and check that the last site, language and theme persist within that profile. Other profiles and desktop settings must remain unchanged. In simulated tests, inspect destinations and requests without signing in.

## Browser and installer checks

- Run the installer with `--test-install-dialog` to display only the prompt. Check that the option starts unchecked. Expected exit codes are 0 for accepted and unchecked, 10 for accepted and checked, 2 for cancel and 3 for prompt failure. In `--self-test`, declining the option preserves existing web settings. Accepting it calls `--browser-enable` once after the helper starts. On success, open `--browser-guide` once after the final prompt even if the character stays closed. If setup or the guide fails, keep the app installed and show manual retry instructions.
- Compare [the browser guide](WEB.md) with menus in all three languages. Check for clipping at different Windows scales. The Chrome and Edge address buttons copy only `chrome://extensions/` and `edge://extensions/` respectively without opening the browser. In the selected browser, use Ctrl+T, Ctrl+V, Enter. The user enables developer mode and approves loading the extension. Test both dragging the folder and copying its path to Load unpacked. Preserve browser profiles, sign-ins, policies and open chats.
- `--web-window` must return 2 for all arguments without opening a window or creating a profile. Preserve existing `WebProfiles` data. Upgrade unmodified extension versions 0.6.0, 0.9.0, 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0, 0.13.0 and 0.13.1 in place to 0.13.2. Restore originals after failed writes. Preserve edited files, unknown files, links and other host registrations. Reload once or restart the browser. Confirm the original ID, new version and popup recheck result.
- Verify host registration, actual browser connectivity and task detection separately. Preparing the extension alone must leave simple tracking enabled. Test handover after the automatic install or update check, the manual popup check and the first valid start event. Reject invalid origins, malformed events and completion without a start. Manually enabling simple tracking pauses extension tracking. Disconnecting the local link stops further forwarding.
- Run `node --test _project/browser/Detect.test.cjs _project/browser/Worker.test.cjs` to check stop buttons by site and language, invalid senders and payloads, and tab closure. In isolated Chrome and Edge profiles, overlap two tasks. Check tab switching, background completion, manual stop, reload, tab closure and duplicate suppression. Allow only top-level pages on the three HTTPS sites. Status messages carry only the service, random ID and state. Exclude chats, URLs, titles, cookies, credentials and browser profiles from test records and archives.
- In Korean ChatGPT, check that the **생성 중단하기** button starts tracking. Switch to another tab while the response streams. Verify that the overlay shows completion before returning to the chat. Repeat with another app in the foreground.
- Test simple tracking transitions with the app's `--test` and sign-in startup and shutdown with LinkTest's `--web`. Switching tabs alone must keep tracking active. An accessibility failure alone must never signal completion. Check returning to the tab, closing a tab or window and ending tracking after 30 consecutive minutes hidden. A simulated clock can cover the timeout.

## Overlay, upgrades and settings

- Check the synthetic `--badge-preview` sheet and run `--window-test` in both builds. For all four status positions, verify that the bar and label show the remaining percentage. When a task finishes, the meter must stay in place with no extra row or percentage change notice. Verify the menu shows window totals and available task tokens. Dismiss the alert and confirm the totals remain and task tokens clear. Check overlaps, resets and the status-only fallback with synthetic sessions in all three languages.

- Check migration from AI Task Overlay 0.13.1, 0.13.0, 0.12.0 and Task Pori 0.11.0. Preserve the Windows IDs, executable names, startup shortcut, controller preferences, native host and extension key. Back up custom media from the settings menu first. Confirm a selected custom sprite sheet stays active after the upgrade. A new user should see the cream kitten without supplying personal files.
- In both the panel and tray menus, switch among the four presets and check the selection after restart and transfer. Verify a custom PNG still loads and the default restores the kitten. Confirm that switching characters leaves the selected sound clips intact.
- Run `--test` and `--badge-preview <png>` for the cat and status panel in all three languages. Check left, right, top and bottom placement with one, two and three rows. At small sizes and high scaling, verify readable labels, icons distinguishable by shape and color, unitless counts and `99+` for 100 or more. Check for overlap, clipping, font shrinkage, borders and highlights.
- Run `--window-test` with active, completed and combined states. Click through opaque character pixels to the underlying window. Only the status panel accepts dragging and menu input. Test submenu clicks, outside clicks, Esc, app switching, reopening and dragging. Check screen-edge correction, anchor restoration after clearing notifications, hiding and showing after unpinning, and placement after restart.
- Run `.\Build_AI_Task_Overlay.cmd --lifecycle` in a clean session to check startup, replacement and shutdown. The installer's `--self-test` stages installation twice in a temporary location and checks executable bytes and shortcut targets. Record first use on another PC separately.
- Use disposable transfer fixtures. Remove the sending copies after export, import into a fresh user folder and restart. Damaged files or failed saves must leave existing artwork and sounds intact. Exclude `.buddy` exports from every distribution.
- Change only coordinates, language, theme or controller settings and compare the exported bytes with the previous export. They should match. V3 files from 0.8.0–0.13.2 restore size, always on top, reduced motion, Codex sound and panel placement. V2 files from 0.5.0–0.7.0 keep the receiving PC's placement. V1 files from 0.4.0 keep all five local choices. For every format, coordinates, language, theme, AI connections, controller and popup settings, browser profiles and sign-ins stay local.
- Test external AI registration, removal and conflicts with synthetic settings in a test folder. Send example JSON to the executable's standard input and check receipt of each event. Record simulated and live service results separately.
