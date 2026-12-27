# DualMouse

[![CI](https://github.com/trizd/dualmouse/actions/workflows/ci.yml/badge.svg)](https://github.com/trizd/dualmouse/actions/workflows/ci.yml)

[English](README.md) · [官网](https://dualmouse.com) · [下载发布版](https://github.com/trizd/dualmouse/releases/latest) · [MIT 协议](LICENSE)

DualMouse 可以为 Windows 10/11 上的每只鼠标分别记住左右手设置。两只鼠标共用一个系统光标，移动或滚动另一只鼠标即可切换主键。

[试用交互演示](https://dualmouse.com/zh-CN/#preview) · [发布前检查清单](RELEASING.md)

<p align="center">
  <img src="assets/screenshots/settings-zh-CN.png" alt="DualMouse Windows 设置窗口，显示两只鼠标分别配置为左手模式与右手模式" width="340">
</p>

## 第一次使用

1. 从 [GitHub Releases](https://github.com/trizd/dualmouse/releases/latest) 下载 **DualMouse.exe**（或按下方说明从源码编译）并运行。
2. 移动左手使用的鼠标，在“使用中”的卡片选择“左手 (L)”。此时物理右键为主键。
3. 移动另一只鼠标，选择“右手 (R)”。新设备默认使用此模式，物理左键为主键。
4. 点击“完成”。设置会自动保存，程序继续在托盘运行。

> **SmartScreen 与校验提示：** 发布的 `DualMouse.exe` 由 GitHub Actions 直接从本仓库源码构建，目前未进行代码签名，首次运行时 Windows SmartScreen 可能会提示“未知发布者”。建议核对同版本发布的 `DualMouse.exe.sha256` 校验值，或直接在本机用源码编译。

设置窗口获得焦点时，可按 **L** 或 **R** 设置当前设备。单击托盘图标重新打开窗口，右键菜单可切换语言或退出程序。橙色左箭头代表左手模式，蓝色右箭头代表右手模式。

## 使用注意事项

- 程序通过 Windows Raw Input 识别设备，改变的是系统全局主键。窗口显示最近使用的两只设备，第三只设备会替换最久未用的卡片，已保存的配置仍然保留。
- 换鼠标后建议先移动或滚动，再点击。完全静止时首次点击可能沿用上一只鼠标的设置。只有一只鼠标参与按键操作时，可在松开全部按键后切换。
- 在托盘右键菜单勾选**暂停自动切换**可手动暂停。暂停时箭头变灰，主键由 Windows 管理，DualMouse 禁用左右手切换和 L/R 快捷键。恢复后重新应用当前设备的配置。重启程序会清除手动暂停状态。
- 拖动期间暂停自动切换。多只鼠标同时按键时，松键后保持原模式。
- 触控板兼容性取决于驱动。程序将设备句柄为零的鼠标输入归入触控板。
- 托盘菜单提供 18 个语言及地区选项，默认跟随系统，未匹配时使用英语。

按住鼠标按键时，手动切换左右手、暂停和恢复操作会被忽略。请松开所有按键后重试。

## 编译与测试

在安装了 .NET Framework 4.8 的 Windows 桌面环境中，用 PowerShell 进入项目根目录并运行以下命令。

```powershell
.\run-tests.ps1
.\build.ps1
```

脚本调用 .NET Framework 自带的 C# 编译器，生成的 **DualMouse.exe** 已嵌入图标、应用清单和语言资源。重新编译前请从托盘退出正在运行的同名程序。测试时会短暂显示窗口和菜单，设备切换采用模拟输入，实体鼠标兼容性仍需实机验证。

## Windows 主键与开机启动

DualMouse 通过 Windows Raw Input 识别当前鼠标。当另一只鼠标接管时，程序调用 Windows 的 `SwapMouseButton` 接口切换主键，影响当前会话中的所有应用。左手模式以物理右键为主键，右手模式以物理左键为主键。程序不会改写 Windows 保存的主键偏好。程序切换过主键后，暂停或正常退出会恢复系统偏好。如果程序被强制结束，可在 Windows 设置中搜索“鼠标”，手动恢复主键。

**首次使用默认不勾选“开机启动”。** 升级时保留已有启动项。只有在主窗口或托盘菜单中主动勾选后，程序才会在当前用户的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下写入 `DualMouse` 启动项。取消勾选即可删除该项。移动程序前，请先取消勾选并退出，到新位置后可按需重新勾选。

## 隐私声明

DualMouse 可完全离线使用，不发送遥测数据，不在后台联网，也不自动检查更新。只有主动点击界面上的网站链接，才会调用默认浏览器访问 dualmouse.com。

鼠标移动、按键和滚轮事件仅在本机处理，不保存操作历史。设备路径、名称和左右手偏好保存在 `%LOCALAPPDATA%\DualMouse\config.json`，语言偏好保存在同一目录的 `language.txt`。设备路径可能包含唯一标识，公开提交问题时请先隐去这些信息。

主配置丢失或无效时，DualMouse 会尝试从 `config.json.bak` 恢复上一版有效设置。明确保存的空设备列表不会触发恢复。损坏文件在本机最多保留 5 份，文件名为 `config.json.corrupt-*.bak`。备份也可能含有设备唯一标识，分享前请先脱敏。

## 卸载

1. 如果已启用“开机启动”，请先取消勾选。
2. 右键单击托盘图标，选择“退出”，再删除 **DualMouse.exe**。
3. 如需清除个人设置和全部本地备份，请删除 `%LOCALAPPDATA%\DualMouse` 文件夹。旧版本可能在 `HKCU\Software\DualMouse` 下留有已停用的 `StartupInitialized` 标记。

## 源码目录

| 路径 | 用途 |
| --- | --- |
| `src/Core/` | 移动阈值、按键状态、切换逻辑与设备槽位 |
| `src/Devices/` 与 `src/Interop/` | Raw Input、设备识别与 Windows API 封装 |
| `src/UI/` | 设置窗口、控件与托盘图标 |
| `src/Services/` | 设备偏好配置与语言选择 |
| `src/DualMouseContext.cs` | 输入处理、托盘菜单与开机启动集成 |
| `languages/` 与 `assets/` | 多语言翻译与应用图标 |
| `tests/` | 回归测试 |
| `site/` | 面向 `dualmouse.com` 的中英双语静态官网（Cloudflare Workers Static Assets） |

## 贡献、安全与协议

- 参与贡献与翻译：见 [CONTRIBUTING.md](CONTRIBUTING.md)。
- 安全漏洞报告：见 [SECURITY.md](SECURITY.md)。
- 版本变更记录：见 [CHANGELOG.md](CHANGELOG.md)。
- 采用 [MIT 协议](LICENSE) 开源。
