# LockKeyOSD — BitLocker Compatibility

Applies to LockKeyOSD v3.0.1 Preview when the optional ASUS Fn+F12 / G-Helper integration is used.

[简体中文](#简体中文) · [English](#english)

## English

### Why the BitLocker shortcut may not open

On the tested ASUS TUF A15 FA507UV, Fn+F12 sends a wireless-radio HID event. Windows processes this event through the Shell Hardware Detection service (`ShellHWDetection`) to toggle Airplane Mode.

LockKeyOSD's optional Fn+F12 bridge uses that HID event to invoke G-Helper's Fn Lock action instead. The FN installation mode disables `ShellHWDetection` to prevent Windows from also toggling Airplane Mode.

However, Windows also uses the same service for BitLocker management through Control Panel and File Explorer. While it is stopped, the normal BitLocker management shortcut may fail to open.

This is a Windows shared-service dependency, not a direct dependency between disk encryption and the Fn key. The BitLocker command-line tool can still be used, and the shortcut issue alone does not indicate drive or encryption corruption.

### Open the native BitLocker GUI

Double-click **Open-BitLocker.cmd** in this folder.

Alternatively, press **Win + R**, enter:

```cmd
explorer.exe shell:::{D9EF8727-CAC2-4e60-809E-86F80A666C91}
```

This opens the native BitLocker Drive Encryption Control Panel item directly through its Shell namespace identifier. It was verified to open the management page while the service was stopped on the tested Windows 11 Pro system.

The launcher does not start or stop services, change registry settings, enable or disable encryption, unlock drives, or modify LockKeyOSD or G-Helper. It does not require administrator elevation just to launch the page.

**Limit:** This is a workaround for opening the GUI, not a restoration of the underlying service. Some BitLocker management actions may still require Shell Hardware Detection to be running. If an action fails, restore the service while managing BitLocker; the original Fn+F12 Airplane Mode action may then return.

To check drive encryption status without changing it, use an administrator Command Prompt:

```cmd
manage-bde -status
```

## 简体中文

### 为什么 BitLocker 的正常入口可能打不开？

在已测试的 ASUS TUF A15 FA507UV 上，Fn+F12 会发送无线电控制 HID 事件，Windows 通过 **Shell Hardware Detection**（服务名：`ShellHWDetection`）处理该事件，从而切换飞行模式。

LockKeyOSD 的可选 Fn+F12 桥接功能会监听该事件，并调用 G-Helper 的 Fn Lock 功能。FN 安装模式会禁用 `ShellHWDetection`，防止 Windows 同时触发原来的飞行模式功能。

但 Windows 的 BitLocker 控制面板及资源管理器管理功能也依赖同一个服务。因此，关闭该服务后，原本的 BitLocker 管理入口可能出现点击无反应的情况。

这是 Windows 共享系统服务带来的兼容性问题，并不代表硬盘、BitLocker 加密功能或键盘本身损坏。BitLocker 命令行工具仍可使用；仅凭图形入口失效不能判断加密或解密是否异常。

### 如何直接打开 BitLocker 原生图形界面？

双击本目录中的 **Open-BitLocker.cmd** 即可。

也可以按 **Win + R**，手动输入：

```cmd
explorer.exe shell:::{D9EF8727-CAC2-4e60-809E-86F80A666C91}
```

该命令通过系统 Shell 命名空间标识直接打开 Windows 原生 BitLocker 管理界面。已在测试用 Windows 11 Pro 电脑上确认：即使 ShellHWDetection 服务处于停止状态，仍可以打开管理页面。

脚本只负责启动界面，不修改服务、注册表、硬盘加密状态或 LockKeyOSD / G-Helper 配置，也不会解锁受保护的硬盘。仅打开页面不需要提权。

**注意：** 此方法仅解决图形界面打开问题，不代表所有 BitLocker 管理操作都能在该服务停止时正常运行。如某项操作失败，可在管理 BitLocker 时恢复 ShellHWDetection 服务，但 Fn+F12 原本的飞行模式功能也可能随之恢复。

如果仅想查询磁盘加密状态，可在管理员 CMD 中执行：

```cmd
manage-bde -status
```

## References / 参考资料

- [LockKeyOSD v3.0.1 Preview](https://github.com/GamERs-007/LockKeyOSD/releases/tag/v3.0.1)
- [Microsoft Learn — Airplane mode radio management](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/airplane-mode-radio-management)
- [Microsoft Learn — BitLocker operations guide](https://learn.microsoft.com/en-us/windows/security/operating-system-security/data-protection/bitlocker/operations-guide)
- [Microsoft Learn — Canonical names of Control Panel items](https://learn.microsoft.com/en-us/windows/win32/shell/controlpanel-canonical-names)
