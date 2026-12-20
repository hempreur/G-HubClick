using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using RgbFusion.Core.Engine;

namespace RgbFusion.Devices;

/// <summary>
/// Accès HID natif de Windows (SetupAPI + hid.dll). Utilise uniquement le pilote HID de Windows,
/// fourni et signé par Microsoft : aucun pilote tiers n'est installé.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsHidEnumerator : IHidEnumerator
{
    public bool IsSupported => true;

    public IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null)
    {
        var result = new List<HidDeviceInfo>();
        Native.HidD_GetHidGuid(out var guid);
        var set = Native.SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            var data = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVICE_INTERFACE_DATA>() };
            for (uint index = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data); index++)
            {
                string? path = GetPath(set, ref data);
                if (path is null) continue;
                var info = Describe(path);
                if (info is null) continue;
                if (vendorId.HasValue && info.VendorId != vendorId.Value) continue;
                result.Add(info);
            }
        }
        finally
        {
            Native.SetupDiDestroyDeviceInfoList(set);
        }
        return result;
    }

    private static string? GetPath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA data)
    {
        Native.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int required, IntPtr.Zero);
        if (required <= 0) return null;
        IntPtr buffer = Marshal.AllocHGlobal(required);
        try
        {
            // cbSize de SP_DEVICE_INTERFACE_DETAIL_DATA_W : 8 en 64 bits, 6 en 32 bits.
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, out _, IntPtr.Zero)) return null;
            return Marshal.PtrToStringUni(buffer + 4);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static HidDeviceInfo? Describe(string path)
    {
        // Accès 0 : permet de lire les attributs même des interfaces réservées par Windows (clavier, souris).
        using var handle = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid) return null;

        var attrs = new Native.HIDD_ATTRIBUTES { Size = Marshal.SizeOf<Native.HIDD_ATTRIBUTES>() };
        if (!Native.HidD_GetAttributes(handle, ref attrs)) return null;

        ushort usagePage = 0, usage = 0;
        int inLen = 0, outLen = 0, featLen = 0;
        if (Native.HidD_GetPreparsedData(handle, out var preparsed))
        {
            try
            {
                if (Native.HidP_GetCaps(preparsed, out var caps) == Native.HIDP_STATUS_SUCCESS)
                {
                    usagePage = caps.UsagePage;
                    usage = caps.Usage;
                    inLen = caps.InputReportByteLength;
                    outLen = caps.OutputReportByteLength;
                    featLen = caps.FeatureReportByteLength;
                }
            }
            finally
            {
                Native.HidD_FreePreparsedData(preparsed);
            }
        }

        var sb = new StringBuilder(256);
        string product = Native.HidD_GetProductString(handle, sb, sb.Capacity * 2) ? sb.ToString() : "Périphérique HID";
        return new HidDeviceInfo(path, attrs.VendorID, attrs.ProductID, usagePage, usage, inLen, outLen, featLen, product);
    }

    public IHidTransport Open(HidDeviceInfo device) => new WindowsHidTransport(device);
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsHidTransport : IHidTransport
{
    private const int WriteTimeoutMs = 500;
    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;
    private readonly HidDeviceInfo _info;
    private bool _disposed;

    public WindowsHidTransport(HidDeviceInfo info)
    {
        _info = info;
        _handle = Native.CreateFile(info.Path, Native.GENERIC_WRITE,
            Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (_handle.IsInvalid)
        {
            int err = Marshal.GetLastWin32Error();
            throw new DeviceCommunicationException($"Impossible d'ouvrir l'interface HID ({new Win32Exception(err).Message}).");
        }
        _stream = new FileStream(_handle, FileAccess.Write, 0, isAsync: true);
    }

    public bool IsOpen => !_disposed && !_handle.IsClosed;

    public void Write(byte[] report)
    {
        if (!IsOpen) throw new DeviceCommunicationException("Interface HID fermée.");
        if (report.Length != _info.OutputReportLength)
            throw new DeviceCommunicationException($"Taille de rapport {report.Length} incompatible (attendu {_info.OutputReportLength}).");
        try
        {
            Task t = _stream.WriteAsync(report, 0, report.Length);
            if (!t.Wait(WriteTimeoutMs))
            {
                Native.CancelIoEx(_handle, IntPtr.Zero);
                throw new DeviceCommunicationException("Délai dépassé lors de l'envoi au clavier.");
            }
        }
        catch (AggregateException ex) when (ex.InnerException is IOException io)
        {
            // Repli : certains contrôleurs refusent WriteFile mais acceptent HidD_SetOutputReport.
            if (!Native.HidD_SetOutputReport(_handle, report, report.Length))
                throw new DeviceCommunicationException("Échec d'écriture HID : " + io.Message, io);
        }
        catch (IOException io)
        {
            if (!Native.HidD_SetOutputReport(_handle, report, report.Length))
                throw new DeviceCommunicationException("Échec d'écriture HID : " + io.Message, io);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _stream.Dispose(); } catch (IOException) { }
        _handle.Dispose();
    }
}

[SupportedOSPlatform("windows")]
internal static class Native
{
    public const int DIGCF_PRESENT = 0x02;
    public const int DIGCF_DEVICEINTERFACE = 0x10;
    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;
    public const uint FILE_SHARE_READ = 0x1;
    public const uint FILE_SHARE_WRITE = 0x2;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
    public const int HIDP_STATUS_SUCCESS = 0x00110000;

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [DllImport("hid.dll")]
    public static extern void HidD_GetHidGuid(out Guid hidGuid);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetAttributes(SafeFileHandle device, ref HIDD_ATTRIBUTES attributes);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr preparsedData);

    [DllImport("hid.dll")]
    public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll")]
    public static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

    [DllImport("hid.dll", CharSet = CharSet.Unicode)]
    public static extern bool HidD_GetProductString(SafeFileHandle device, StringBuilder buffer, int bufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_SetOutputReport(SafeFileHandle device, byte[] report, int reportLength);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, int deviceInterfaceDetailDataSize, out int requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);
}
