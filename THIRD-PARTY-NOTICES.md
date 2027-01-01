# 第三方组件

EVO80 Studio 以 GPL-3.0-or-later 发布，使用了下列组件。发布包的 `licenses` 目录附有许可证原文（Mac 版在 `EVO80 Studio.app/Contents/Resources/licenses`）。

| 组件 | 用途 | 许可证 |
|---|---|---|
| [.NET](https://github.com/dotnet/runtime) | 运行环境 | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 界面框架，Copyright The AvaloniaUI Project | MIT |
| [SkiaSharp / Skia](https://github.com/mono/SkiaSharp) | 绘图 | MIT / BSD-3-Clause |
| [HarfBuzzSharp / HarfBuzz](https://github.com/mono/SkiaSharp) | 文字排版 | MIT / Old MIT |
| [ANGLE](https://chromium.googlesource.com/angle/angle) | Windows 图形加速 | BSD-3-Clause |
| [HidSharp](https://software.seekye.com/hidsharp) | HID 通信，Copyright James F. Bellinger | Apache-2.0 |

## 参考的项目

- [QMK Firmware](https://github.com/qmk/qmk_firmware)（GPL-2.0-or-later）：灯效预览参考了它的 RGB Matrix 效果算法，按键编码沿用它的定义。
- [VIA](https://www.caniusevia.com/)：键盘通信协议。

EVO80、Evoworks、VIA、Interception 等名称属于各自的所有者，这里仅用于说明兼容性。

## Avalonia 许可证原文

```text
The MIT License (MIT)

Copyright 2013-2026 (c) The AvaloniaUI Project

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```
