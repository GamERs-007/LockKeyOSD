## 简体中文

LockKeyOSD 3.0.3 修复了 ASUS TUF A15 FA507UV 上通过 G-Helper 切换 Fn Lock 的几个问题。

- **修复开机后 Fn+F12 切换失效。** G-Helper 在后台启动后，LockKeyOSD 可以初始化并定位隐藏的 Fn Lock 按钮。开机时保存的是 On，也能直接切到 Off，无需先手动操作 G-Helper。
- **修复全屏游戏中切换 Fn Lock 时跳出游戏。** LockKeyOSD 直接向隐藏按钮发送点击通知，保持 G-Helper 主窗口隐藏。已在 FA507UV 上实测开机和全屏游戏切换。
- **改进 G-Helper 启动衔接。** Fn+F12 可以短暂等待正在启动的 G-Helper，必要时调用它已配置的后台登录任务。
- **随包提供预编译 Windows x64 程序。** `FN` 安装模式在登录时启动 LockKeyOSD，并禁用 `ShellHWDetection`，避免 Fn+F12 同时触发飞行模式。普通 F12 保留原有功能。只需要三个锁定键提示时可选 `OSD` 模式。

完整解压 `LockKeyOSD-v3.0.3-win-x64.zip`，退出旧版或测试版，运行 `Install.cmd`。从已安装的 3.0.x 升级时，先卸载旧版。独占全屏可能遮挡 G-Helper 的屏幕提示，Fn Lock 仍可切换。

## English

- **Fixed Fn+F12 after sign-in.** LockKeyOSD initializes and finds G-Helper's hidden Fn Lock button. You can switch Fn Lock off immediately when it was saved as On, without opening G-Helper settings first.
- **Fixed games losing focus when toggling Fn Lock.** The shortcut sends a click notification to the hidden button. The sign-in and full-screen switching fixes were tested on the ASUS TUF A15 FA507UV.
- **Improved G-Helper startup handling.** LockKeyOSD waits briefly for G-Helper and can run its existing background logon task when needed.
- **Includes a prebuilt Windows x64 executable.** `FN` installation starts LockKeyOSD at sign-in and disables `ShellHWDetection` to prevent the Airplane Mode action. Standard F12 retains its original behavior. Use `OSD` mode to install just the three lock-key indicators.

Extract the complete ZIP, exit any old or test instance, and run `Install.cmd`. Uninstall a previously installed 3.0.x version before upgrading. Exclusive full-screen games can cover G-Helper's on-screen indicator while the shortcut continues to work.
