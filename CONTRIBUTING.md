# 参与开发

欢迎提交 Issue 和 Pull Request。没有 EVO80 也能开发：`--demo` 用内存里的假键盘打开完整界面。

## 代码结构

| 文件（`src/Evo80Studio/`） | 内容 |
|---|---|
| `Via.cs` | HID 通信、VIA 协议、假键盘 |
| `Model.cs` | 键码、键盘布局、宏编解码、备份文件 |
| `LedColor.cs` | 屏幕颜色与 LED 颜色的换算 |
| `Ui.cs` | 外观、键盘绘制、滑块、取色器 |
| `Light.cs` | 灯光面板和灯效预览 |
| `MainWindow.cs` | 主窗口和四个页面 |
| `Tests.cs` | 自动测试和真键盘测试 |

`scripts/` 是打包脚本，`tools/` 是 Interception 停用脚本。

## 测试

在命令后面加参数，例如 `dotnet run --project src/Evo80Studio -- --selftest`：

| 参数 | 作用 |
|---|---|
| `--selftest` | 自动测试，不碰真键盘。提交前请运行 |
| `--demo` | 用假键盘打开界面 |
| `--shots <目录>` | 用假键盘依次打开各页面并截图，同时输出性能数据 |
| `--devicetest` | **会写入真键盘**：先备份，测试改键、宏和灯光，最后恢复原样 |
| `--timing` | **会写入真键盘**：测量读写灯光的耗时，写回的是原值 |
| `--health` | 显示连接检查结果 |

改动 `Via.cs` 后，如果手边有键盘，请再运行 `--devicetest`。

## 发布新版本

1. 修改 `Evo80Studio.csproj` 里的 `Version`，并更新 `CHANGELOG.md`。
2. 推送标签，例如 `v2.0.0`。GitHub Actions 会打包、在 Mac 上试运行，并建立一个 Release 草稿。
3. 检查草稿后手动发布。

提交的代码按 GPL-3.0-or-later 授权。请不要提交个人键盘备份或厂家图片。
