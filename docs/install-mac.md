# Mac 安装说明

建议使用 macOS 14 或更新的系统。

1. **选对文件。** M 系列芯片用 `EVO80-Studio-Mac-AppleSilicon.zip`，Intel 芯片用 `EVO80-Studio-Mac-Intel.zip`。在苹果菜单 > 关于本机里可以看到芯片型号。
2. **解压**，把 EVO80 Studio 拖进“应用程序”。
3. **第一次打开前**，在“终端”里运行下面这一行。软件没有苹果开发者签名，不做这一步可能会被系统拦下。

   ```sh
   xattr -cr "/Applications/EVO80 Studio.app" && codesign --force --deep --sign - "/Applications/EVO80 Studio.app"
   ```

   它只处理这一个软件：去掉“从网上下载”的标记，再用本机签名。请只对你信任来源的文件这样做。
4. **插上 USB 线**，把键盘切到有线模式，再打开软件。

如果提示无法打开键盘，到系统设置 > 隐私与安全性 > 输入监控里允许 EVO80 Studio，然后重新打开软件。

自动备份保存在 `~/Library/Application Support/EVO80 Studio/backups`。

## English

macOS 14 or later is recommended.

1. Download the Apple silicon or Intel package to match your Mac, extract it, and move EVO80 Studio to Applications.
2. The app is not signed with an Apple developer certificate. Before the first launch, run this in Terminal. It removes the download mark from this app and signs it locally. Only do this for files from a source you trust.

   ```sh
   xattr -cr "/Applications/EVO80 Studio.app" && codesign --force --deep --sign - "/Applications/EVO80 Studio.app"
   ```
3. Connect the USB cable, switch the keyboard to wired mode, and open the app.

If the app cannot open the keyboard, allow it in System Settings > Privacy & Security > Input Monitoring, then reopen it.
