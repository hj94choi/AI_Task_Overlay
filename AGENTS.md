# Codex Buddy contributor guide

Use the current [Agent Core specification](https://github.com/hj94choi/Agent_Core/blob/main/Specification/SPECIFICATION.md) and [development standards](https://github.com/hj94choi/Agent_Core/blob/main/Engineering_Standards/DEVELOPMENT.md) when changing this project. Run the checks below locally. The app and browser extension work without a Core checkout.

- SimpleWeb owns per-PC consent and the worker lifetime. WebMonitor uses Windows UI Automation for selected tabs. Use isolated browser fixtures, never log page addresses or chats. BrowserLink is the optional extension path. Badge and BadgePreview render fixed-size counters. See [RELEASE.md](RELEASE.md) for installer, web and display checks.

- [Web setup and data boundaries](WEB.md) covers the Chrome and Edge companion. BrowserLink packages an allowlisted folder. BrowserHost accepts only status frames. Keep UI labels in UiLanguage and test Korean, English and Japanese. Use `node --test _project/browser/Detect.test.cjs _project/browser/Worker.test.cjs` for isolated browser tests. Never load a test extension into a personal browser profile.

- See [README.md](README.md) for setup, user controls, data boundaries, and build commands.
- See [RELEASE.md](RELEASE.md) before committing or packaging. Keep user artwork, sound files, logs, credentials and binaries out of Git.
- SessionMonitor reads local events. Activity owns displayed state. Overlay owns the status window and passive sprite. MenuDismissal handles popup lifetime. CharacterSounds and TaskSound have independent settings.
- ProfileTransfer moves the active artwork and cues as one .buddy file. Keep user bundles private. See ProfileTransferTests and TransferFileTests for isolated migration and rejection coverage.
- See [AI.md](AI.md) for provider scope. AiHooks manages explicit opt-in, AiSignals only forwards status metadata, and AiActivity combines providers. Test with isolated JSON and pipe fixtures. Never register hooks on a real account during a test.
- Run `.\Build_Codex_Buddy.cmd` on an interactive Windows desktop. Use synthetic fixtures for config writes, session events and sound tests. Do not capture other windows or play test audio automatically.
- Exercise the native link and installer as described in the release checklist. Preserve the user's existing shortcuts, selected sounds, artwork and location.
