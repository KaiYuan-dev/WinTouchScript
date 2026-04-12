# WinTouchScript

中文 | [English](README.en.md) | [日本語](README.ja.md)

Windows 触摸板三指拖拽工具 —— 三指滑动触摸板即可选中文本，如同长按鼠标左键拖拽。

## 功能

- **三指拖拽**：三指放在触摸板上滑动，模拟按住鼠标左键，实现文本选中、文件拖拽等操作
- **系统托盘**：后台运行，托盘图标显示运行状态（蓝色=运行中，灰色=已暂停）
- **暂停/恢复**：右键托盘图标或双击图标切换
- **开机自启动**：右键托盘菜单一键开关

## 使用前设置

**必须先关闭 Windows 系统的三指手势**，否则系统会拦截三指操作：

> 设置 → 蓝牙和设备 → 触摸板 → 三指手势 → 设为 **无**

## 安装

### 下载运行

从 [Releases](../../releases) 下载 `WinTouchScript.exe`，放到任意目录双击运行即可。

### 从源码构建

```bash
# 需要 .NET 8 SDK
git clone https://github.com/your-username/WinTouchScript.git
cd WinTouchScript

# 构建独立 exe（无需安装 .NET Runtime）
dotnet publish WinTouchScript/WinTouchScript.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

生成的 `publish/WinTouchScript.exe` 可在任意 Windows 10/11 电脑上直接运行。

## 使用说明

1. 双击 `WinTouchScript.exe` 启动，托盘区出现蓝色 **3** 图标
2. 三指放在触摸板上滑动 → 自动按住左键并移动光标（选中文本）
3. 抬起手指 → 释放左键

### 托盘菜单

| 选项 | 说明 |
|------|------|
| Pause / Resume | 暂停或恢复三指拖拽功能 |
| Auto Start | 开关开机自启动 |
| Exit | 退出程序 |

## 技术实现

- **Raw Input API**：注册 HID 触摸板设备，接收原始触控数据
- **HID 解析**：通过 `HidP_*` 系列函数解析触摸板 HID 报告，提取手指数量和坐标
- **SendInput**：模拟鼠标左键按下/释放和光标移动
- **WinForms 系统托盘**：后台运行，NotifyIcon 提供状态显示和菜单控制

## 系统要求

- Windows 10 / 11
- 精确式触摸板（Precision Touchpad）

## License

MIT
