# EVO80 Studio

[English](README.en.md)

Evoworks EVO80 键盘的本地设置软件，不用打开网页驱动，也不用联网。一套代码，支持 Windows 和 macOS。

![改键页面](docs/images/keys.png)

> 这是个人制作的非官方软件，与 Evoworks、VIA 没有关联。

## 功能

- **改键**：四个层（Windows、Mac、Windows Fn、Mac Fn），支持组合键，每次写入后都会校验，可以撤销
- **宏**：直接敲键盘录制，也可以手动添加文字、按键和延时
- **灯光**：按键灯和 Logo 灯的效果、亮度、速度、颜色，带实时预览
- **备份**：每次启动后首次连接时自动备份，也可以手动导出和还原
- **断线重连**：拔插或睡眠唤醒后自动重新连接
- **睡眠与连接**：检查 Windows 上的 Interception 驱动，见[下文](#windows多次睡眠后键盘失灵)

![灯光页面](docs/images/lighting.png)

## 下载与安装

在 Releases 页面下载对应的文件：

| 系统 | 文件 | 用法 |
|---|---|---|
| Windows 10 / 11（64 位） | `EVO80-Studio-Windows-x64.zip` | 全部解压后运行 `Evo80Studio.exe` |
| Mac，M 系列芯片 | `EVO80-Studio-Mac-AppleSilicon.zip` | 见 [Mac 安装说明](docs/install-mac.md) |
| Mac，Intel 芯片 | `EVO80-Studio-Mac-Intel.zip` | 见 [Mac 安装说明](docs/install-mac.md) |

不需要另外安装 .NET。

**改设置时要插 USB 线，并把键盘切到有线模式。** 2.4G 接收器不响应设置指令。设置保存在键盘里，改完后用 2.4G 或蓝牙同样有效。

## 测试情况

| 项目 | 状态 |
|---|---|
| Windows 11 + EVO80 有线连接 | 已用真键盘测试改键、写宏和灯光 |
| macOS | 在 GitHub 的 M 系列和 Intel Mac 上能正常打开，**还没有连接键盘验证过** |
| 其他键盘 | 不支持，只识别 EVO80 的设备编号，且固件须为 VIA 协议 12 |

欢迎在 Issues 里反馈，尤其是 Mac 上的使用情况。

## Windows：多次睡眠后键盘失灵

有些改键和宏软件会安装 Interception 驱动。它只支持编号 0–9 的键盘，而键盘每次重新连接都可能占用一个新编号。编号用完后，新连接的键盘就无法输入，重新插拔也没用，只能重启电脑。

“睡眠与连接”页面会显示它是否启用，并可以停用它。停用前会先备份，不删除任何文件，重启后生效。依赖 Interception 的软件会因此失效。

也可以直接使用脚本 [tools/Fix-Interception.ps1](tools/Fix-Interception.ps1)：

```powershell
.\Fix-Interception.ps1            # 只预演，不改系统
.\Fix-Interception.ps1 -Apply     # 停用（需要管理员）
.\Fix-Interception.ps1 -Restore   # 还原（需要管理员）
```

## 从源码构建

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```sh
dotnet run --project src/Evo80Studio                          # 运行
dotnet run --project src/Evo80Studio -- --demo                # 演示模式，不需要键盘
dotnet run --project src/Evo80Studio -- --selftest            # 自动测试，不碰真键盘
```

打包 Windows 版和 Mac 版（在 Windows 上运行，另需 Node.js），结果在 `dist/`：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

代码结构和更多测试命令见 [CONTRIBUTING.md](CONTRIBUTING.md)，键盘通信协议见 [docs/protocol.md](docs/protocol.md)。

## 许可证

[GPL-3.0-or-later](LICENSE)。灯效预览参考了 [QMK](https://github.com/qmk/qmk_firmware) 的效果算法。第三方组件见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
