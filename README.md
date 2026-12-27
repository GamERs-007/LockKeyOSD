# LockKeyOSD

[简体中文](#简体中文) · [English](#english) · [最新版本 / Latest release](https://github.com/GamERs-007/LockKeyOSD/releases/latest)

## 简体中文

**给 G-Helper 用户补上 Num Lock 屏幕提示的 Windows 托盘工具。**

如果键盘没有数字锁定指示灯，又习惯用 G-Helper，按下 Num Lock 后常常得试按一个数字键，才知道小键盘现在是什么状态。LockKeyOSD 会在切换时显示 **Num Lock On** 或 **Num Lock Off**，也支持 **Caps Lock** 和 **Scroll Lock**。

提示窗采用与 G-Helper 状态提示相近的风格，包括半透明黑色圆角背景、白色 Segoe UI 粗体和键帽图标。默认在屏幕下方居中显示 2 秒，和 G-Helper 的提示放在同一位置。LockKeyOSD 可以独立运行，只有可选的 Fn+F12 联动需要 [G-Helper](https://github.com/seerge/g-helper)。

### 主要功能

- **三个锁定键分别控制。** 可以只开 Num Lock 提示，也可以同时打开 Caps Lock 和 Scroll Lock。
- **可调的屏幕提示。** 支持三档大小、五档显示时长，以及左下方、下方居中和右下方三个位置。双击托盘图标打开设置，点 **Preview** 就能预览当前样式和按键状态。
- **托盘常驻。** 关闭设置窗口后，程序继续在托盘运行。Windows Raw Input 在按键松开后触发一次状态读取，空闲时无需轮询。程序不会记录输入的文字。
- **与 G-Helper 提示协调。** 当两个程序先后发出提示时，较新的提示优先。Fn Lock 继续使用 G-Helper 自己的提示。

### 界面预览 / Screenshots

**Num Lock / 数字锁定**

![Num Lock On 和 Num Lock Off 的屏幕提示](docs/images/num-lock-osd.png)

**Caps Lock / 大小写锁定**

![Caps Lock On 和 Caps Lock Off 的屏幕提示](docs/images/caps-lock-osd.png)

**Scroll Lock / 滚动锁定**

![Scroll Lock On 和 Scroll Lock Off 的屏幕提示](docs/images/scroll-lock-osd.png)

**设置界面 / Settings**

<img src="docs/images/settings.png" width="360" alt="LockKeyOSD 设置界面预览 / Settings preview">

### 可选的 Fn+F12 联动

如果你的笔记本无法通过 **Fn+Esc** 切换 Fn Lock，而你平时又很少用飞行模式快捷键，可以把原本的 **Fn+F12** 用作 Fn Lock 开关。这样想切换功能键模式时，直接按键就行，不用先打开 G-Helper 设置。

在已验证的 **ASUS TUF Gaming A15 FA507UV** 上，Fn+F12 可以改为切换 G-Helper 的 Fn Lock，普通 F12 保留原有功能。3.0.3 支持在 G-Helper 隐藏运行时切换，包括重启后 Fn Lock 已经为 On 的情况。按键不会把 G-Helper 主窗口带到前台，已在该机型上实测全屏游戏切换。

`FN` 安装模式会禁用 Windows 的 `ShellHWDetection` 服务，避免同一次 Fn+F12 触发飞行模式。停用服务后，部分系统入口可能受到影响，遇到 BitLocker 界面打不开可查看 [兼容性说明](tools/BitLocker/)。游戏处于独占全屏时，Fn Lock 仍可切换，屏幕提示可能被游戏盖住。

### 下载、安装与卸载

1. 从 [最新发布页](https://github.com/GamERs-007/LockKeyOSD/releases/latest) 下载并完整解压 Windows x64 ZIP。
2. 从托盘退出旧版或测试版。已正式安装过旧的 3.0.x 时，先运行 `Uninstall-LockKeyOSD.cmd` 卸载旧版。
3. 双击 `Install.cmd`，通过管理员确认，再选择安装模式。

| 模式 | 安装内容 |
| --- | --- |
| `OSD` | 安装 Num Lock、Caps Lock 和 Scroll Lock 提示，可作为独立的 Windows 锁定键提示工具使用。 |
| `FN` | 额外启用 ASUS Fn+F12 联动。需要 G-Helper，安装程序会配置当前用户的开机启动任务。 |

双击托盘图标可重新打开设置。要卸载，运行 `Uninstall-LockKeyOSD.cmd`，按提示恢复安装前记录的服务和启动配置。完整更新内容见 [3.0.3 发布说明](https://github.com/GamERs-007/LockKeyOSD/releases/tag/v3.0.3)。

### 从源码构建

项目面向 64 位 Windows 10 和 Windows 11。发布包含预编译程序。自行构建时，在仓库根目录的 PowerShell 运行 `.\src\Build.ps1`，脚本使用 Windows 自带的 .NET Framework 4.x x64 C# 编译器，输出 `src/NumLockOSD.exe`。 [源码](src/) · [MIT 许可证](LICENSE)

## English

**A Windows tray app that adds a Num Lock on-screen indicator alongside G-Helper.**

On a keyboard without a Num Lock LED, it is easy to lose track of whether the numeric keypad is active. LockKeyOSD shows **Num Lock On** or **Num Lock Off** when you toggle it. It can show the same feedback for **Caps Lock** and **Scroll Lock**.

The indicator matches the visual style of G-Helper's on-screen notifications with a translucent black rounded background, bold white Segoe UI text, and keycap icons. By default, it appears at the bottom center for two seconds, in the same position as G-Helper's notifications. LockKeyOSD can run on its own. Only the optional Fn+F12 integration requires [G-Helper](https://github.com/seerge/g-helper).

### Features

- **Separate controls for each lock key.** Enable just Num Lock, or also show Caps Lock and Scroll Lock.
- **Configurable on-screen display.** Choose from three sizes, five durations, and bottom-left, bottom-center, or bottom-right placement. Open Settings from the tray and use **Preview** to check the appearance and the current state of a key. [Screenshots](#界面预览--screenshots)
- **Runs in the system tray.** Close Settings to leave the app running. Windows Raw Input triggers one state check after a supported key is released, so the app does not poll in the background or log what you type.
- **Coordinated with G-Helper.** When both apps show an indicator in succession, the newest one takes priority. G-Helper continues to show its own Fn Lock indicator.

### Optional Fn+F12 integration

If **Fn+Esc** cannot toggle Fn Lock on your laptop and you rarely use the Airplane Mode shortcut, you can repurpose **Fn+F12** as a Fn Lock toggle. This lets you switch function-key modes directly from the keyboard with G-Helper in the background.

On the tested **ASUS TUF Gaming A15 FA507UV**, Fn+F12 can toggle G-Helper's Fn Lock. Standard F12 retains its original behavior. Version 3.0.3 works while G-Helper is hidden, including after a restart with Fn Lock already On. The shortcut keeps the G-Helper settings window in the background, and switching was tested in a full-screen game on this model.

The `FN` installation mode disables the Windows `ShellHWDetection` service to prevent the same shortcut from also triggering Airplane Mode. For related system behavior, see the [BitLocker compatibility guide](tools/BitLocker/). An exclusive full-screen game can cover the on-screen notification while the shortcut continues to work.

### Download, install, and uninstall

1. Download the Windows x64 ZIP from the [latest release](https://github.com/GamERs-007/LockKeyOSD/releases/latest) and extract the complete archive.
2. Exit any old or test instance from its tray menu. If you have an installed 3.0.x version, run `Uninstall-LockKeyOSD.cmd` first.
3. Run `Install.cmd`, approve the administrator prompt, and select an installation mode.

| Mode | What it installs |
| --- | --- |
| `OSD` | Displays the Num Lock, Caps Lock, and Scroll Lock indicators. Works as a standalone Windows keyboard utility. |
| `FN` | Adds ASUS Fn+F12 integration. Requires G-Helper and sets up a logon task for the current user. |

Double-click the tray icon to reopen Settings. To remove the app, run `Uninstall-LockKeyOSD.cmd` and follow the prompt to restore the recorded service and startup settings. See the [3.0.3 release notes](https://github.com/GamERs-007/LockKeyOSD/releases/tag/v3.0.3) for the full changelog.

### Build from source

LockKeyOSD targets 64-bit Windows 10 and Windows 11. The release includes a prebuilt executable. To rebuild it, run `.\src\Build.ps1` in PowerShell from the repository root. The build uses the Windows .NET Framework 4.x x64 C# compiler and produces `src/NumLockOSD.exe`. [Source](src/) · [MIT License](LICENSE)
