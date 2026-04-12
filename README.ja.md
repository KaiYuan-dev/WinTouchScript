# WinTouchScript

[中文](README.md) | [English](README.en.md) | 日本語

Windows タッチパッド用の3本指ドラッグツール —— 3本指でスワイプするだけで、マウス左ボタンを長押ししているようにテキスト選択ができます。

## 機能

- **3本指ドラッグ**：タッチパッドに3本指を置いてスワイプすると、マウス左ボタン長押しをシミュレートし、テキスト選択やファイルドラッグが可能
- **システムトレイ**：バックグラウンドで動作し、トレイアイコンで状態を表示（青=動作中、グレー=一時停止）
- **一時停止/再開**：トレイアイコンを右クリックまたはダブルクリックで切り替え
- **自動起動**：トレイメニューからWindows起動時の自動実行をワンクリックで切り替え

## 使用前の設定

**Windowsの3本指ジェスチャーを無効にする必要があります**。そうしないとシステムに横取りされます：

> 設定 → Bluetoothとデバイス → タッチパッド → 3本指ジェスチャー → **何もしない** に設定

## インストール

### ダウンロード

[Releases](../../releases) から `WinTouchScript.exe` をダウンロードして実行するだけです。インストール不要。

### ソースからビルド

```bash
# .NET 8 SDK が必要です
git clone https://github.com/KaiYuan-dev/WinTouchScript.git
cd WinTouchScript

# 自己完結型 exe をビルド（.NET Runtime 不要）
dotnet publish WinTouchScript/WinTouchScript.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

生成された `publish/WinTouchScript.exe` は、依存関係なしで任意の Windows 10/11 PC で実行できます。

## 使い方

1. `WinTouchScript.exe` をダブルクリックして起動 → システムトレイに青い **3** アイコンが表示されます
2. タッチパッドに3本指を置いてスワイプ → 左ボタンが押された状態でカーソルが移動（テキスト選択）
3. 指を離す → 左ボタンが解放されます

### トレイメニュー

| オプション | 説明 |
|-----------|------|
| Pause / Resume | 3本指ドラッグの一時停止/再開 |
| Auto Start | Windows起動時の自動実行を切り替え |
| Exit | アプリケーションを終了 |

## 技術的な実装

- **Raw Input API**：HID タッチパッドデバイスを登録し、生のタッチデータを受信
- **HID 解析**：`HidP_*` 関数でタッチパッドの HID レポートを解析し、指の本数と座標を取得
- **SendInput**：マウス左ボタンの押下/解放とカーソル移動をシミュレート
- **WinForms システムトレイ**：バックグラウンドで動作し、NotifyIcon でステータス表示とメニュー制御

## 動作要件

- Windows 10 / 11
- 高精度タッチパッド（Precision Touchpad）

## ライセンス

MIT
