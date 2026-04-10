using System.Runtime.InteropServices;
using static WinTouchScript.NativeMethods;

namespace WinTouchScript;

/// <summary>
/// Manages touchpad raw input, detects 3-finger gestures, and simulates mouse drag.
/// </summary>
internal sealed class TouchpadManager : IDisposable
{
    private Thread? _messageThread;
    private uint _messageThreadId;
    private volatile bool _running;
    private volatile bool _paused;
    private IntPtr _hWnd;

    // Per-device cached data
    private readonly Dictionary<IntPtr, DeviceInfo> _devices = new();

    // Gesture state
    private bool _isDragging;
    private double _lastAvgX;
    private double _lastAvgY;
    private int _lastContactCount;

    // Sensitivity: how many screen pixels per touchpad unit of movement
    private double _scaleX = 1.0;
    private double _scaleY = 1.0;

    // Keep delegate alive to prevent GC
    private WndProc? _wndProcDelegate;

    public event Action<string>? StatusChanged;

    private sealed class DeviceInfo
    {
        public IntPtr PreparsedData;
        public HIDP_CAPS Caps;
        public int PreparsedSize;

        // Link collection indices for each finger's X/Y
        public List<FingerCaps> Fingers = new();
        public ushort ContactCountLinkCollection;
        public bool HasContactCount;

        // Logical ranges for scaling
        public int LogicalMaxX;
        public int LogicalMaxY;
    }

    private struct FingerCaps
    {
        public ushort LinkCollection;
    }

    public void Start()
    {
        _running = true;
        _messageThread = new Thread(MessageLoop)
        {
            Name = "TouchpadRawInput",
            IsBackground = true
        };
        _messageThread.Start();

        // Wait for window creation
        while (_running && _hWnd == IntPtr.Zero)
            Thread.Sleep(10);
    }

    public void Pause()
    {
        _paused = true;
        if (_isDragging)
        {
            _isDragging = false;
            SimulateMouseUp();
        }
    }

    public void Resume()
    {
        _paused = false;
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;

        if (_messageThreadId != 0)
            PostThreadMessage(_messageThreadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);

        _messageThread?.Join(2000);

        if (_isDragging)
            SimulateMouseUp();
    }

    public void Dispose()
    {
        Stop();
        foreach (var dev in _devices.Values)
        {
            if (dev.PreparsedData != IntPtr.Zero)
                Marshal.FreeHGlobal(dev.PreparsedData);
        }
        _devices.Clear();
    }

    private void MessageLoop()
    {
        _messageThreadId = GetCurrentThreadId();

        var hInstance = GetModuleHandle(null);

        _wndProcDelegate = WndProcHandler;

        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = _wndProcDelegate,
            hInstance = hInstance,
            lpszClassName = "WinTouchScriptHidden"
        };

        var atom = RegisterClassEx(ref wc);
        if (atom == 0)
        {
            Console.Error.WriteLine($"RegisterClassEx failed: {Marshal.GetLastWin32Error()}");
            return;
        }

        _hWnd = CreateWindowEx(0, wc.lpszClassName, "WinTouchScript",
            0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, hInstance, IntPtr.Zero);

        if (_hWnd == IntPtr.Zero)
        {
            Console.Error.WriteLine($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
            return;
        }

        // Register for touchpad raw input
        var rid = new RAWINPUTDEVICE[]
        {
            new()
            {
                UsagePage = HID_USAGE_PAGE_DIGITIZER,
                Usage = HID_USAGE_DIGITIZER_TOUCHPAD,
                Flags = RIDEV_INPUTSINK,
                Target = _hWnd
            }
        };

        if (!RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
        {
            Console.Error.WriteLine($"RegisterRawInputDevices failed: {Marshal.GetLastWin32Error()}");
            Console.Error.WriteLine("No precision touchpad detected or it doesn't support raw input.");
            return;
        }

        Console.WriteLine("Touchpad raw input registered successfully.");
        Console.WriteLine("Three-finger swipe will simulate left mouse button hold for text selection.");
        Console.WriteLine();

        while (_running && GetMessage(out var msg, IntPtr.Zero, 0, 0))
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    private IntPtr WndProcHandler(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_INPUT)
        {
            ProcessRawInput(lParam);
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private unsafe void ProcessRawInput(IntPtr lParam)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();

        // Get required buffer size
        GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize);
        if (size == 0) return;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) == unchecked((uint)-1))
                return;

            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            if (header.Type != RIM_TYPEHID) return;

            // Get or create device info
            var deviceInfo = GetOrCreateDeviceInfo(header.Device);
            if (deviceInfo == null) return;

            // Parse RAWHID after the header
            var hidOffset = buffer + (int)headerSize;
            var rawHid = Marshal.PtrToStructure<RAWHID>(hidOffset);
            if (rawHid.SizeHid == 0 || rawHid.Count == 0) return;

            // HID report data starts after RAWHID header (2 * uint = 8 bytes)
            var reportData = hidOffset + 8;

            // Process each HID report
            for (uint i = 0; i < rawHid.Count; i++)
            {
                var report = reportData + (int)(i * rawHid.SizeHid);
                ProcessHidReport(deviceInfo, report, rawHid.SizeHid);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private DeviceInfo? GetOrCreateDeviceInfo(IntPtr hDevice)
    {
        if (_devices.TryGetValue(hDevice, out var info))
            return info;

        // Get preparsed data size
        uint preparsedSize = 0;
        GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, IntPtr.Zero, ref preparsedSize);
        if (preparsedSize == 0) return null;

        var preparsedData = Marshal.AllocHGlobal((int)preparsedSize);
        if (GetRawInputDeviceInfo(hDevice, RIDI_PREPARSEDDATA, preparsedData, ref preparsedSize) == unchecked((uint)-1))
        {
            Marshal.FreeHGlobal(preparsedData);
            return null;
        }

        info = new DeviceInfo
        {
            PreparsedData = preparsedData,
            PreparsedSize = (int)preparsedSize
        };

        if (HidP_GetCaps(preparsedData, out info.Caps) != HIDP_STATUS_SUCCESS)
        {
            Marshal.FreeHGlobal(preparsedData);
            return null;
        }

        // Discover value caps to find contact count and finger positions
        DiscoverDeviceCaps(info);

        _devices[hDevice] = info;

        Console.WriteLine($"Touchpad device initialized. Fingers supported: {info.Fingers.Count}, " +
                          $"LogicalMax: ({info.LogicalMaxX}, {info.LogicalMaxY})");

        // Compute scale factors based on screen resolution and touchpad logical range
        if (info.LogicalMaxX > 0 && info.LogicalMaxY > 0)
        {
            // Use a sensitivity multiplier - touchpad coordinates are typically 0..~1000-4000
            // We want natural-feeling cursor movement
            _scaleX = 1920.0 / info.LogicalMaxX * 1.0;
            _scaleY = 1080.0 / info.LogicalMaxY * 1.0;
        }

        return info;
    }

    private void DiscoverDeviceCaps(DeviceInfo info)
    {
        // Get value caps
        ushort numValueCaps = info.Caps.NumberInputValueCaps;
        if (numValueCaps == 0) return;

        var valueCaps = new HIDP_VALUE_CAPS[numValueCaps];
        HidP_GetValueCaps(HidP_Input, valueCaps, ref numValueCaps, info.PreparsedData);

        // Find contact count (Usage Page 0x0D, Usage 0x54)
        // Find X/Y per link collection (finger)
        var fingerCollections = new Dictionary<ushort, bool>(); // link collection -> has X

        foreach (var cap in valueCaps)
        {
            if (cap.UsagePage == HID_USAGE_PAGE_DIGITIZER && cap.UsageMin == HID_USAGE_DIGITIZER_CONTACT_COUNT)
            {
                info.HasContactCount = true;
                info.ContactCountLinkCollection = cap.LinkCollection;
            }
            else if (cap.UsagePage == HID_USAGE_PAGE_GENERIC && cap.UsageMin == HID_USAGE_GENERIC_X)
            {
                // This link collection has an X axis - it's a finger
                if (cap.LinkUsagePage == HID_USAGE_PAGE_DIGITIZER && cap.LinkUsage == HID_USAGE_DIGITIZER_FINGER)
                {
                    fingerCollections[cap.LinkCollection] = true;
                    if (cap.LogicalMax > info.LogicalMaxX)
                        info.LogicalMaxX = cap.LogicalMax;
                }
            }
            else if (cap.UsagePage == HID_USAGE_PAGE_GENERIC && cap.UsageMin == HID_USAGE_GENERIC_Y)
            {
                if (cap.LinkUsagePage == HID_USAGE_PAGE_DIGITIZER && cap.LinkUsage == HID_USAGE_DIGITIZER_FINGER)
                {
                    if (cap.LogicalMax > info.LogicalMaxY)
                        info.LogicalMaxY = cap.LogicalMax;
                }
            }
        }

        foreach (var linkCol in fingerCollections.Keys.OrderBy(k => k))
        {
            info.Fingers.Add(new FingerCaps { LinkCollection = linkCol });
        }

        if (!info.HasContactCount)
            Console.Error.WriteLine("Warning: Device does not report Contact Count.");
    }

    private void ProcessHidReport(DeviceInfo info, IntPtr report, uint reportLength)
    {
        if (!info.HasContactCount || _paused) return;

        // Read contact count
        if (HidP_GetUsageValue(HidP_Input, HID_USAGE_PAGE_DIGITIZER, info.ContactCountLinkCollection,
                HID_USAGE_DIGITIZER_CONTACT_COUNT, out uint contactCount,
                info.PreparsedData, report, reportLength) != HIDP_STATUS_SUCCESS)
            return;

        int count = (int)contactCount;

        if (count == 3)
        {
            // Read average finger position
            double sumX = 0, sumY = 0;
            int validFingers = 0;

            for (int i = 0; i < Math.Min(count, info.Fingers.Count); i++)
            {
                var finger = info.Fingers[i];

                if (HidP_GetUsageValue(HidP_Input, HID_USAGE_PAGE_GENERIC, finger.LinkCollection,
                        HID_USAGE_GENERIC_X, out uint x,
                        info.PreparsedData, report, reportLength) == HIDP_STATUS_SUCCESS &&
                    HidP_GetUsageValue(HidP_Input, HID_USAGE_PAGE_GENERIC, finger.LinkCollection,
                        HID_USAGE_GENERIC_Y, out uint y,
                        info.PreparsedData, report, reportLength) == HIDP_STATUS_SUCCESS)
                {
                    sumX += x;
                    sumY += y;
                    validFingers++;
                }
            }

            if (validFingers > 0)
            {
                double avgX = sumX / validFingers;
                double avgY = sumY / validFingers;

                if (!_isDragging)
                {
                    // Start dragging
                    _isDragging = true;
                    _lastAvgX = avgX;
                    _lastAvgY = avgY;
                    SimulateMouseDown();
                    StatusChanged?.Invoke("Dragging");
                }
                else
                {
                    // Continue dragging - move cursor
                    double deltaX = (avgX - _lastAvgX) * _scaleX;
                    double deltaY = (avgY - _lastAvgY) * _scaleY;
                    _lastAvgX = avgX;
                    _lastAvgY = avgY;

                    if (Math.Abs(deltaX) > 0.5 || Math.Abs(deltaY) > 0.5)
                    {
                        SimulateMouseMove((int)deltaX, (int)deltaY);
                    }
                }
            }
        }
        else if (_isDragging && count < 3)
        {
            // End dragging
            _isDragging = false;
            SimulateMouseUp();
            StatusChanged?.Invoke("Running");
        }

        _lastContactCount = count;
    }

    private static void SimulateMouseDown()
    {
        var inputs = new INPUT[]
        {
            new()
            {
                Type = INPUT_MOUSE,
                Mi = new MOUSEINPUT { Flags = MOUSEEVENTF_LEFTDOWN }
            }
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    private static void SimulateMouseUp()
    {
        var inputs = new INPUT[]
        {
            new()
            {
                Type = INPUT_MOUSE,
                Mi = new MOUSEINPUT { Flags = MOUSEEVENTF_LEFTUP }
            }
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    private static void SimulateMouseMove(int dx, int dy)
    {
        var inputs = new INPUT[]
        {
            new()
            {
                Type = INPUT_MOUSE,
                Mi = new MOUSEINPUT
                {
                    Dx = dx,
                    Dy = dy,
                    Flags = MOUSEEVENTF_MOVE
                }
            }
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }
}
