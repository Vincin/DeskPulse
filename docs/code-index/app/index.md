# 应用与窗口

负责 Windows 生命周期与呈现目标，通过 [音画模块](../engine/index.md) 获取帧。

| 场景 | 源码路径 | 关键符号 | 手动验证 |
| --- | --- | --- | --- |
| 单文件发布、品牌与退出 | build.cmd、src/app.manifest、src/Program.cs | Flow.Main、Brand、VersionLabel、Dispose | dist/DeskPulse.exe、托盘退出 |
| 火焰与极光独立配色 | src/Controls.cs | Settings、palettes、ActivePalette、LoadSettings、Save、Frame | 切换特效与语言，重启确认各自选择 |
| 矢量标志与多尺寸图标 | assets/LumaBeat.svg、assets/BuildIcon.ps1、assets/LumaBeat.ico | BuildIcon.ps1、appIcon | 核对资源管理器、托盘与窗口图标 |
| 用户配置迁移及日志 | src/Controls.cs、src/Host.cs | SettingsSource、dataFolder、LoadSettings、Failed | 核对旧配置保留及本地用户目录 |
| 双语界面 | src/Language.cs | T、SwitchLanguage、LocalizeMenu | 切换和重启 |
| 开机启动 | src/Startup.cs | ConfigureStartup、SyncStartup | 当前用户登录项 |
| 更新与版本发布 | src/Updates.cs、.github/workflows/release.yml | CheckUpdates、publish | 标签、版本与校验值 |
| 默认火焰、特效排序与切换、频谱排列、参数及动画调度 | src/Controls.cs | StartFlow、LoadSettings、Save、ActiveOpacity、SyncSound、Slider、Settings、effectOrder、ChangeMode、Frame | 核对火焰、暴雨、极光顺序，首次启动或记录无效时显示火焰，重启恢复上次选择，--storm 启动暴雨，保留不透明度与音效设置 |
| 工作区变化与恢复 | src/Host.cs | CheckHost、Failed | 更改分辨率 |
| 穿透与桌面层级 | src/Surface.cs | Surface.Desktop、WndProc、Present | 框选与拖动 |
| 火焰跃动幅度 | src/Controls.cs | flameJumpPercent、Settings、Frame | 切换特效并重启检查滑块值 |
| 暴雨参数、闪电触发方式与灵敏度 | src/StormSettings.cs、src/Controls.cs、src/Storm.cs | StormSettings、WeatherSlider、ActiveValues、Storm.Load、Save | 切换三种触发方式及重启检查设置 |
