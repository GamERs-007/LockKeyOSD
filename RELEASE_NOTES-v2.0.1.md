# LockKeyOSD v2.0.1

The first public release of LockKeyOSD — a lightweight, event-driven Windows on-screen indicator for Num Lock, Caps Lock and Scroll Lock.

## Download / Install

- **LockKeyOSD-v2.0.1-win-x64.zip**: extract the complete ZIP and double-click `Install.cmd` to install the precompiled Windows x64 executable. No local compilation or administrator access is needed.
- **Source code (zip)**: download the source and build it locally using `Build-and-Run.cmd`.

The binary is compiled by GitHub Actions from the repository source and is not code-signed. To update from an older version, exit the old instance from its tray menu before installation. Use the included `Uninstall-LockKeyOSD.cmd` to remove the installed app and its own configuration.

## Features and fixes

- Event-driven input via Windows Raw Input, with no periodic background lock-state polling.
- Separate Num Lock, Caps Lock and Scroll Lock notifications.
- Compact bottom-right overlay by default; configurable size, position and display duration.
- Settings window with live preview, optional start with Windows and persistent preferences.
- Includes a fix for the circular constant definition that prevented v2.0 from compiling.
- Open-source under the MIT License.

## 中文说明

这是 LockKeyOSD 的首个公开版本：一个采用事件监听的 Windows 锁定键提示工具。

- **LockKeyOSD-v2.0.1-win-x64.zip**：完整解压后双击 `Install.cmd` 即可安装预编译版，无需本地编译或管理员权限。
- **Source code (zip)**：源码压缩包，可通过 `Build-and-Run.cmd` 在本地编译。
- Num Lock、Caps Lock 与 Scroll Lock 分别可开关。
- 默认右下角紧凑弹窗，支持尺寸、位置、时长、预览与开机自启。
- 无周期轮询；仅响应键盘事件。
- 修复 v2.0 的循环常量编译错误。
- 附带一键卸载工具，使用 MIT 开源许可证。

预编译程序由 GitHub Actions 生成，未进行代码签名。从旧版更新时请先退出正在运行的程序，再安装新版。本版本的 Windows GUI 尚未经过自动化实机交互测试。
