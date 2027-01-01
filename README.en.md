# EVO80 Studio

[中文](README.md)

A local configuration app for the Evoworks EVO80 keyboard. No web driver and no internet connection needed. One codebase for Windows and macOS. The interface is currently in Chinese only.

![Keymap page](docs/images/keys.png)

> This is an unofficial personal project, not affiliated with Evoworks or VIA.

## Features

- **Keymap**: four layers (Windows, Mac, Windows Fn, Mac Fn), modifier combinations, verification after every write, undo
- **Macros**: record by typing, or add text, keys and delays by hand
- **Lighting**: effect, brightness, speed and colour for the key and logo lights, with a live preview
- **Backup**: automatic on the first connection after each launch, plus manual export and restore
- **Reconnect**: reconnects after unplugging or waking from sleep
- **Connection check**: detects the Interception driver on Windows ([details](#windows-keyboard-stops-working-after-several-sleeps))

## Install

Get the file for your system from the Releases page. You do not need to install .NET.

| System | File | How to run |
|---|---|---|
| Windows 10 / 11, 64-bit | `EVO80-Studio-Windows-x64.zip` | Extract everything, then run `Evo80Studio.exe` |
| Mac, Apple silicon | `EVO80-Studio-Mac-AppleSilicon.zip` | See the [Mac instructions](docs/install-mac.md#english) |
| Mac, Intel | `EVO80-Studio-Mac-Intel.zip` | See the [Mac instructions](docs/install-mac.md#english) |

**To change settings, connect the USB cable and switch the keyboard to wired mode.** The 2.4G receiver does not answer configuration commands. Settings are stored in the keyboard and also apply over 2.4G and Bluetooth.

## Test status

| Item | Status |
|---|---|
| Windows 11 with a wired EVO80 | Keymap, macro and lighting writes tested on a real keyboard |
| macOS | Opens on GitHub's Apple silicon and Intel Macs, but **has not been tested with the keyboard connected** |
| Other keyboards | Not supported. Only the EVO80 device IDs with VIA protocol 12 are recognised |

## Windows: keyboard stops working after several sleeps

Some remapping and macro tools install the Interception driver. It supports only keyboard numbers 0–9, and a keyboard may take a new number each time it reconnects. Once the numbers run out, newly connected keyboards cannot type until you restart the PC.

The app can detect and disable the driver. It makes a backup first, deletes no files, and takes effect after a restart. Software that depends on Interception will stop working. You can also run [tools/Fix-Interception.ps1](tools/Fix-Interception.ps1) directly: no arguments for a dry run, `-Apply` to disable, `-Restore` to undo.

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project src/Evo80Studio                 # run
dotnet run --project src/Evo80Studio -- --demo       # demo mode, no keyboard needed
dotnet run --project src/Evo80Studio -- --selftest   # automated tests, no keyboard needed
```

To build all packages on Windows (also needs Node.js), run `scripts\publish.ps1`. See [CONTRIBUTING.md](CONTRIBUTING.md) and [docs/protocol.md](docs/protocol.md) (both in Chinese).

## License

[GPL-3.0-or-later](LICENSE). The lighting preview is based on effect algorithms from [QMK](https://github.com/qmk/qmk_firmware). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for third-party components.
