# AI Task Overlay

AI Task Overlay shows the status of your AI tasks on your Windows desktop. Keep working in another app and see when a task finishes or stops.

**[Download for Windows x64 · v0.13.2](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.13.2/AI_Task_Overlay-v0.13.2-windows-x64.zip)** · [SHA-256](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.13.2/AI_Task_Overlay-v0.13.2-windows-x64.zip.sha256) · [Release notes](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.13.2)

[한국어](docs/README.ko.md) · [日本語](docs/README.ja.md) · [AI connections](docs/AI.md) · [Browser setup](docs/WEB.md#english) · [Build from source](#build-and-verify)

![A cream kitten blinks while idle, types on a laptop while working, jumps and waves when done, and shakes its head when stopped.](docs/assets/AI_Task_Overlay.gif)

The default kitten types while a task runs, jumps twice and waves when it finishes, and shakes its head if it stops. [Choose from four characters](#customize-the-overlay).

## Get started

1. Extract the ZIP and run `AI_Task_Overlay_Setup.exe`. Show the character during setup or launch it later with `Open_AI_Task_Overlay.cmd`.
2. Drag the **status panel** to move the character. Right-click it for settings. Clicks on the character pass through to the window behind it.
3. To track background tabs, choose **Browser integration** in setup and [load the extension](docs/WEB.md#english) once per Chrome or Edge profile.

Setup installs the app for your Windows account, includes the .NET runtime and adds a startup shortcut for the helper. Windows may warn you because the installer is unsigned.

Already using AI Task Overlay 0.13.1, 0.13.0, 0.12.0 or Task Pori 0.11.0? [Follow the upgrade steps](#upgrade-or-remove) first. Setup leaves older installations in place.

<details>
<summary>Verify the download in PowerShell</summary>

Save the ZIP and its SHA-256 file in the same folder. Run this command there before extraction. A result of `True` means the ZIP matches the published checksum.

```powershell
$file = 'AI_Task_Overlay-v0.13.2-windows-x64.zip'
(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -eq ((Get-Content -LiteralPath "$file.sha256" -Raw) -split '\s+')[0]
```

</details>

## Connect an AI tool

| Where you work | How to connect |
| --- | --- |
| Codex desktop from the Microsoft Store | Open Codex. The helper starts the overlay automatically. It closes with Codex unless another tracked task is active. |
| Claude Code, Gemini CLI or GitHub Copilot | Right-click the status panel and choose **AI connections**. See [supported events and limitations](docs/AI.md). |
| ChatGPT, Gemini or Claude on the web | Use **AI controller…** to open the official site in your browser. For background updates, [connect the extension](docs/WEB.md#english). |
| Ollama or another command-line tool | Run a task with the included [PowerShell helper](docs/AI.md). |

Browser detection estimates progress from the stop button. The extension sends the service, a random task ID and the state to the local app. Simple detection starts tracking only in a selected tab. A site redesign or a sleeping tab can delay or prevent an update.

## Customize the overlay

Right-click the status panel or the notification area icon and choose **Character presets**. New installations start with **A · Cream kitten**. Upgrading keeps your selected custom PNG.

![Four built-in characters, from left to right, a cream kitten, a rabbit with a star clip, a mint robot and a red panda.](docs/assets/Presets.png)

**A · Cream kitten** · **B · Star rabbit** · **C · Mint robot** · **D · Red panda**

Your selection stays in place after you restart. Choose **A** to switch back to the kitten.

Click the status panel to clear completed and stopped alerts. Use **Status position** to place the panel above, below or on either side of the character. Adjust **Character size**, **Always on top** and **Reduce motion** independently.

- **Change character…** accepts a transparent PNG sprite sheet you have permission to use. Use 8 columns and 9 or 11 rows of 192 × 208 px cells, up to 20 MiB. Each used cell must contain both visible and transparent pixels. **Restore default character** brings back the kitten.
- **Character sounds** lets you pick local WAV or MP3 files for start, completion and interruption. Clips are limited to 16 MiB and play for up to 10 seconds. The starting volume is 25%.
- **Codex task sounds** controls Codex notifications for completion, questions and approval requests together. Turning it off preserves the banner setting. Restart Codex if the change takes time to apply. If both sound options are enabled, a completion may play twice.

### Language and theme

The **AI controller** and **extension popup** each show two dropdowns. **Theme** comes first (System, Dark or White), followed by **Language** (Korean, English or Japanese). The menu and status panel use the selected language. You can also right-click the status panel and choose **Language**. Hover over a folder action in the setup guide or a shortened sound name in the menu to see its full value. The setup guide follows the app. Each browser profile saves its popup settings separately from the desktop app. Sign-in stays in the browser.

### Settings transfer

On your current PC, choose **Export settings…**. Transfer the `.buddy` file privately. Install the Windows ZIP on the other PC, choose **Import settings…**, review the changes and apply them. A current `.buddy` file carries the character, sound clips, volume, size, pinning, reduced motion, panel position and Codex sound switch. Screen coordinates, language, theme, connections, controller preferences and browser accounts stay on each PC.

Use version 0.13.0 or later on both PCs to transfer your chosen preset. Earlier built-in selections open as the kitten. Keep exports private. They can contain the original images, audio and file metadata and are unencrypted.

## Upgrade or remove

Use these steps for AI Task Overlay 0.13.1, 0.13.0, 0.12.0 and Task Pori 0.11.0. Export your settings and save drafts first. For a full uninstall, disconnect any hooks you enabled under **AI connections**, follow the [browser removal steps](docs/WEB.md#simple-detection-and-removal) and restore your preferred Codex sound setting.

1. Choose **Exit**. Open `%LOCALAPPDATA%\Programs\Codex_Buddy` and run `.\Codex_Buddy_Link.exe --stop` in PowerShell from that folder.
2. Open `shell:startup` in Windows Run. Remove only `Codex_Buddy_Link.lnk`. Remove `Codex_Buddy.exe` and `Codex_Buddy_Link.exe` from the installation folder. Keep the separate settings folder at `%LOCALAPPDATA%\Codex_Buddy`.
3. To upgrade, run `AI_Task_Overlay_Setup.exe`. If you use the extension, select browser integration and [reload the extension](docs/WEB.md#update-or-check-the-connection). Your controller choices, custom media and existing `.buddy` files remain compatible.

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
| Windows release | `AI_Task_Overlay-v0.13.2-windows-x64.zip` |
| Local review archives | `AI_Task_Overlay-v0.13.2-source.zip`, `AI_Task_Overlay-v0.13.2-extension.zip` |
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

The build tests the app, browser integration and installer. Run `.\Build_AI_Task_Overlay.cmd --lifecycle` with the overlay closed to verify start and exit behavior. See [release verification](https://github.com/hj94choi/AI_Task_Overlay/blob/main/docs/RELEASE.md#release-build) for the release checks and packaging steps.

AI Task Overlay is an independent project. The [MIT license](LICENSE) covers the project code. You retain responsibility for permission to use any custom artwork or audio.

---
