# WinTouchScript

[中文](README.md) | English | [日本語](README.ja.md)

A Windows touchpad utility that enables three-finger drag — swipe with three fingers to select text, just like holding the left mouse button.

## Features

- **Three-finger drag**: Place three fingers on the touchpad and swipe to simulate holding the left mouse button for text selection, file dragging, etc.
- **System tray**: Runs in the background with a tray icon showing status (blue = active, gray = paused)
- **Pause / Resume**: Right-click the tray icon or double-click to toggle
- **Auto-start**: One-click toggle in the tray menu to launch on Windows startup

## Setup Before Use

**You must disable Windows three-finger gestures first**, otherwise the system will intercept them:

> Settings → Bluetooth & devices → Touchpad → Three-finger gestures → Set to **Nothing**

## Installation

### Download

Download `WinTouchScript.exe` from [Releases](../../releases) and run it — no installation required.

### Build from Source

```bash
# Requires .NET 8 SDK
git clone https://github.com/KaiYuan-dev/WinTouchScript.git
cd WinTouchScript

# Build self-contained exe (no .NET Runtime needed)
dotnet publish WinTouchScript/WinTouchScript.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The generated `publish/WinTouchScript.exe` can run on any Windows 10/11 PC without dependencies.

## Usage

1. Double-click `WinTouchScript.exe` to launch — a blue **3** icon appears in the system tray
2. Place three fingers on the touchpad and swipe → left mouse button is held and cursor moves (selects text)
3. Lift your fingers → left mouse button is released

### Tray Menu

| Option | Description |
|--------|-------------|
| Pause / Resume | Pause or resume three-finger drag |
| Auto Start | Toggle launch on Windows startup |
| Exit | Quit the application |

## Technical Implementation

- **Raw Input API**: Registers HID touchpad devices to receive raw touch data
- **HID Parsing**: Uses `HidP_*` functions to parse touchpad HID reports, extracting finger count and coordinates
- **SendInput**: Simulates mouse left button press/release and cursor movement
- **WinForms System Tray**: Runs in the background with NotifyIcon for status display and menu control

## Requirements

- Windows 10 / 11
- Precision Touchpad

## License

MIT
