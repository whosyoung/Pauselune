<h1 align="center">月のひと休み（Pauselune）</h1>

<p align="center"><a href="README.md">English</a> · <a href="README.zh-CN.md">简体中文</a> · <strong>日本語</strong></p>

<p align="center"><strong>Windows 11 向けのポータブルなポモドーロタイマー。集中用デスクトップと、必要に応じて Spotify の再生操作を使えます。</strong></p>

<p align="center"><strong><a href="https://github.com/whosyoung/Pauselune/releases/latest">Windows x64 版をダウンロード</a></strong> · <a href="#使い方">使い方</a> · <a href="#spotify-に接続する">Spotify に接続する</a></p>

<p align="center">
  <a href="docs/screenshots/timer.webp"><img src="docs/screenshots/timer.webp" width="300" alt="残り時間、名言、タイマー操作が表示された集中パネル"></a>
</p>

## 使い方

1. リリースから Windows x64 版の ZIP をダウンロードし、展開して **Pauselune.exe** を起動します。Windows 11 と .NET Framework 4.8 以降が必要です。
2. フローティング表示をクリックしてパネルを開きます。一時停止中は Windows の通知領域にあるアイコンを右クリックします。
3. **設定 → 言語**から表示言語を切り替えます。その他の変更は**設定を保存**で反映します。
4. 終了するにはパネル下部の**終了**を選びます。右上のボタンはパネルを閉じるだけです。

旧版の Focus から移行するときは、先に Focus を終了してください。同じ Windows アカウントを使用すれば、既存の設定、再生位置、Spotify の認証を引き継げます。

## 主な機能

- **集中と休憩**：初期設定は集中 25 分、休憩 5 分です。それぞれの長さを設定できます。
- **集中デスクトップ**：計測中に壁紙と進捗を表示します。開始・再開時にほかのウィンドウを最小化したり、集中中だけ指定したアプリの利用を制限したりできます。休憩中はデスクトップ表示を保ったまま、アプリの制限を解除します。一時停止または終了すると通常のデスクトップに戻ります。
- **進捗と通知音**：9 種類の表示スタイルから選び、位置やサイズ、分・秒の表示を設定できます。集中開始と休憩開始で別々の通知音を選べます。MP3 や WAV も指定できます。
- **Spotify 連携（任意）**：プレイリストごとに曲と再生位置を記憶します。休憩に入ると選択したデバイスの再生を一時停止し、曲が同じデバイスで停止したままなら次の集中時間に再開します。
- **3 言語対応**：英語、簡体字中国語、日本語に対応します。設定で言語を変えると、画面表示と名言が切り替わります。各名言には出典へのリンクがあり、次の名言は別の著者から選ばれます。

## スクリーンショット

<p align="center">
  <a href="docs/screenshots/focus-desktop.webp"><img src="docs/screenshots/focus-desktop.webp" width="850" alt="Windows の壁紙と画面右下のバッテリー型フローティングタイマー"></a><br>
  <sub>集中用デスクトップには壁紙と残り時間の表示が残ります。右下にあるのはバッテリー型のスタイルです。</sub>
</p>

<p align="center">
  <a href="docs/screenshots/focus-settings.webp"><img src="docs/screenshots/focus-settings.webp" width="260" alt="フローティング表示の 9 種類のスタイルとアプリの制限設定"></a>
  <a href="docs/screenshots/spotify.webp"><img src="docs/screenshots/spotify.webp" width="260" alt="曲、音量、プレイリストを操作できる Spotify パネル"></a><br>
  <sub>フローティング表示を設定 · Spotify の再生とプレイリストを操作</sub>
</p>

## Spotify に接続する

タイマーはオフラインでも使えます。音楽連携には Spotify Premium、Windows 版 Spotify、自分の Spotify 開発者アプリが必要です。

1. [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) で開発者アプリを作成または選択します。
2. 次のリダイレクト URI をアプリの設定に登録します。 [Spotify のリダイレクト URI の説明](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri)

   `http://127.0.0.1:43821/callback`
3. 月のひと休みの**設定 → Spotify 接続**に、開発者アプリの **Client ID** を入力します。**接続・再接続**を押し、ブラウザーで認証します。PKCE を使うため、必要なのは Client ID だけです。 [Spotify の PKCE の説明](https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow)
4. Spotify を起動したまま、**音楽**でデバイスを更新します。Windows 版のデバイスを選び、プレイリストを選択または追加します。

利用できるデバイスやプレイリストは、Spotify アカウントと開発者アプリの権限に依存します。 [Spotify の開発モードの説明](https://developer.spotify.com/documentation/web-api/tutorials/february-2026-migration-guide)

## ローカルデータ

新規インストールでは、設定と再生位置を `%LOCALAPPDATA%\Pauselune` に保存します。旧版から引き継ぐ場合は `%LOCALAPPDATA%\Focus` を引き続き使用できます。Spotify のトークンは Windows DPAPI で現在のユーザーアカウント用に暗号化します。配布ファイルに Spotify の認証情報は含まれていません。

## ソースからビルドする

リポジトリのルートで Windows PowerShell を使って実行します。

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

実行ファイルは `dist\Pauselune.exe` に生成されます。不具合を報告する際は、バージョンと再現手順を添えてください。 [Issue を作成](https://github.com/whosyoung/Pauselune/issues)

月のひと休みは独立したプロジェクトです。音楽の再生は Spotify クライアントが行います。
