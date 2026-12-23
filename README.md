# LockKeyOSD

**A compact, event-driven lock-key indicator for Windows.**

[English](#english) · [简体中文](#简体中文) · [Latest Release / 最新版本](https://github.com/GamERs-007/LockKeyOSD/releases/latest)

## English

LockKeyOSD displays a small, non-activating on-screen notification when **Num Lock**, **Caps Lock**, or **Scroll Lock** changes. It is designed for laptops and keyboards without convenient status indicators.

### Features

- Event-driven keyboard notifications using Windows Raw Input.
- No periodic lock-state polling. The app waits for input events and reads the relevant lock state after a supported key is released.
- Compact 158 × 38 logical-pixel popup by default, positioned above the taskbar at the bottom right.
- Individual controls for Num Lock, Caps Lock and Scroll Lock.
- Three popup sizes, three bottom-edge positions, and four display durations.
- Settings preview, optional start with Windows, and saved preferences.
- No administrator privileges, external packages, network requests, advertisements, or keystroke logging.

### Requirements

- Windows 10 or Windows 11, 64-bit.
- The built-in .NET Framework 4.x and its 64-bit C# compiler.

### Install / update

**Recommended:** download the Windows x64 ZIP from the [latest release](https://github.com/GamERs-007/LockKeyOSD/releases/latest), extract it, and run `Install.cmd`. Exit any old instance before updating. The included executable is compiled by GitHub Actions and is not code-signed.

To build from source:

1. Download this repository as a ZIP using **Code → Download ZIP**, then extract it.
2. If an older version is running, right-click its tray icon and choose **Exit**.
3. Double-click `Build-and-Run.cmd`. The script compiles the source locally to `%LOCALAPPDATA%\NumLockOSD\NumLockOSD.exe` and opens the settings window.
4. Choose which notifications you want. Enable **Start with Windows** if desired.

The source-build script compiles the executable on your own PC. You can also use the precompiled ZIP provided on the Releases page.

### Use

- Double-click the **L** icon in the Windows notification area to reopen Settings.
- Close the settings window to keep the app running quietly in the tray.
- Right-click the tray icon and choose **Exit** to stop it completely.
- Use **Preview** to display the selected key's current state without changing it.

### Under the hood

The app registers a hidden window to receive the Windows `WM_INPUT` message through Raw Input. It discards other keyboard events and only acts on a supported lock key's release. A short, event-triggered one-shot timer (45 ms) gives Windows time to finish handling the key before reading its state once. A second one-shot timer hides the popup. Neither timer runs continuously while idle, and no global keyboard hook is used.

This version responds to physical lock-key events in the normal Windows desktop. Software-generated inputs, secure desktops, or exclusive fullscreen applications may not show a notification. Popup state reading and DPI behavior may vary by environment.

### Uninstall

Double-click `Uninstall-LockKeyOSD.cmd`, then confirm with **Y**. It closes the installed app, removes its own startup entry, removes its program and settings files, and removes the installation directory if empty. Unrelated files are left alone.

---

## 简体中文

LockKeyOSD 是一个轻量级 Windows 锁定键提示工具，适用于缺少独立状态指示灯或屏幕提示的键盘和笔记本电脑。

### 功能

- 支持 Num Lock（数字锁定）、Caps Lock（大小写锁定）、Scroll Lock（滚动锁定）。
- 使用 Windows Raw Input 事件监听，**不进行周期性按键状态轮询**。
- 默认弹窗为 158 × 38 逻辑像素，位于任务栏上方的屏幕右下角。
- 可分别开启或关闭三个按键的提示。
- 支持三档大小、三个底部位置、四档弹窗时长。
- 设置预览、可选开机自启、自动保存配置。
- 无需管理员权限、额外依赖或联网；无广告，不记录按键内容。

### 系统要求

- 64 位 Windows 10 或 Windows 11。
- Windows 自带的 .NET Framework 4.x 与 64 位 C# 编译器。

### 安装 / 更新

**推荐：** 从[最新 Release](https://github.com/GamERs-007/LockKeyOSD/releases/latest) 下载 Windows x64 ZIP，完整解压后双击 `Install.cmd`。更新前请先退出旧版。预编译程序由 GitHub Actions 生成，未进行代码签名。

如需自行编译源码：

1. 在仓库页面点击 **Code → Download ZIP**，完整解压。
2. 如果旧版正在运行，请从其托盘菜单选择 **Exit**。
3. 双击 `Build-and-Run.cmd`。脚本会使用 Windows 自带编译器生成 `%LOCALAPPDATA%\NumLockOSD\NumLockOSD.exe`，并打开设置界面。
4. 选择需要的按键提示，如有需要勾选 **Start with Windows**。

源码安装脚本会在本机编译；也可以使用 Releases 页面提供的预编译 ZIP。

### 使用

- 双击通知区域的 **L** 图标可重新打开设置。
- 关闭设置窗口只会将它隐藏，程序继续在托盘等待按键事件。
- 若要完全退出，请右击托盘图标并选择 **Exit**。
- 点击 **Preview** 可预览选中按键的当前锁定状态，不会修改按键状态。

### 工作原理

通过 Windows Raw Input 注册隐藏窗口，等待系统发送 `WM_INPUT` 消息。只处理三个锁定键的松开事件，其余按键事件立即忽略。收到启用按键的事件后，开启约 45 ms 的一次性定时器，等待 Windows 更新状态，仅查询一次，然后显示弹窗；另一个一次性定时器负责到时隐藏。待机时两个定时器都不持续运行，也不使用全局键盘钩子。

仅支持普通 Windows 桌面中的实体锁定键事件；软键盘、程序模拟输入、安全桌面或独占全屏应用可能不会显示提示。不同设备的状态读取与 DPI 表现可能不同。

### 卸载

双击 `Uninstall-LockKeyOSD.cmd`，输入 **Y** 确认。脚本会关闭已经安装的程序，清理其开机启动项，删除程序与设置文件，并在安装目录为空时移除它。不会删除其他软件或无关文件。

## License / 开源许可

[MIT License](LICENSE)
