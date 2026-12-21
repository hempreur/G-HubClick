using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using GHubClick.Core.Effects;

namespace GHubClick.Platform;

/// <summary>Application au premier plan (pour le changement automatique de profil).</summary>
[SupportedOSPlatform("windows")]
public static class ForegroundApplication
{
    /// <summary>Nom de l'exécutable au premier plan (ex. « valorant.exe »), ou null.</summary>
    public static string? Current()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return null;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName.ToLowerInvariant() + ".exe";
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}

/// <summary>Démarrage automatique avec Windows (clé « Run » de l'utilisateur, sans droits administrateur).</summary>
[SupportedOSPlatform("windows")]
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "G-HubClick";
    /// <summary>Nom de l'entrée créée par les versions antérieures à 1.4.0 (ancien nom du logiciel).</summary>
    private const string LegacyValueName = "RGB Fusion Studio";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string || key?.GetValue(LegacyValueName) is string;
    }

    public static void SetEnabled(bool enabled, string executablePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (key.GetValue(LegacyValueName) != null) key.DeleteValue(LegacyValueName);
        if (enabled) key.SetValue(ValueName, $"\"{executablePath}\" --demarrage");
        else if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName);
    }
}

/// <summary>État de l'alimentation (secteur, batterie, économiseur de batterie).</summary>
[SupportedOSPlatform("windows")]
public static class PowerStatus
{
    public sealed record State(bool OnBattery, bool BatterySaver, bool HasBattery, int BatteryPercent);

    public static State Read()
    {
        if (!GetSystemPowerStatus(out var s)) return new State(false, false, false, -1);
        bool hasBattery = s.BatteryFlag != 128 && s.BatteryFlag != 255;
        return new State(s.ACLineStatus == 0, s.SystemStatusFlag == 1, hasBattery, s.BatteryLifePercent == 255 ? -1 : s.BatteryLifePercent);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
}

/// <summary>Détection des logiciels RGB susceptibles d'entrer en conflit avec le contrôle du clavier.</summary>
[SupportedOSPlatform("windows")]
public static class RgbConflictDetector
{
    private static readonly (string Process, string Label)[] Known =
    {
        ("lghub", "Logitech G HUB"),
        ("lghub_agent", "Logitech G HUB (agent)"),
        ("lghub_system_tray", "Logitech G HUB (zone de notification)"),
        ("lcore", "Logitech Gaming Software"),
        ("openrgb", "OpenRGB"),
        ("signalrgb", "SignalRGB"),
        ("icue", "Corsair iCUE"),
        ("armourycrate.service", "ASUS Armoury Crate"),
        ("razer synapse 3", "Razer Synapse"),
        ("razer synapse service", "Razer Synapse"),
        ("aurora", "Aurora RGB"),
        ("artemis.ui.windows", "Artemis RGB"),
    };

    /// <summary>Libellés des logiciels RGB actuellement en cours d'exécution.</summary>
    public static IReadOnlyList<string> Detect()
    {
        var found = new List<string>();
        Process[] all;
        try { all = Process.GetProcesses(); }
        catch (InvalidOperationException) { return found; }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in all)
        {
            try { names.Add(p.ProcessName); }
            catch (InvalidOperationException) { }
            finally { p.Dispose(); }
        }
        foreach (var (process, label) in Known)
            if (names.Contains(process) && !found.Contains(label)) found.Add(label);
        return found;
    }
}

/// <summary>
/// Charge du processeur (toujours disponible) et température (si Windows expose une zone thermique ACPI
/// via les compteurs de performance, sans droits administrateur ni pilote).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class CpuSensors : IDisposable
{
    private long _lastIdle, _lastTotal;
    private IntPtr _query = IntPtr.Zero;
    private IntPtr _counter = IntPtr.Zero;
    private bool _temperatureUnavailable;

    public SensorSnapshot Read()
    {
        double load = ReadLoad();
        double? temp = ReadTemperature();
        return new SensorSnapshot(temp, load, temp.HasValue ? "Zone thermique ACPI (Windows)" : "Indisponible sur ce PC");
    }

    private double ReadLoad()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return 0;
        long total = kernel + user; // le temps noyau inclut le temps d'inactivité
        long dIdle = idle - _lastIdle, dTotal = total - _lastTotal;
        _lastIdle = idle;
        _lastTotal = total;
        if (dTotal <= 0) return 0;
        return Math.Clamp(1.0 - dIdle / (double)dTotal, 0, 1);
    }

    private double? ReadTemperature()
    {
        if (_temperatureUnavailable) return null;
        try
        {
            if (_query == IntPtr.Zero)
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0) { _temperatureUnavailable = true; return null; }
                if (PdhAddEnglishCounter(_query, @"\Thermal Zone Information(*)\Temperature", IntPtr.Zero, out _counter) != 0)
                {
                    _temperatureUnavailable = true;
                    return null;
                }
                PdhCollectQueryData(_query);
            }
            if (PdhCollectQueryData(_query) != 0) return null;
            uint size = 0;
            int status = PdhGetFormattedCounterArray(_counter, PDH_FMT_DOUBLE, ref size, out uint count, IntPtr.Zero);
            if (status != PDH_MORE_DATA || size == 0) return null;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(_counter, PDH_FMT_DOUBLE, ref size, out count, buffer) != 0) return null;
                double max = double.MinValue;
                int itemSize = IntPtr.Size == 8 ? 24 : 16;
                int valueOffset = IntPtr.Size == 8 ? 16 : 8;
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = buffer + i * itemSize;
                    int cstatus = Marshal.ReadInt32(item + IntPtr.Size);
                    if (cstatus != 0) continue;
                    double kelvin = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item + valueOffset));
                    double c = kelvin - 273.15;
                    if (c > 5 && c < 125) max = Math.Max(max, c);
                }
                return max == double.MinValue ? null : max;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch (DllNotFoundException)
        {
            _temperatureUnavailable = true;
            return null;
        }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
        _query = IntPtr.Zero;
    }

    private const uint PDH_FMT_DOUBLE = 0x00000200;
    private const int PDH_MORE_DATA = unchecked((int)0x800007D2);

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern int PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")] private static extern int PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern int PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr buffer);
    [DllImport("pdh.dll")] private static extern int PdhCloseQuery(IntPtr query);
}
