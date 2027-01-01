# AI connections

**AI Task Overlay 0.12.0** · Windows x64 · [English](#english) · [한국어](AI.ko.md) · [日本語](AI.ja.md) · [Getting started](README.md#get-started)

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
