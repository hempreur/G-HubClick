using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using RgbFusion.Core.Diagnostics;
using RgbFusion.Core.Screen;

namespace RgbFusion.Platform;

public sealed record MonitorDescription(int Number, string DeviceName, int Left, int Top, int Width, int Height, bool IsPrimary)
{
    public override string ToString() => $"Moniteur {Number}{(IsPrimary ? " (principal)" : "")} — {Width}×{Height}";
}

/// <summary>
/// Capture d'écran légère : l'écran choisi est réduit directement par le GPU/GDI en une vignette 64×36,
/// analysée en mémoire puis remplacée par la suivante. Aucune image n'est enregistrée ni transmise.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ScreenCapture : IDisposable
{
    public const int ThumbWidth = 64;
    public const int ThumbHeight = 36;

    private readonly DiagnosticLog _log;
    private readonly object _lock = new();
    private Thread? _thread;
    private volatile bool _running;
    private volatile ScreenSnapshot _latest = ScreenSnapshot.Empty;
    private long _sequence;

    public ScreenCapture(DiagnosticLog log) => _log = log;

    /// <summary>Numéro de moniteur (1 = premier de la liste).</summary>
    public int MonitorNumber { get; set; } = 1;
    /// <summary>Fréquence d'analyse (Hz).</summary>
    public double Frequency { get; set; } = 20;
    public ScreenSnapshot Latest => _latest;
    public bool IsRunning => _running;
    public string? LastError { get; private set; }

    public static IReadOnlyList<MonitorDescription> ListMonitors()
    {
        var list = new List<MonitorDescription>();
        NativeGdi.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeGdi.RECT r, IntPtr data) =>
        {
            var info = new NativeGdi.MONITORINFOEX { cbSize = Marshal.SizeOf<NativeGdi.MONITORINFOEX>() };
            if (NativeGdi.GetMonitorInfo(hMon, ref info))
            {
                var b = info.rcMonitor;
                list.Add(new MonitorDescription(0, info.szDevice, b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top, (info.dwFlags & 1) != 0));
            }
            return true;
        }, IntPtr.Zero);
        list.Sort((a, b) => a.IsPrimary == b.IsPrimary ? a.Left.CompareTo(b.Left) : (a.IsPrimary ? -1 : 1));
        for (int i = 0; i < list.Count; i++) list[i] = list[i] with { Number = i + 1 };
        return list;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "RGB Fusion — analyse écran" };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(1000);
        _thread = null;
        _latest = ScreenSnapshot.Empty;
    }

    private void Run()
    {
        IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, bitmap = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            screenDc = NativeGdi.GetDC(IntPtr.Zero);
            memDc = NativeGdi.CreateCompatibleDC(screenDc);
            var bmi = new NativeGdi.BITMAPINFO
            {
                biSize = 40,
                biWidth = ThumbWidth,
                biHeight = -ThumbHeight, // de haut en bas
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
            };
            bitmap = NativeGdi.CreateDIBSection(memDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) throw new InvalidOperationException("Impossible de créer la vignette de capture.");
            old = NativeGdi.SelectObject(memDc, bitmap);
            NativeGdi.SetStretchBltMode(memDc, 4); // HALFTONE : moyenne des pixels
            NativeGdi.SetBrushOrgEx(memDc, 0, 0, IntPtr.Zero);

            IReadOnlyList<MonitorDescription> monitors = ListMonitors();
            var lastList = DateTime.UtcNow;
            var raw = new byte[ThumbWidth * ThumbHeight * 4];
            while (_running)
            {
                var start = DateTime.UtcNow;
                if ((start - lastList).TotalSeconds > 5) { monitors = ListMonitors(); lastList = start; }
                if (monitors.Count > 0)
                {
                    var m = monitors[Math.Clamp(MonitorNumber - 1, 0, monitors.Count - 1)];
                    if (NativeGdi.StretchBlt(memDc, 0, 0, ThumbWidth, ThumbHeight, screenDc, m.Left, m.Top, m.Width, m.Height, 0x00CC0020))
                    {
                        NativeGdi.GdiFlush();
                        Marshal.Copy(bits, raw, 0, raw.Length);
                        var rgb = new byte[ThumbWidth * ThumbHeight * 3];
                        for (int i = 0, j = 0; i < raw.Length; i += 4, j += 3)
                        {
                            rgb[j] = raw[i + 2];
                            rgb[j + 1] = raw[i + 1];
                            rgb[j + 2] = raw[i];
                        }
                        _latest = new ScreenSnapshot(ThumbWidth, ThumbHeight, rgb, Interlocked.Increment(ref _sequence));
                        LastError = null;
                    }
                    else if (LastError is null)
                    {
                        LastError = "La capture GDI a échoué (écran verrouillé ou jeu en plein écran exclusif).";
                        _log.Warning("Écran", LastError);
                    }
                }
                double period = 1.0 / Math.Clamp(Frequency, 1, 60);
                double remaining = period - (DateTime.UtcNow - start).TotalSeconds;
                if (remaining > 0) Thread.Sleep(TimeSpan.FromSeconds(remaining));
            }
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _log.Error("Écran", "Analyse d'écran arrêtée : " + ex.Message);
            _running = false;
        }
        finally
        {
            if (old != IntPtr.Zero) NativeGdi.SelectObject(memDc, old);
            if (bitmap != IntPtr.Zero) NativeGdi.DeleteObject(bitmap);
            if (memDc != IntPtr.Zero) NativeGdi.DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) NativeGdi.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public void Dispose() => Stop();
}

[SupportedOSPlatform("windows")]
internal static class NativeGdi
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
        public int bmiColors;
    }

    public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] public static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr prev);
    [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr dest, int xd, int yd, int wd, int hd, IntPtr src, int xs, int ys, int ws, int hs, uint rop);
    [DllImport("gdi32.dll")] public static extern bool GdiFlush();
}
