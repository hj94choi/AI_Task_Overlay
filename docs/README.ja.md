# AI Task Overlay

## 日本語

AI Task Overlay は AI の作業状況をデスクトップに表示する Windows 用アプリです。作業中・完了・中断の件数を確認でき、通知音も個別に設定できます。

[Windows x64 版をダウンロード](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip) · [SHA-256](https://github.com/hj94choi/AI_Task_Overlay/releases/download/v0.12.0/AI_Task_Overlay-v0.12.0-windows-x64.zip.sha256) · [リリースノート](https://github.com/hj94choi/AI_Task_Overlay/releases/tag/v0.12.0) · [AI 連携](AI.ja.md#日本語) · [ブラウザー連携](WEB.ja.md#日本語) · [English](../README.md) · [한국어](README.ko.md)

![左から待機中にまばたきする猫、作業中にキーを打つ猫、完了時に跳ねて手を振る猫、中断時に首を振る猫。](assets/AI_Task_Overlay.gif)

待機中はまばたきし、作業中はキーを打ちます。完了すると2回跳ねて手を振り、中断すると首を横に振ります。猫はソースからビルドした場合の既定のキャラクターです。配布版 v0.12.0 にはロボットが入っています。

1. ZIP を展開して `AI_Task_Overlay_Setup.exe` を実行します。.NET ランタイムは同梱されています。インストーラーは未署名のため、Windows が警告を表示する場合があります。
2. Chrome や Edge のバックグラウンドタブを検出する場合は、インストール時にブラウザー連携を選び、使うプロファイルごとに一度だけ拡張機能を読み込みます。
3. ステータス表示をドラッグして移動し、右クリックで設定を開きます。キャラクターをクリックすると、背後のウィンドウに入力が届きます。

あとから起動するには、展開したフォルダーで `Open_AI_Task_Overlay.cmd` を実行します。**AI コントローラー…** で言語とテーマを変更できます。ソースからビルドした場合は、ステータスパネルを右クリックして **言語** からも変更できます。設定ガイドのフォルダーボタンや省略された通知音名にポインターを合わせると、パスやファイル名の全体を確認できます。ブラウザーの拡張機能はプロファイルごとに設定を保存します。

Task Pori 0.11.0 から更新する場合は、先に設定を書き出してください。アプリを終了し、インストール先の `%LOCALAPPDATA%\Programs\Codex_Buddy` で PowerShell から `.\Codex_Buddy_Link.exe --stop` を実行します。`shell:startup` の `Codex_Buddy_Link.lnk` とインストール先の `Codex_Buddy.exe`、`Codex_Buddy_Link.exe` だけを削除し、設定フォルダー `%LOCALAPPDATA%\Codex_Buddy` は残します。新版をインストールして、必要に応じて[拡張機能を再読み込み](WEB.ja.md#更新と接続確認)します。

別の PC に移す場合は **設定を書き出す** を選び、移行先で **設定を読み込む** を選びます。画面上の座標は移行しません。設定ファイルには選んだ画像や音声が含まれるため、公開しないでください。
