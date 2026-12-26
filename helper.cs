using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("PhoneUi Host Helper")]
[assembly: AssemblyDescription("Windows local hardware and input bridge for PhoneUi")]
[assembly: AssemblyProduct("PhoneUi")]
[assembly: AssemblyCompany("PhoneUi")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PhoneUiHelper
{
    // ---- Core Audio COM Interfaces ----
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumerator { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PROPVARIANT
    {
        public ushort vt;
        public ushort r1;
        public ushort r2;
        public ushort r3;
        public IntPtr p;
        public IntPtr p2;
    }

    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PROPERTYKEY pkey);
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    internal class PolicyConfigClient { }

    [Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        int GetMixFormat(string id, IntPtr fmt);
        int GetDeviceFormat(string id, int def, IntPtr fmt);
        int ResetDeviceFormat(string id);
        int SetDeviceFormat(string id, IntPtr fmt1, IntPtr fmt2);
        int GetProcessingPeriod(string id, int def, IntPtr p1, IntPtr p2);
        int SetProcessingPeriod(string id, IntPtr p1);
        int GetShareMode(string id, IntPtr mode);
        int SetShareMode(string id, IntPtr mode);
        int GetPropertyValue(string id, int bFxStore, IntPtr key, IntPtr val);
        int SetPropertyValue(string id, int bFxStore, IntPtr key, IntPtr val);
        int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, int role);
        int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, int visible);
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out int pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        int GetAudioSessionControl(IntPtr AudioSessionGuid, uint StreamFlags, out IntPtr SessionControl);
        int GetSimpleAudioVolume(IntPtr AudioSessionGuid, uint StreamFlags, out IntPtr AudioVolume);
        int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
    }

    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        int GetCount(out int SessionCount);
        int GetSession(int SessionCount, out IAudioSessionControl Session);
    }

    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl
    {
        int GetState(out int pRetVal);
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetGroupingParam(out Guid pRetVal);
        int SetGroupingParam(ref Guid Override, ref Guid EventContext);
        int RegisterAudioSessionNotification(IntPtr NewNotifications);
        int UnregisterAudioSessionNotification(IntPtr NewNotifications);
    }

    [Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        int GetState(out int pRetVal);
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
        int GetGroupingParam(out Guid pRetVal);
        int SetGroupingParam(ref Guid Override, ref Guid EventContext);
        int RegisterAudioSessionNotification(IntPtr NewNotifications);
        int UnregisterAudioSessionNotification(IntPtr NewNotifications);
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int GetProcessId(out uint pRetVal);
        int IsSystemSoundsSession();
    }

    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        int SetMasterVolume(float fLevel, ref Guid EventContext);
        int GetMasterVolume(out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    class Program
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static readonly Guid EmptyGuid = Guid.Empty;
        static readonly Dictionary<string, string> IconCache = new Dictionary<string, string>();

        // ---- Win32 Input APIs ----
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        const uint INPUT_MOUSE = 0;
        const uint INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_KEYUP = 0x0002;
        const uint KEYEVENTF_UNICODE = 0x0004;
        const uint MOUSEEVENTF_MOVE = 0x0001;
        const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        const uint MOUSEEVENTF_LEFTUP = 0x0004;
        const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        const uint MOUSEEVENTF_WHEEL = 0x0800;

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        static extern bool SetCursorPos(int X, int Y);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [DllImport("user32.dll")]
        static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll")]
        static extern bool DrawIcon(IntPtr hDC, int X, int Y, IntPtr hIcon);

        [DllImport("user32.dll")]
        static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        static extern bool StretchBlt(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest, IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, int rop);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        static IntPtr s_memDc = IntPtr.Zero;
        static IntPtr s_dibHandle = IntPtr.Zero;
        static IntPtr s_oldObj = IntPtr.Zero;
        static int s_dibW = 0, s_dibH = 0;

        [DllImport("user32.dll")]
        static extern bool LockWorkStation();

        [DllImport("powrprof.dll", SetLastError = true)]
        static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        // ---- DDC/CI External Monitor Brightness ----
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        static Bitmap s_outBmp = null;
        static ImageCodecInfo s_jpegCodec = null;
        static readonly MemoryStream s_jpegMs = new MemoryStream(131072);

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            if (args != null && args.Length > 0 && args[0] == "--stream")
            {
                RunBinaryStreamLoop();
                return;
            }
            Json.MaxJsonLength = int.MaxValue;
            Console.InputEncoding = Encoding.UTF8;
            Console.OutputEncoding = Encoding.UTF8;

            string line;
            while ((line = Console.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var req = Json.Deserialize<Dictionary<string, object>>(line);
                    var res = HandleCommand(req);
                    Console.WriteLine(Json.Serialize(res));
                }
                catch (Exception ex)
                {
                    var err = new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", ex.Message }
                    };
                    Console.WriteLine(Json.Serialize(err));
                }
            }
        }

        static Dictionary<string, object> HandleCommand(Dictionary<string, object> req)
        {
            string id = req.ContainsKey("id") ? Convert.ToString(req["id"]) : null;
            string cmd = req.ContainsKey("cmd") ? Convert.ToString(req["cmd"]) : "";
            var res = new Dictionary<string, object> { { "ok", true } };
            if (id != null) res["id"] = id;

            switch (cmd)
            {
                case "get_state":
                    res["volume"] = GetMasterVolume();
                    res["muted"] = GetMasterMute();
                    res["micMuted"] = GetMicMute();
                    res["brightness"] = GetBrightness();
                    res["apps"] = GetAudioApps();
                    res["audioDevices"] = GetAudioOutputDevices();
                    res["activeWindow"] = GetActiveWindowTitle();
                    res["screens"] = GetScreens();
                    break;

                case "set_audio_device":
                    string devId = req.ContainsKey("id") ? Convert.ToString(req["id"]) : "";
                    SetDefaultAudioDevice(devId);
                    break;

                case "get_screens":
                    res["screens"] = GetScreens();
                    break;

                case "capture_screen":
                    int monIdx = req.ContainsKey("monitor") ? Convert.ToInt32(req["monitor"]) : 0;
                    int maxW = req.ContainsKey("maxWidth") ? Convert.ToInt32(req["maxWidth"]) : 960;
                    long qual = req.ContainsKey("quality") ? Convert.ToInt64(req["quality"]) : 55L;
                    CaptureScreenToResponse(monIdx, maxW, qual, res);
                    break;

                case "mouse_abs":
                    int absMon = req.ContainsKey("monitor") ? Convert.ToInt32(req["monitor"]) : 0;
                    double rx = Convert.ToDouble(req["rx"]);
                    double ry = Convert.ToDouble(req["ry"]);
                    string absClick = req.ContainsKey("click") ? Convert.ToString(req["click"]) : "";
                    MoveMouseAbsolute(absMon, rx, ry, absClick);
                    break;

                case "set_volume":
                    SetMasterVolume(Convert.ToInt32(req["value"]));
                    res["volume"] = GetMasterVolume();
                    break;

                case "set_mute":
                    bool muteVal = Convert.ToBoolean(req["value"]);
                    SetMasterMute(muteVal);
                    res["muted"] = GetMasterMute();
                    break;

                case "toggle_mute":
                    SetMasterMute(!GetMasterMute());
                    res["muted"] = GetMasterMute();
                    break;

                case "toggle_mic":
                    SetMicMute(!GetMicMute());
                    res["micMuted"] = GetMicMute();
                    break;

                case "set_mic_mute":
                    SetMicMute(Convert.ToBoolean(req["value"]));
                    res["micMuted"] = GetMicMute();
                    break;

                case "set_brightness":
                    int bVal = Convert.ToInt32(req["value"]);
                    SetBrightness(bVal);
                    res["brightness"] = bVal;
                    break;

                case "set_app_volume":
                    SetAppVolume(Convert.ToInt32(req["pid"]), Convert.ToInt32(req["value"]));
                    break;

                case "set_app_mute":
                    SetAppMute(Convert.ToInt32(req["pid"]), Convert.ToBoolean(req["value"]));
                    break;

                case "mouse_move":
                    MoveMouse(Convert.ToInt32(req["dx"]), Convert.ToInt32(req["dy"]));
                    break;

                case "mouse_click":
                    string btn = req.ContainsKey("button") ? Convert.ToString(req["button"]) : "left";
                    bool dbl = req.ContainsKey("double") && Convert.ToBoolean(req["double"]);
                    ClickMouse(btn, dbl);
                    break;

                case "mouse_down":
                    MouseButtonState(req.ContainsKey("button") ? Convert.ToString(req["button"]) : "left", true);
                    break;

                case "mouse_up":
                    MouseButtonState(req.ContainsKey("button") ? Convert.ToString(req["button"]) : "left", false);
                    break;

                case "mouse_scroll":
                    ScrollMouse(Convert.ToInt32(req["dy"]));
                    break;

                case "type_text":
                    TypeText(Convert.ToString(req["text"]));
                    break;

                case "paste_text":
                    string pText = req.ContainsKey("text") ? Convert.ToString(req["text"]) : "";
                    PasteFromClipboard(pText);
                    break;

                case "osk_key":
                    HandleOskKey(req);
                    break;

                case "key":
                    SendShortcut(Convert.ToString(req["key"]));
                    break;

                case "lock":
                    LockWorkStation();
                    break;

                case "sleep":
                    SetSuspendState(false, true, false);
                    break;

                case "open_url":
                    string url = req.ContainsKey("url") ? Convert.ToString(req["url"]) : "";
                    if (url.StartsWith("http://") || url.StartsWith("https://"))
                    {
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    }
                    break;

                case "get_telemetry":
                    CollectTelemetry(res);
                    break;

                case "kill_process":
                    int killPid = req.ContainsKey("pid") ? Convert.ToInt32(req["pid"]) : 0;
                    int srvPid = req.ContainsKey("serverPid") ? Convert.ToInt32(req["serverPid"]) : 0;
                    KillTargetProcess(killPid, srvPid, res);
                    break;

                default:
                    res["ok"] = false;
                    res["error"] = "Unknown command: " + cmd;
                    break;
            }
            return res;
        }

        // ---- Audio Helpers ----
        static IAudioEndpointVolume GetEndpointVolume(int dataFlow)
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(dataFlow, 1, out device); // 0=eRender, 1=eCapture; 1=eMultimedia
            if (hr != 0 || device == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object obj;
            device.Activate(ref iid, 23, IntPtr.Zero, out obj);
            Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
            return obj as IAudioEndpointVolume;
        }

        static int GetMasterVolume()
        {
            var ep = GetEndpointVolume(0);
            if (ep == null) return 0;
            float vol;
            ep.GetMasterVolumeLevelScalar(out vol);
            Marshal.ReleaseComObject(ep);
            return (int)Math.Round(vol * 100);
        }

        static void SetMasterVolume(int percent)
        {
            var ep = GetEndpointVolume(0);
            if (ep == null) return;
            float v = Math.Max(0f, Math.Min(1f, percent / 100f));
            Guid g = EmptyGuid;
            ep.SetMasterVolumeLevelScalar(v, ref g);
            Marshal.ReleaseComObject(ep);
        }

        static bool GetMasterMute()
        {
            var ep = GetEndpointVolume(0);
            if (ep == null) return false;
            bool m;
            ep.GetMute(out m);
            Marshal.ReleaseComObject(ep);
            return m;
        }

        static void SetMasterMute(bool mute)
        {
            var ep = GetEndpointVolume(0);
            if (ep == null) return;
            Guid g = EmptyGuid;
            ep.SetMute(mute, ref g);
            Marshal.ReleaseComObject(ep);
        }

        static bool GetMicMute()
        {
            var ep = GetEndpointVolume(1);
            if (ep == null) return false;
            bool m;
            ep.GetMute(out m);
            Marshal.ReleaseComObject(ep);
            return m;
        }

        static void SetMicMute(bool mute)
        {
            var ep = GetEndpointVolume(1);
            if (ep == null) return;
            Guid g = EmptyGuid;
            ep.SetMute(mute, ref g);
            Marshal.ReleaseComObject(ep);
        }

        static List<Dictionary<string, object>> GetAudioOutputDevices()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                string defId = "";
                IMMDevice defDev = null;
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out defDev) == 0 && defDev != null)
                {
                    defDev.GetId(out defId);
                    Marshal.ReleaseComObject(defDev);
                }

                IMMDeviceCollection col = null;
                if (enumerator.EnumAudioEndpoints(0, 1, out col) == 0 && col != null)
                {
                    uint count = 0;
                    col.GetCount(out count);
                    var pk = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice dev = null;
                        try
                        {
                            col.Item(i, out dev);
                            if (dev == null) continue;
                            string id = "";
                            dev.GetId(out id);
                            string name = id;
                            try
                            {
                                IPropertyStore ps = null;
                                if (dev.OpenPropertyStore(0, out ps) == 0 && ps != null)
                                {
                                    PROPVARIANT pv;
                                    if (ps.GetValue(ref pk, out pv) == 0 && pv.vt == 31 && pv.p != IntPtr.Zero)
                                    {
                                        string fn = Marshal.PtrToStringUni(pv.p);
                                        if (!string.IsNullOrWhiteSpace(fn)) name = fn;
                                    }
                                    Marshal.ReleaseComObject(ps);
                                }
                            }
                            catch { }
                            list.Add(new Dictionary<string, object>
                            {
                                { "id", id },
                                { "name", name },
                                { "active", id == defId }
                            });
                        }
                        finally
                        {
                            if (dev != null) Marshal.ReleaseComObject(dev);
                        }
                    }
                    Marshal.ReleaseComObject(col);
                }
                Marshal.ReleaseComObject(enumerator);
            }
            catch { }
            return list;
        }

        static void SetDefaultAudioDevice(string devId)
        {
            if (string.IsNullOrEmpty(devId)) return;
            try
            {
                var pc = (IPolicyConfig)new PolicyConfigClient();
                pc.SetDefaultEndpoint(devId, 0); // eConsole
                pc.SetDefaultEndpoint(devId, 1); // eMultimedia
                pc.SetDefaultEndpoint(devId, 2); // eCommunications
                Marshal.ReleaseComObject(pc);
            }
            catch { }
        }

        static List<Dictionary<string, object>> GetAudioApps()
        {
            var list = new List<Dictionary<string, object>>();
            var seenPids = new HashSet<uint>();
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice device;
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0) return list;

                Guid iid = typeof(IAudioSessionManager2).GUID;
                object mgrObj;
                device.Activate(ref iid, 23, IntPtr.Zero, out mgrObj);
                var mgr = mgrObj as IAudioSessionManager2;
                if (mgr == null) return list;

                IAudioSessionEnumerator sessionEnum;
                mgr.GetSessionEnumerator(out sessionEnum);
                int count;
                sessionEnum.GetCount(out count);

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl;
                    sessionEnum.GetSession(i, out ctrl);
                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var vol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 != null && vol != null)
                    {
                        uint pid;
                        ctrl2.GetProcessId(out pid);
                        if (pid != 0 && !seenPids.Contains(pid))
                        {
                            seenPids.Add(pid);
                            string name = "";
                            string iconData = "";
                            try
                            {
                                var proc = Process.GetProcessById((int)pid);
                                name = proc.ProcessName;
                                try
                                {
                                    string exePath = proc.MainModule.FileName;
                                    iconData = GetIconBase64(exePath);
                                }
                                catch { }
                            }
                            catch
                            {
                                ctrl2.GetDisplayName(out name);
                            }
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                float level;
                                bool muted;
                                vol.GetMasterVolume(out level);
                                vol.GetMute(out muted);
                                list.Add(new Dictionary<string, object>
                                {
                                    { "pid", pid },
                                    { "name", name },
                                    { "volume", (int)Math.Round(level * 100) },
                                    { "muted", muted },
                                    { "icon", iconData }
                                });
                            }
                        }
                    }
                    if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                }
                Marshal.ReleaseComObject(sessionEnum);
                Marshal.ReleaseComObject(mgr);
                Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(enumerator);
            }
            catch { }
            return list;
        }

        static string GetIconBase64(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return "";
            if (IconCache.ContainsKey(exePath)) return IconCache[exePath];
            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        using (Bitmap bmp = ico.ToBitmap())
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            string b64 = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
                            IconCache[exePath] = b64;
                            return b64;
                        }
                    }
                }
            }
            catch { }
            IconCache[exePath] = "";
            return "";
        }

        static void SetAppVolume(int targetPid, int percent)
        {
            ModifyAppAudio(targetPid, (vol) =>
            {
                Guid g = EmptyGuid;
                vol.SetMasterVolume(Math.Max(0f, Math.Min(1f, percent / 100f)), ref g);
            });
        }

        static void SetAppMute(int targetPid, bool mute)
        {
            ModifyAppAudio(targetPid, (vol) =>
            {
                Guid g = EmptyGuid;
                vol.SetMute(mute, ref g);
            });
        }

        static void ModifyAppAudio(int targetPid, Action<ISimpleAudioVolume> action)
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice device;
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0) return;
                Guid iid = typeof(IAudioSessionManager2).GUID;
                object mgrObj;
                device.Activate(ref iid, 23, IntPtr.Zero, out mgrObj);
                var mgr = mgrObj as IAudioSessionManager2;
                if (mgr == null) return;

                IAudioSessionEnumerator sessionEnum;
                mgr.GetSessionEnumerator(out sessionEnum);
                int count;
                sessionEnum.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl;
                    sessionEnum.GetSession(i, out ctrl);
                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var vol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 != null && vol != null)
                    {
                        uint pid;
                        ctrl2.GetProcessId(out pid);
                        if ((int)pid == targetPid) action(vol);
                    }
                    if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                }
                Marshal.ReleaseComObject(sessionEnum);
                Marshal.ReleaseComObject(mgr);
                Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(enumerator);
            }
            catch { }
        }

        // ---- Brightness Helpers (WMI for Laptop, DDC/CI for External Monitor) ----
        static int GetBrightness()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        return Convert.ToInt32(obj["CurrentBrightness"]);
                    }
                }
            }
            catch { }

            try
            {
                IntPtr hMon = MonitorFromWindow(IntPtr.Zero, 2);
                uint count;
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    var mons = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
                    {
                        uint min, cur, max;
                        if (GetMonitorBrightness(mons[0].hPhysicalMonitor, out min, out cur, out max) && max > min)
                        {
                            DestroyPhysicalMonitors(count, mons);
                            return (int)Math.Round((cur - min) * 100.0 / (max - min));
                        }
                        DestroyPhysicalMonitors(count, mons);
                    }
                }
            }
            catch { }
            return -1;
        }

        static void SetBrightness(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            bool setWmi = false;
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        obj.InvokeMethod("WmiSetBrightness", new object[] { 1, (byte)percent });
                        setWmi = true;
                    }
                }
            }
            catch { }

            if (!setWmi)
            {
                try
                {
                    IntPtr hMon = MonitorFromWindow(IntPtr.Zero, 2);
                    uint count;
                    if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                    {
                        var mons = new PHYSICAL_MONITOR[count];
                        if (GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
                        {
                            for (int i = 0; i < count; i++)
                            {
                                uint min, cur, max;
                                if (GetMonitorBrightness(mons[i].hPhysicalMonitor, out min, out cur, out max) && max > min)
                                {
                                    uint target = min + (uint)Math.Round((max - min) * (percent / 100.0));
                                    SetMonitorBrightness(mons[i].hPhysicalMonitor, target);
                                }
                            }
                            DestroyPhysicalMonitors(count, mons);
                        }
                    }
                }
                catch { }
            }
        }

        // ---- Mouse / Touchpad ----
        static void MoveMouse(int dx, int dy)
        {
            var input = new INPUT[1];
            input[0].type = INPUT_MOUSE;
            input[0].U.mi.dx = dx;
            input[0].U.mi.dy = dy;
            input[0].U.mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
        }

        static void MouseButtonState(string button, bool isDown)
        {
            uint flag = button == "right"
                ? (isDown ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP)
                : (isDown ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP);
            var input = new INPUT[1];
            input[0].type = INPUT_MOUSE;
            input[0].U.mi.dwFlags = flag;
            SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
        }

        static void ClickMouse(string button, bool dbl)
        {
            uint down = button == "right" ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;
            uint up = button == "right" ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;
            int times = dbl ? 2 : 1;
            for (int i = 0; i < times; i++)
            {
                var inputs = new INPUT[2];
                inputs[0].type = INPUT_MOUSE;
                inputs[0].U.mi.dwFlags = down;
                inputs[1].type = INPUT_MOUSE;
                inputs[1].U.mi.dwFlags = up;
                SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
            }
        }

        static void ScrollMouse(int dy)
        {
            var input = new INPUT[1];
            input[0].type = INPUT_MOUSE;
            input[0].U.mi.mouseData = (uint)dy;
            input[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
        }

        // ---- Keyboard & Shortcuts ----
        static void PasteFromClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            bool copied = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    Clipboard.SetText(text, TextDataFormat.UnicodeText);
                    copied = true;
                    break;
                }
                catch
                {
                    System.Threading.Thread.Sleep(25);
                }
            }
            if (copied)
            {
                System.Threading.Thread.Sleep(35);
                PressCombo(0x11, 0x56); // Ctrl + V
            }
            else
            {
                TypeText(text);
            }
        }

        static void HandleOskKey(Dictionary<string, object> req)
        {
            int vk = req.ContainsKey("vk") ? Convert.ToInt32(req["vk"]) : 0;
            string ch = req.ContainsKey("ch") ? Convert.ToString(req["ch"]) : "";
            bool ctrl = req.ContainsKey("ctrl") && Convert.ToBoolean(req["ctrl"]);
            bool alt = req.ContainsKey("alt") && Convert.ToBoolean(req["alt"]);
            bool shift = req.ContainsKey("shift") && Convert.ToBoolean(req["shift"]);
            bool win = req.ContainsKey("win") && Convert.ToBoolean(req["win"]);

            if ((ctrl || alt || win) && vk > 0)
            {
                var combo = new List<ushort>();
                if (ctrl) combo.Add(0x11);
                if (win) combo.Add(0x5B);
                if (alt) combo.Add(0x12);
                if (shift) combo.Add(0x10);
                combo.Add((ushort)vk);
                PressCombo(combo.ToArray());
                return;
            }

            if (!string.IsNullOrEmpty(ch))
            {
                TypeText(ch);
                return;
            }

            if (vk > 0)
            {
                if (shift && vk != 0x10)
                    PressCombo(0x10, (ushort)vk);
                else
                    PressCombo((ushort)vk);
            }
        }

        static void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var inputs = new List<INPUT>();
            foreach (char c in text)
            {
                var down = new INPUT { type = INPUT_KEYBOARD };
                down.U.ki.wScan = c;
                down.U.ki.dwFlags = KEYEVENTF_UNICODE;
                inputs.Add(down);

                var up = new INPUT { type = INPUT_KEYBOARD };
                up.U.ki.wScan = c;
                up.U.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                inputs.Add(up);
            }
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        static void PressCombo(params ushort[] vks)
        {
            var inputs = new List<INPUT>();
            foreach (var vk in vks)
            {
                var down = new INPUT { type = INPUT_KEYBOARD };
                down.U.ki.wVk = vk;
                inputs.Add(down);
            }
            for (int i = vks.Length - 1; i >= 0; i--)
            {
                var up = new INPUT { type = INPUT_KEYBOARD };
                up.U.ki.wVk = vks[i];
                up.U.ki.dwFlags = KEYEVENTF_KEYUP;
                inputs.Add(up);
            }
            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        static void SendShortcut(string key)
        {
            switch (key)
            {
                case "alt_tab": PressCombo(0x12, 0x09); break;           // Alt + Tab
                case "alt_shift_tab": PressCombo(0x12, 0x10, 0x09); break; // Alt + Shift + Tab
                case "alt_f4": PressCombo(0x12, 0x73); break;            // Alt + F4
                case "win_d": PressCombo(0x5B, 0x44); break;             // Win + D
                case "win_tab": PressCombo(0x5B, 0x09); break;           // Win + Tab
                case "ctrl_c": PressCombo(0x11, 0x43); break;            // Ctrl + C
                case "ctrl_v": PressCombo(0x11, 0x56); break;            // Ctrl + V
                case "ctrl_z": PressCombo(0x11, 0x5A); break;            // Ctrl + Z
                case "ctrl_w": PressCombo(0x11, 0x57); break;            // Ctrl + W
                case "ctrl_t": PressCombo(0x11, 0x54); break;            // Ctrl + T
                case "media_play": PressCombo(0xB3); break;              // VK_MEDIA_PLAY_PAUSE
                case "media_next": PressCombo(0xB0); break;              // VK_MEDIA_NEXT_TRACK
                case "media_prev": PressCombo(0xB1); break;              // VK_MEDIA_PREV_TRACK
                case "enter": PressCombo(0x0D); break;
                case "backspace": PressCombo(0x08); break;
                case "tab": PressCombo(0x09); break;
                case "esc": PressCombo(0x1B); break;
                case "space": PressCombo(0x20); break;
                case "up": PressCombo(0x26); break;
                case "down": PressCombo(0x28); break;
                case "left": PressCombo(0x25); break;
                case "right": PressCombo(0x27); break;
                case "f5": PressCombo(0x74); break;
                case "f11": PressCombo(0x7A); break;
                case "key_f": PressCombo(0x46); break;
                case "key_m": PressCombo(0x4D); break;
                case "key_j": PressCombo(0x4A); break;
                case "key_l": PressCombo(0x4C); break;
            }
        }

        static string GetActiveWindowTitle()
        {
            IntPtr hwnd = GetForegroundWindow();
            var sb = new StringBuilder(256);
            if (GetWindowText(hwnd, sb, 256) > 0) return sb.ToString();
            return "";
        }

        // ---- Multi-Monitor Screen Mirroring ----
        static List<Dictionary<string, object>> GetScreens()
        {
            var list = new List<Dictionary<string, object>>();
            var screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var s = screens[i];
                list.Add(new Dictionary<string, object>
                {
                    { "index", i },
                    { "label", "Ekran " + (i + 1) },
                    { "primary", s.Primary },
                    { "x", s.Bounds.X },
                    { "y", s.Bounds.Y },
                    { "w", s.Bounds.Width },
                    { "h", s.Bounds.Height }
                });
            }
            return list;
        }

        static Rectangle GetTargetBounds(int monitorIndex)
        {
            var screens = Screen.AllScreens;
            if (screens.Length == 0) return new Rectangle(0, 0, 1920, 1080);
            if (monitorIndex < 0 && screens.Length > 1)
            {
                return SystemInformation.VirtualScreen;
            }
            if (monitorIndex >= 0 && monitorIndex < screens.Length)
            {
                return screens[monitorIndex].Bounds;
            }
            return Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds : screens[0].Bounds;
        }

        static void MoveMouseAbsolute(int monitorIndex, double rx, double ry, string clickBtn)
        {
            rx = Math.Max(0.0, Math.Min(1.0, rx));
            ry = Math.Max(0.0, Math.Min(1.0, ry));
            Rectangle b = GetTargetBounds(monitorIndex);
            int tx = b.X + (int)Math.Round(rx * (b.Width - 1));
            int ty = b.Y + (int)Math.Round(ry * (b.Height - 1));
            SetCursorPos(tx, ty);
            if (clickBtn == "left" || clickBtn == "right")
            {
                ClickMouse(clickBtn, false);
            }
        }

        static ImageCodecInfo GetJpegCodec()
        {
            if (s_jpegCodec != null) return s_jpegCodec;
            foreach (var c in ImageCodecInfo.GetImageEncoders())
            {
                if (c.MimeType == "image/jpeg")
                {
                    s_jpegCodec = c;
                    return c;
                }
            }
            return null;
        }

        static void RunBinaryStreamLoop()
        {
            Stream stdout = Console.OpenStandardOutput();
            byte[] header = new byte[4];
            string line;
            while ((line = Console.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                int mon = 0, maxW = 1088;
                long qual = 50L;
                string[] parts = line.Trim().Split(' ');
                if (parts.Length >= 1) int.TryParse(parts[0], out mon);
                if (parts.Length >= 2) int.TryParse(parts[1], out maxW);
                if (parts.Length >= 3) long.TryParse(parts[2], out qual);

                try
                {
                    int w, h, len;
                    byte[] buf = CaptureScreenRawBuffer(mon, maxW, qual, out w, out h, out len);
                    if (buf != null && len > 0)
                    {
                        header[0] = (byte)(len & 0xFF);
                        header[1] = (byte)((len >> 8) & 0xFF);
                        header[2] = (byte)((len >> 16) & 0xFF);
                        header[3] = (byte)((len >> 24) & 0xFF);
                        stdout.Write(header, 0, 4);
                        stdout.Write(buf, 0, len);
                        stdout.Flush();
                    }
                    else
                    {
                        Array.Clear(header, 0, 4);
                        stdout.Write(header, 0, 4);
                        stdout.Flush();
                    }
                }
                catch
                {
                    Array.Clear(header, 0, 4);
                    stdout.Write(header, 0, 4);
                    stdout.Flush();
                }
            }
        }

        static byte[] CaptureScreenRawBuffer(int monitorIndex, int maxWidth, long quality, out int outW, out int outH, out int byteLen)
        {
            outW = 0;
            outH = 0;
            byteLen = 0;
            Rectangle bounds = GetTargetBounds(monitorIndex);
            if (bounds.Width <= 0 || bounds.Height <= 0) return null;

            maxWidth = Math.Max(320, Math.Min(2560, maxWidth));
            quality = Math.Max(20L, Math.Min(90L, quality));

            outW = bounds.Width > maxWidth ? maxWidth : bounds.Width;
            outH = (int)Math.Max(1, Math.Round((double)bounds.Height * outW / bounds.Width));

            if (s_outBmp == null || s_dibW != outW || s_dibH != outH)
            {
                if (s_outBmp != null) { s_outBmp.Dispose(); s_outBmp = null; }
                if (s_memDc != IntPtr.Zero && s_oldObj != IntPtr.Zero) SelectObject(s_memDc, s_oldObj);
                if (s_dibHandle != IntPtr.Zero) { DeleteObject(s_dibHandle); s_dibHandle = IntPtr.Zero; }
                if (s_memDc == IntPtr.Zero)
                {
                    s_memDc = CreateCompatibleDC(IntPtr.Zero);
                    SetStretchBltMode(s_memDc, 3);
                }

                int stride = ((outW * 3 + 3) / 4) * 4;
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = outW;
                bmi.bmiHeader.biHeight = -outH; // top-down DIB
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 24;
                bmi.bmiHeader.biCompression = 0;

                IntPtr pBits;
                s_dibHandle = CreateDIBSection(s_memDc, ref bmi, 0, out pBits, IntPtr.Zero, 0);
                s_oldObj = SelectObject(s_memDc, s_dibHandle);
                s_outBmp = new Bitmap(outW, outH, stride, PixelFormat.Format24bppRgb, pBits);
                s_dibW = outW;
                s_dibH = outH;
            }

            int cursorX = -999, cursorY = -999;
            CURSORINFO ci = new CURSORINFO();
            ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
            bool hasCursor = GetCursorInfo(ref ci) && (ci.flags & 0x0001) != 0;
            if (hasCursor)
            {
                int relX = ci.ptScreenPos.x - bounds.X;
                int relY = ci.ptScreenPos.y - bounds.Y;
                if (relX >= -32 && relY >= -32 && relX <= bounds.Width + 32 && relY <= bounds.Height + 32)
                {
                    cursorX = (int)Math.Round(relX * (double)outW / bounds.Width);
                    cursorY = (int)Math.Round(relY * (double)outH / bounds.Height);
                }
                else
                {
                    hasCursor = false;
                }
            }

            IntPtr hdcScreen = GetDC(IntPtr.Zero);
            try
            {
                StretchBlt(s_memDc, 0, 0, outW, outH, hdcScreen, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x00CC0020);
            }
            finally
            {
                if (hdcScreen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, hdcScreen);
            }

            if (hasCursor)
            {
                int curSz = Math.Max(16, outW / 52);
                DrawIconEx(s_memDc, cursorX, cursorY, ci.hCursor, curSz, curSz, 0, IntPtr.Zero, 0x0003);
            }

            s_jpegMs.Position = 0;
            s_jpegMs.SetLength(0);
            var codec = GetJpegCodec();
            if (codec != null)
            {
                using (var ep = new EncoderParameters(1))
                {
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                    s_outBmp.Save(s_jpegMs, codec, ep);
                }
            }
            else
            {
                s_outBmp.Save(s_jpegMs, ImageFormat.Jpeg);
            }
            byteLen = (int)s_jpegMs.Length;
            return s_jpegMs.GetBuffer();
        }

        static void CaptureScreenToResponse(int monitorIndex, int maxWidth, long quality, Dictionary<string, object> res)
        {
            int outW, outH, len;
            byte[] buf = CaptureScreenRawBuffer(monitorIndex, maxWidth, quality, out outW, out outH, out len);
            if (buf == null || len <= 0)
            {
                res["ok"] = false;
                return;
            }
            res["jpeg"] = Convert.ToBase64String(buf, 0, len);
            res["w"] = outW;
            res["h"] = outH;
        }

        // ============================================================
        // REAL-TIME HARDWARE TELEMETRY & TASK MANAGER ENGINE
        // ============================================================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        // ---- Direct NVIDIA NVML P/Invoke ----
        [StructLayout(LayoutKind.Sequential)]
        struct nvmlUtilization_t { public uint gpu; public uint memory; }

        [StructLayout(LayoutKind.Sequential)]
        struct nvmlMemory_t { public ulong total; public ulong free; public ulong used; }

        [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2", ExactSpelling = true)]
        static extern int nvmlInit();

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2", ExactSpelling = true)]
        static extern int nvmlDeviceGetHandleByIndex(uint index, out IntPtr device);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetName", CharSet = CharSet.Ansi, ExactSpelling = true)]
        static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint length);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates", ExactSpelling = true)]
        static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out nvmlUtilization_t utilization);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetMemoryInfo", ExactSpelling = true)]
        static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out nvmlMemory_t memory);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature", ExactSpelling = true)]
        static extern int nvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetFanSpeed", ExactSpelling = true)]
        static extern int nvmlDeviceGetFanSpeed(IntPtr device, out uint speed);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetPowerUsage", ExactSpelling = true)]
        static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint powerMw);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetClockInfo", ExactSpelling = true)]
        static extern int nvmlDeviceGetClockInfo(IntPtr device, int clockType, out uint clockMhz);

        // ---- Native Win32 PDH Disk I/O Counters ----
        [StructLayout(LayoutKind.Sequential)]
        struct PDH_FMT_COUNTERVALUE_DOUBLE
        {
            public uint CStatus;
            public double doubleValue;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern int PdhOpenQueryW(string szDataSource, IntPtr dwUserData, out IntPtr phQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern int PdhAddEnglishCounterW(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);

        [DllImport("pdh.dll")]
        static extern int PdhCollectQueryData(IntPtr hQuery);

        [DllImport("pdh.dll")]
        static extern int PdhGetFormattedCounterValue(IntPtr hCounter, uint dwFormat, IntPtr lpdwType, out PDH_FMT_COUNTERVALUE_DOUBLE pValue);

        static bool s_nvmlChecked = false;
        static bool s_nvmlAvailable = false;
        static IntPtr s_nvmlDevice = IntPtr.Zero;
        static string s_gpuName = "";

        static bool s_pdhChecked = false;
        static IntPtr s_pdhQuery = IntPtr.Zero;
        static IntPtr s_pdhDiskRead = IntPtr.Zero;
        static IntPtr s_pdhDiskWrite = IntPtr.Zero;
        static IntPtr s_pdhDiskIdle = IntPtr.Zero;

        static long s_prevNetSwTicks = 0;
        static long s_prevNetRx = 0;
        static long s_prevNetTx = 0;

        static long s_prevProcWallTicks = 0;
        static Dictionary<int, long> s_prevProcCpuTicks = new Dictionary<int, long>();
        static readonly HashSet<int> s_inaccessiblePids = new HashSet<int>();
        static readonly Dictionary<int, string> s_pidExeCache = new Dictionary<int, string>();

        static long s_lastDriveScanTicks = 0;
        static List<Dictionary<string, object>> s_cachedDrives = new List<Dictionary<string, object>>();

        static void EnsureNvml()
        {
            if (s_nvmlChecked) return;
            s_nvmlChecked = true;
            try
            {
                if (nvmlInit() == 0 && nvmlDeviceGetHandleByIndex(0, out s_nvmlDevice) == 0)
                {
                    var sb = new StringBuilder(96);
                    if (nvmlDeviceGetName(s_nvmlDevice, sb, 96) == 0)
                        s_gpuName = sb.ToString();
                    s_nvmlAvailable = true;
                }
            }
            catch { s_nvmlAvailable = false; }

            if (string.IsNullOrEmpty(s_gpuName))
            {
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    {
                        foreach (ManagementObject mo in searcher.Get())
                        {
                            s_gpuName = Convert.ToString(mo["Name"]);
                            if (!string.IsNullOrEmpty(s_gpuName)) break;
                        }
                    }
                }
                catch { s_gpuName = "GPU"; }
            }
        }

        static void EnsurePdh()
        {
            if (s_pdhChecked) return;
            s_pdhChecked = true;
            try
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out s_pdhQuery) == 0)
                {
                    PdhAddEnglishCounterW(s_pdhQuery, "\\PhysicalDisk(_Total)\\Disk Read Bytes/sec", IntPtr.Zero, out s_pdhDiskRead);
                    PdhAddEnglishCounterW(s_pdhQuery, "\\PhysicalDisk(_Total)\\Disk Write Bytes/sec", IntPtr.Zero, out s_pdhDiskWrite);
                    PdhAddEnglishCounterW(s_pdhQuery, "\\PhysicalDisk(_Total)\\% Idle Time", IntPtr.Zero, out s_pdhDiskIdle);
                    PdhCollectQueryData(s_pdhQuery);
                }
            }
            catch { s_pdhQuery = IntPtr.Zero; }
        }

        static double ReadPdhDouble(IntPtr counter)
        {
            if (counter == IntPtr.Zero) return 0.0;
            PDH_FMT_COUNTERVALUE_DOUBLE val;
            if (PdhGetFormattedCounterValue(counter, 0x00000200, IntPtr.Zero, out val) == 0 && val.CStatus == 0)
            {
                if (!double.IsNaN(val.doubleValue) && !double.IsInfinity(val.doubleValue))
                    return Math.Max(0.0, val.doubleValue);
            }
            return 0.0;
        }

        struct ProcMetricItem
        {
            public int pid;
            public string name;
            public double cpu;
            public double ramMB;
        }

        static void CollectTelemetry(Dictionary<string, object> res)
        {
            // 1) RAM
            var mem = new MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (GlobalMemoryStatusEx(ref mem))
            {
                ulong usedPhys = mem.ullTotalPhys > mem.ullAvailPhys ? (mem.ullTotalPhys - mem.ullAvailPhys) : 0UL;
                ulong usedCommit = mem.ullTotalPageFile > mem.ullAvailPageFile ? (mem.ullTotalPageFile - mem.ullAvailPageFile) : 0UL;
                res["ram"] = new Dictionary<string, object>
                {
                    { "pct", (int)mem.dwMemoryLoad },
                    { "usedGB", Math.Round(usedPhys / 1073741824.0, 2) },
                    { "freeGB", Math.Round(mem.ullAvailPhys / 1073741824.0, 2) },
                    { "totalGB", Math.Round(mem.ullTotalPhys / 1073741824.0, 1) },
                    { "commitUsedGB", Math.Round(usedCommit / 1073741824.0, 1) },
                    { "commitTotalGB", Math.Round(mem.ullTotalPageFile / 1073741824.0, 1) }
                };
            }

            // 2) GPU
            EnsureNvml();
            var gpuDict = new Dictionary<string, object>
            {
                { "name", s_gpuName },
                { "available", s_nvmlAvailable },
                { "pct", 0 },
                { "vramUsedGB", 0.0 },
                { "vramTotalGB", 0.0 },
                { "vramPct", 0 },
                { "tempC", 0 },
                { "fanPct", 0 },
                { "powerW", 0.0 },
                { "clockMhz", 0 }
            };
            if (s_nvmlAvailable && s_nvmlDevice != IntPtr.Zero)
            {
                try
                {
                    nvmlUtilization_t util;
                    if (nvmlDeviceGetUtilizationRates(s_nvmlDevice, out util) == 0)
                        gpuDict["pct"] = (int)util.gpu;

                    nvmlMemory_t vmem;
                    if (nvmlDeviceGetMemoryInfo(s_nvmlDevice, out vmem) == 0 && vmem.total > 0)
                    {
                        gpuDict["vramUsedGB"] = Math.Round(vmem.used / 1073741824.0, 2);
                        gpuDict["vramTotalGB"] = Math.Round(vmem.total / 1073741824.0, 1);
                        gpuDict["vramPct"] = (int)Math.Round(vmem.used * 100.0 / vmem.total);
                    }

                    uint temp;
                    if (nvmlDeviceGetTemperature(s_nvmlDevice, 0, out temp) == 0)
                        gpuDict["tempC"] = (int)temp;

                    uint fan;
                    if (nvmlDeviceGetFanSpeed(s_nvmlDevice, out fan) == 0)
                        gpuDict["fanPct"] = (int)fan;

                    uint powerMw;
                    if (nvmlDeviceGetPowerUsage(s_nvmlDevice, out powerMw) == 0)
                        gpuDict["powerW"] = Math.Round(powerMw / 1000.0, 1);

                    uint clk;
                    if (nvmlDeviceGetClockInfo(s_nvmlDevice, 0, out clk) == 0)
                        gpuDict["clockMhz"] = (int)clk;
                }
                catch { }
            }
            res["gpu"] = gpuDict;

            // 3) Disk I/O + Drives
            EnsurePdh();
            double diskReadBps = 0, diskWriteBps = 0;
            int diskActivePct = 0;
            if (s_pdhQuery != IntPtr.Zero)
            {
                try
                {
                    if (PdhCollectQueryData(s_pdhQuery) == 0)
                    {
                        diskReadBps = ReadPdhDouble(s_pdhDiskRead);
                        diskWriteBps = ReadPdhDouble(s_pdhDiskWrite);
                        double idle = ReadPdhDouble(s_pdhDiskIdle);
                        diskActivePct = Math.Max(0, Math.Min(100, (int)Math.Round(100.0 - idle)));
                    }
                }
                catch { }
            }

            long nowTicks = DateTime.UtcNow.Ticks;
            if (nowTicks - s_lastDriveScanTicks > 100000000L || s_cachedDrives.Count == 0) // every 10s
            {
                s_lastDriveScanTicks = nowTicks;
                var dList = new List<Dictionary<string, object>>();
                try
                {
                    foreach (var d in DriveInfo.GetDrives())
                    {
                        if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                        double totalG = d.TotalSize / 1073741824.0;
                        double freeG = d.AvailableFreeSpace / 1073741824.0;
                        double usedG = Math.Max(0, totalG - freeG);
                        int pct = totalG > 0 ? (int)Math.Round(usedG * 100.0 / totalG) : 0;
                        dList.Add(new Dictionary<string, object>
                        {
                            { "name", d.Name.TrimEnd('\\') },
                            { "usedGB", Math.Round(usedG, 1) },
                            { "freeGB", Math.Round(freeG, 1) },
                            { "totalGB", Math.Round(totalG, 1) },
                            { "pct", pct }
                        });
                    }
                }
                catch { }
                s_cachedDrives = dList;
            }

            res["disk"] = new Dictionary<string, object>
            {
                { "activePct", diskActivePct },
                { "readBps", Math.Round(diskReadBps) },
                { "writeBps", Math.Round(diskWriteBps) },
                { "drives", s_cachedDrives }
            };

            // 4) Network Throughput
            string adapterName = "Ağ";
            long linkMbps = 0;
            long totalRx = 0, totalTx = 0;
            try
            {
                var nics = NetworkInterface.GetAllNetworkInterfaces();
                var candidates = new List<NetworkInterface>();
                foreach (var nic in nics)
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string nm = (nic.Name + " " + nic.Description).ToLowerInvariant();
                    if (nm.Contains("vethernet") || nm.Contains("wsl") || nm.Contains("hyper-v") || nm.Contains("virtual")) continue;
                    candidates.Add(nic);
                }
                if (candidates.Count == 0)
                {
                    foreach (var nic in nics)
                    {
                        if (nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                            candidates.Add(nic);
                    }
                }
                foreach (var nic in candidates)
                {
                    var st = nic.GetIPv4Statistics();
                    totalRx += st.BytesReceived;
                    totalTx += st.BytesSent;
                    if (nic.Speed > 0 && linkMbps == 0)
                    {
                        adapterName = nic.Name;
                        linkMbps = nic.Speed / 1000000L;
                    }
                }
            }
            catch { }

            long swNow = Stopwatch.GetTimestamp();
            double downBps = 0, upBps = 0;
            if (s_prevNetSwTicks > 0 && swNow > s_prevNetSwTicks)
            {
                double dt = (swNow - s_prevNetSwTicks) / (double)Stopwatch.Frequency;
                if (dt > 0.05)
                {
                    if (totalRx >= s_prevNetRx) downBps = (totalRx - s_prevNetRx) / dt;
                    if (totalTx >= s_prevNetTx) upBps = (totalTx - s_prevNetTx) / dt;
                }
            }
            s_prevNetSwTicks = swNow;
            s_prevNetRx = totalRx;
            s_prevNetTx = totalTx;

            res["net"] = new Dictionary<string, object>
            {
                { "adapter", adapterName },
                { "linkMbps", linkMbps },
                { "downBps", Math.Round(downBps) },
                { "upBps", Math.Round(upBps) },
                { "totalRxGB", Math.Round(totalRx / 1073741824.0, 2) },
                { "totalTxGB", Math.Round(totalTx / 1073741824.0, 2) }
            };

            // 5) Top Processes (CPU % + WorkingSet RAM + Icons)
            long procWallNow = DateTime.UtcNow.Ticks;
            long wallDelta = s_prevProcWallTicks > 0 ? (procWallNow - s_prevProcWallTicks) : 0L;
            int cpuCores = Math.Max(1, Environment.ProcessorCount);

            var nextCpuMap = new Dictionary<int, long>();
            var items = new List<ProcMetricItem>();
            Process[] allProcs = null;
            try { allProcs = Process.GetProcesses(); } catch { allProcs = new Process[0]; }

            res["processCount"] = allProcs.Length;

            foreach (var p in allProcs)
            {
                try
                {
                    int pid = p.Id;
                    if (pid <= 4) continue;
                    string pName = p.ProcessName;
                    double ramMB = p.WorkingSet64 / 1048576.0;
                    double cpuPct = 0.0;

                    if (!s_inaccessiblePids.Contains(pid))
                    {
                        try
                        {
                            long cpuTicks = p.TotalProcessorTime.Ticks;
                            nextCpuMap[pid] = cpuTicks;
                            long prevTicks;
                            if (wallDelta > 500000L && s_prevProcCpuTicks.TryGetValue(pid, out prevTicks) && cpuTicks >= prevTicks)
                            {
                                cpuPct = ((cpuTicks - prevTicks) / (double)(wallDelta * cpuCores)) * 100.0;
                                if (cpuPct > 100.0) cpuPct = 100.0;
                            }
                        }
                        catch
                        {
                            s_inaccessiblePids.Add(pid);
                        }
                    }

                    items.Add(new ProcMetricItem
                    {
                        pid = pid,
                        name = pName,
                        cpu = Math.Round(cpuPct, 1),
                        ramMB = Math.Round(ramMB, 1)
                    });
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            s_prevProcCpuTicks = nextCpuMap;
            s_prevProcWallTicks = procWallNow;

            // Union Top 12 by CPU and Top 12 by RAM so instant client-side sorting works seamlessly
            var selectedPids = new HashSet<int>();
            var topFinal = new List<ProcMetricItem>();

            foreach (var it in items.OrderByDescending(x => x.cpu).ThenByDescending(x => x.ramMB).Take(12))
            {
                if (selectedPids.Add(it.pid)) topFinal.Add(it);
            }
            foreach (var it in items.OrderByDescending(x => x.ramMB).Take(12))
            {
                if (selectedPids.Add(it.pid)) topFinal.Add(it);
            }

            var procOut = new List<Dictionary<string, object>>();
            foreach (var it in topFinal)
            {
                string iconB64 = "";
                string exePath;
                if (!s_pidExeCache.TryGetValue(it.pid, out exePath))
                {
                    exePath = "";
                    try
                    {
                        using (var pr = Process.GetProcessById(it.pid))
                        {
                            exePath = pr.MainModule.FileName;
                        }
                    }
                    catch { }
                    s_pidExeCache[it.pid] = exePath;
                }
                if (!string.IsNullOrEmpty(exePath))
                {
                    iconB64 = GetIconBase64(exePath);
                }

                procOut.Add(new Dictionary<string, object>
                {
                    { "pid", it.pid },
                    { "name", it.name },
                    { "cpu", it.cpu },
                    { "ramMB", it.ramMB },
                    { "icon", iconB64 }
                });
            }

            if (s_pidExeCache.Count > 500) s_pidExeCache.Clear();
            res["processes"] = procOut;
        }

        static readonly HashSet<string> ProtectedProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "system", "idle", "registry", "smss", "csrss", "wininit", "services",
            "lsass", "winlogon", "svchost", "dwm", "explorer", "fontdrvhost", "spoolsv", "helper"
        };

        static void KillTargetProcess(int pid, int serverPid, Dictionary<string, object> res)
        {
            if (pid <= 4 || pid == Process.GetCurrentProcess().Id || (serverPid > 0 && pid == serverPid))
            {
                res["ok"] = false;
                res["error"] = "Sistem/servis işlemi sonlandırılamaz";
                return;
            }
            try
            {
                using (var proc = Process.GetProcessById(pid))
                {
                    if (ProtectedProcessNames.Contains(proc.ProcessName))
                    {
                        res["ok"] = false;
                        res["error"] = "Korunan Windows sistem işlemi: " + proc.ProcessName;
                        return;
                    }
                    proc.Kill();
                }
            }
            catch (Exception ex)
            {
                res["ok"] = false;
                res["error"] = ex.Message;
            }
        }
    }
}
