# LockKeyOSD

[简体中文](#简体中文) · [English](#english) · [最新版本 / Latest release](https://github.com/GamERs-007/LockKeyOSD/releases/latest)

## 简体中文

LockKeyOSD 为 Windows 提供 Caps Lock、Num Lock 和 Scroll Lock 屏幕提示。程序通过 Raw Input 接收按键事件，空闲时无需轮询。提示的位置、尺寸和时长可以调整。

在 ASUS TUF A15 FA507UV 上，`FN` 安装模式还支持通过 Fn+F12 调用 G-Helper 的 Fn Lock。3.0.3 修复了 G-Helper 后台启动后快捷键不可用、开机时 Fn Lock 为 On 不能切到 Off，以及全屏游戏在切换时失去焦点的问题。

从 [3.0.3 发布页](https://github.com/GamERs-007/LockKeyOSD/releases/tag/v3.0.3) 下载并完整解压 Windows x64 ZIP，然后运行 `Install.cmd`。正式安装过旧的 3.0.x 时，请先卸载旧版。`FN` 模式需要 G-Helper，并会禁用 Windows 的 `ShellHWDetection` 服务。只使用普通锁定键提示时，选择 `OSD` 模式。

3.0.3 的 [源码和构建脚本](src/) 使用 Windows 自带的 .NET Framework 4.x x64 C# 编译器。在 Windows 上运行 `src/Build.ps1` 即可编译。相关服务兼容性说明见 [BitLocker 辅助工具](tools/BitLocker/)。

## English

LockKeyOSD shows on-screen indicators for Caps Lock, Num Lock, and Scroll Lock on Windows. It uses Raw Input events without background polling. The indicator position, size, and duration are configurable.

On the ASUS TUF A15 FA507UV, `FN` installation also maps Fn+F12 to G-Helper's Fn Lock toggle. Version 3.0.3 fixes switching after sign-in when G-Helper is hidden, switching from a saved On state, and losing game focus when toggling in full screen.

Download and extract the complete Windows x64 ZIP from the [3.0.3 release](https://github.com/GamERs-007/LockKeyOSD/releases/tag/v3.0.3), then run `Install.cmd`. Uninstall a previously installed 3.0.x version before upgrading. `FN` mode requires G-Helper and disables `ShellHWDetection`. Choose `OSD` mode for lock-key indicators only.

The current [source and build scripts](src/) target the built-in Windows .NET Framework 4.x x64 C# compiler. Run `src/Build.ps1` on Windows to build from source. See the [BitLocker compatibility guide](tools/BitLocker/) for details on the Windows service dependency.
