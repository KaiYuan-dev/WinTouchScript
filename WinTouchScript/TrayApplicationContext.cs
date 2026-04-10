using System.Drawing;
using Microsoft.Win32;

namespace WinTouchScript;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string AppName = "WinTouchScript";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    private readonly NotifyIcon _notifyIcon;
    private readonly TouchpadManager _manager;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _autoStartItem;
    private bool _enabled = true;

    public TrayApplicationContext()
    {
        _manager = new TouchpadManager();
        _manager.StatusChanged += OnStatusChanged;

        // Create context menu
        _toggleItem = new ToolStripMenuItem("Pause", null, OnToggleClick);
        _autoStartItem = new ToolStripMenuItem("Auto Start", null, OnAutoStartClick)
        {
            Checked = IsAutoStartEnabled()
        };

        var exitItem = new ToolStripMenuItem("Exit", null, OnExitClick);

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("WinTouchScript") { Enabled = false, Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_toggleItem);
        menu.Items.Add(_autoStartItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        // Create tray icon
        _notifyIcon = new NotifyIcon
        {
            Icon = CreateIcon(Color.DodgerBlue),
            Text = "WinTouchScript - Running",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += OnToggleClick;

        // Start
        _manager.Start();

        _notifyIcon.ShowBalloonTip(2000, "WinTouchScript",
            "Three-finger touchpad drag is active.\nRight-click tray icon to control.",
            ToolTipIcon.Info);
    }

    private void OnStatusChanged(string status)
    {
        if (_notifyIcon.Icon != null)
        {
            _notifyIcon.Text = $"WinTouchScript - {status}";
        }
    }

    private void OnToggleClick(object? sender, EventArgs e)
    {
        _enabled = !_enabled;
        if (_enabled)
        {
            _manager.Resume();
            _toggleItem.Text = "Pause";
            _notifyIcon.Icon = CreateIcon(Color.DodgerBlue);
            _notifyIcon.Text = "WinTouchScript - Running";
            _notifyIcon.ShowBalloonTip(1000, "WinTouchScript", "Resumed", ToolTipIcon.Info);
        }
        else
        {
            _manager.Pause();
            _toggleItem.Text = "Resume";
            _notifyIcon.Icon = CreateIcon(Color.Gray);
            _notifyIcon.Text = "WinTouchScript - Paused";
            _notifyIcon.ShowBalloonTip(1000, "WinTouchScript", "Paused", ToolTipIcon.Info);
        }
    }

    private void OnExitClick(object? sender, EventArgs e)
    {
        _manager.Stop();
        _manager.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Application.Exit();
    }

    private void OnAutoStartClick(object? sender, EventArgs e)
    {
        bool current = IsAutoStartEnabled();
        SetAutoStart(!current);
        _autoStartItem.Checked = !current;

        _notifyIcon.ShowBalloonTip(1000, AppName,
            !current ? "Auto start enabled" : "Auto start disabled",
            ToolTipIcon.Info);
    }

    private static bool IsAutoStartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return key?.GetValue(AppName) != null;
    }

    private static void SetAutoStart(bool enable)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key == null) return;

        if (enable)
        {
            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            key.SetValue(AppName, $"\"{exePath}\"");
        }
        else
        {
            key.DeleteValue(AppName, false);
        }
    }

    /// <summary>
    /// Generates a simple colored circle icon programmatically (no .ico file needed as fallback).
    /// </summary>
    private static Icon CreateIcon(Color color)
    {
        var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            // Outer circle
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 2, 2, 28, 28);

            // "3" text in center
            using var font = new Font("Segoe UI", 14, FontStyle.Bold);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("3", font, Brushes.White, new RectangleF(0, 0, 32, 32), sf);
        }

        var handle = bmp.GetHicon();
        return Icon.FromHandle(handle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _manager.Stop();
            _manager.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
