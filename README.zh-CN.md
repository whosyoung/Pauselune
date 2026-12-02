<h1 align="center">月下小憩（Pauselune）</h1>

<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong> · <a href="README.ja.md">日本語</a></p>

<p align="center"><strong>适用于 Windows 11 的便携番茄钟，支持专注桌面、悬浮进度和可选的 Spotify 播放控制。</strong></p>

<p align="center"><strong><a href="https://github.com/whosyoung/Pauselune/releases/latest">下载 Windows x64 版</a></strong> · <a href="#快速开始">快速开始</a> · <a href="#连接-spotify">连接 Spotify</a></p>

<p align="center">
  <a href="docs/screenshots/timer.webp"><img src="docs/screenshots/timer.webp" width="300" alt="月下小憩的专注面板，显示倒计时、名言和计时按钮"></a>
</p>

## 快速开始

1. 从发布页下载 Windows x64 压缩包，完整解压并运行 **Pauselune.exe**。需要 Windows 11 和 .NET Framework 4.8 或更新版本。
2. 点击悬浮进度打开面板。暂停计时后，可在 Windows 通知区域右键点击月下小憩图标。
3. 在**设置 → 语言**切换语言。其他选项修改后点击**保存设置**。
4. 从面板底部选择**退出程序**。右上角关闭按钮只会收起面板。

从 Focus 升级时，请先退出旧版。使用同一个 Windows 账号时，月下小憩可以继续使用之前保存的设置、歌单进度和 Spotify 授权。

## 功能

- **番茄钟**：默认专注 25 分钟、休息 5 分钟，可以在设置中分别调整。
- **专注桌面**：计时期间显示壁纸和悬浮进度。可在开始或继续时最小化其他窗口，也可限制指定应用。休息时保留专注桌面，同时解除应用限制。暂停或退出后恢复普通桌面。
- **进度和提示音**：提供九种悬浮样式，可选位置、大小及是否显示分秒。可分别设置专注和休息的提示音，也可以导入 MP3 或 WAV。
- **可选 Spotify 控制**：保存歌单以及上次的曲目和播放进度。休息开始时暂停所选设备上的音乐。下一轮专注开始时，如果原曲仍在该设备上暂停，就继续播放。
- **三语界面**：支持英语、简体中文和日语。切换语言后，界面和名言同步更新。每句名言都附有出处链接，换一句时会更换作者。

## 界面截图

<p align="center">
  <a href="docs/screenshots/focus-desktop.webp"><img src="docs/screenshots/focus-desktop.webp" width="850" alt="专注桌面显示 Windows 壁纸，右下角是电池样式的悬浮计时器"></a><br>
  <sub>专注桌面只显示壁纸和悬浮进度。右下角显示的是电池样式。</sub>
</p>

<p align="center">
  <a href="docs/screenshots/focus-settings.webp"><img src="docs/screenshots/focus-settings.webp" width="260" alt="显示九种悬浮进度样式和应用限制选项的设置面板"></a>
  <a href="docs/screenshots/spotify.webp"><img src="docs/screenshots/spotify.webp" width="260" alt="带有曲目、音量和歌单控制的 Spotify 音乐面板"></a><br>
  <sub>自定义悬浮计时器 · 控制 Spotify 播放和歌单</sub>
</p>

## 连接 Spotify

计时器可离线运行。连接音乐需要 Spotify Premium、Spotify 桌面客户端和你自己的 Spotify 开发者应用。

1. 在 [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) 创建或选择一个应用。
2. 在该应用设置中添加以下回调地址。参见 [Spotify 回调地址文档](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri)。

   `http://127.0.0.1:43821/callback`
3. 在月下小憩的**设置 → Spotify 连接**填写应用的 **Client ID**。点击**登录 / 重新连接**，并在浏览器完成授权。程序使用 PKCE，只需 Client ID。参见 [Spotify PKCE 文档](https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow)。
4. 保持 Spotify 打开。在**音乐**页刷新设备、选中 Windows 客户端，再选择或添加歌单。

可用设备和歌单取决于 Spotify 帐号和开发者应用的权限。参见 [Spotify 开发模式文档](https://developer.spotify.com/documentation/web-api/tutorials/february-2026-migration-guide)。

## 本地数据

全新安装的设置和歌单进度保存在 `%LOCALAPPDATA%\Pauselune`，从旧版升级时可继续使用 `%LOCALAPPDATA%\Focus`。Spotify 令牌通过 Windows DPAPI 加密，仅当前 Windows 帐号可用。发布包不带预设 Spotify 凭据。

## 从源码构建

在仓库根目录用 Windows PowerShell 运行：

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

可执行文件位于 `dist\Pauselune.exe`。反馈问题时，请附上版本和复现步骤。 [提交问题](https://github.com/whosyoung/Pauselune/issues)

月下小憩是独立项目，音乐由 Spotify 客户端播放。
