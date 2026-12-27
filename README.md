<img src="assets/LumaBeat.svg" width="84" alt="DeskPulse">

# DeskPulse

Audio-reactive effects along the bottom of your Windows desktop.  
为 Windows 桌面底部添加随系统声音变化的光效。

**[Download DeskPulse.exe · 下载 Windows x64 版](https://github.com/Vincin/DeskPulse/releases/latest/download/DeskPulse.exe)**　[Release notes · 更新日志](https://github.com/Vincin/DeskPulse/releases)

## Quick start

1. Save the EXE in a writable folder and double-click it. Exit any older instance first.
2. Double-click the tray icon to select Aurora, Fire or Storm. Right-click for wallpaper mode, always on top, language, startup and updates.
3. Choose a palette next to Aurora or Fire. Each effect remembers its own selection. Choose **Default** to restore the original colors.
4. Choose **Storm settings → Audio only** for lightning on sudden sounds. Lightning may flash rapidly. Turn it off if sensitive to flashing lights.

The click-through effects use local playback audio, not your microphone. Audio is processed locally. Start with Windows is off by default. Disable it before moving or removing the executable. Check for updates contacts GitHub only on request. After confirmation, DeskPulse verifies SHA-256 against the release notes, keeps a backup and restarts. Settings live in `%LOCALAPPDATA%\DeskPulse`.

## 中文使用说明

1. 退出旧版，将 EXE 保存到可写目录，双击运行，无需安装。
2. 双击托盘图标选择极光、火焰或暴雨。右键切换壁纸模式或全局置顶、语言、开机启动和检查更新。特效支持鼠标穿透。
3. 在极光或火焰右侧选择配色，立即生效。两种特效分别记忆选择，选「默认配色」即可恢复原色。
4. 在暴雨设置中选择「仅声音触发」，让闪电响应突发声音。密集鼓点可能引发快速闪光，对闪光敏感时请关闭闪电。

程序仅在本地分析系统播放的声音，不录制麦克风。开机启动默认关闭，移动或删除程序前请先关闭此项。手动检查更新时才连接 GitHub，确认后下载并核对发布说明中的 SHA-256，保留旧版备份并重启。设置保存在 `%LOCALAPPDATA%\DeskPulse`。

## Requirements & build · 环境与构建

Windows 10/11 x64 · .NET Framework 4.8 · Direct3D 11 · Shader Model 4

Run `build.cmd` from the repository root. 在项目根目录运行 `build.cmd`，生成 `dist\DeskPulse.exe`。Wallpaper mode depends on Explorer. 壁纸层依赖资源管理器，无法显示时可选全局置顶。

For releases, update the product version and manifest, add `releases/vX.YY.md` and push the matching tag. 发布时同步更新版本号、清单和对应的版本说明，推送同名标签后由 GitHub Actions 编译发布。

[MIT](LICENSE) · [Code index · 代码索引](docs/code-index/index.md)
