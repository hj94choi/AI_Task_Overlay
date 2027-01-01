# Browser setup

**AI Task Overlay 0.13.1** · **Extension 0.13.1** · Windows x64 · [English](#english) · [한국어](WEB.ko.md) · [日本語](WEB.ja.md) · [Getting started](../README.md#get-started)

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

- If you use **extension 0.6.0, 0.9.0, 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0 or 0.13.0**, open **Set up extension…** in AI Task Overlay 0.13.1. AI Task Overlay updates an unmodified extension in place to 0.13.1. It preserves modified or unfamiliar files. Back up the folder and check for conflicts if the update stops.
- Wait for replies to finish and save your drafts. On the extensions page, click **Reload** once for the existing extension or restart your browser. The old name, Task Pori, may appear until you reload. Check that the version reads 0.13.1, select **Check again** in the popup and refresh existing chat tabs.
- In the guide, **Desktop ready · Waiting for the extension** means the app is ready. **Extension connected** confirms that an extension reached the app. The extension checks automatically on installation or update. If it says **Connect the desktop app**, reopen the setup guide and click **Check again** in the extension popup. Check each browser separately.
- To test background detection, start a long reply in a new chat and switch to another tab. Watch the character change from working to complete before you return. Repeat with another app in front.
- If replies don’t appear, check the extension’s site access. Sleeping tabs and site changes can delay or prevent detection. Follow your organization’s policies if Developer mode or local connections are restricted.

### Simple detection and removal

If you already use **simple detection**, it stays on while you set up the extension. The first successful extension check or valid task signal turns it off for your Windows account to avoid counting a reply twice. Load the extension in each browser you want to keep using.

To use AI Task Overlay without an extension, select **AI connections → Web browser → Enable simple detection…**. This pauses the extension. Windows accessibility temporarily checks the selected tab’s address in each window and looks for a stop button on supported sites. Switching tabs keeps known work open. Completion may take until you return to the tab. After 30 minutes continuously hidden, AI Task Overlay stops tracking the task and marks it as stopped.

To switch off all web detection, choose **Turn off simple detection** and **Disconnect local host…** where available, then remove the extension from each browser. Since version 0.9.0, the desktop app leaves old separate browser profiles unopened and untouched. Keep the legacy data folder below private because it may contain sign-in data.

### Scope and privacy

AI Task Overlay tracks replies separately in regular tabs. It estimates progress from the response stop button appearing and disappearing. Stopping a reply or leaving the conversation may register as stopped. Errors may look like completed replies. Ending tracking does not cancel a request on the site.

The browser may ask for permission to read and change data on the three sites. The extension checks buttons on top-level pages. It sends the service name, a random task ID and status to the local app. Chats, drafts, titles, conversation URLs and cookies stay out of these messages.

## Paths and references

| Item | Value |
| --- | --- |
| Controller settings | `%LOCALAPPDATA%\Codex_Buddy\controller.json` |
| App language | `%LOCALAPPDATA%\Codex_Buddy\language.txt` |
| App theme | `%LOCALAPPDATA%\Codex_Buddy\appearance.txt` |
| Extension folder | `%LOCALAPPDATA%\Codex_Buddy\Browser\Extension` |
| Legacy data | `%LOCALAPPDATA%\Codex_Buddy\WebProfiles` |
| Extension ID | `gdgbjnlanjoaakemigmlkjdilcmnepjj` |
| Native host | `com.codex_buddy.web` |

- [Chrome · Load unpacked](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world) · [Edge · Load unpacked](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading)
- [Chrome · Native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) · [Edge · Native messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging)
