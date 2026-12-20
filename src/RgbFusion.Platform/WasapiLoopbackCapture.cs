using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using RgbFusion.Core.Audio;
using RgbFusion.Core.Diagnostics;

namespace RgbFusion.Platform;

/// <summary>
/// Capture WASAPI en mode « loopback » du son réellement diffusé par Windows (périphérique de sortie par défaut).
/// Les échantillons sont transmis directement à l'analyseur puis oubliés : rien n'est enregistré ni transmis.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WasapiLoopbackCapture : IDisposable
{
    private readonly AudioAnalyzer _analyzer;
    private readonly DiagnosticLog _log;
    private Thread? _thread;
    private volatile bool _running;

    public WasapiLoopbackCapture(AudioAnalyzer analyzer, DiagnosticLog log)
    {
        _analyzer = analyzer;
        _log = log;
    }

    public bool IsRunning => _running;
    public string? DeviceDescription { get; private set; }
    public string? LastError { get; private set; }
    public int SampleRate { get; private set; }
    public int Channels { get; private set; }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "RGB Fusion — capture audio" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(1500);
        _thread = null;
        LastError = null;
        _analyzer.Reset();
    }

    private void Run()
    {
        while (_running)
        {
            try
            {
                CaptureSession();
            }
            catch (Exception ex)
            {
                if (LastError != ex.Message) _log.Warning("Audio", "Capture interrompue : " + ex.Message);
                LastError = ex.Message;
            }
            // Nouvelle tentative (changement de périphérique, périphérique invalidé...).
            for (int i = 0; i < 10 && _running; i++) Thread.Sleep(100);
        }
    }

    private void CaptureSession()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        IMMDevice? device = null;
        IAudioClient? client = null;
        IAudioCaptureClient? capture = null;
        IntPtr format = IntPtr.Zero;
        try
        {
            Check(enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device), "périphérique de sortie par défaut");
            Check(device.GetId(out var deviceIdPtr), "identifiant du périphérique");
            string deviceId = Marshal.PtrToStringUni(deviceIdPtr) ?? "";
            Marshal.FreeCoTaskMem(deviceIdPtr);

            var iid = typeof(IAudioClient).GUID;
            Check(device.Activate(ref iid, ClsCtx.All, IntPtr.Zero, out var clientObj), "activation du client audio");
            client = (IAudioClient)clientObj;

            Check(client.GetMixFormat(out format), "format de mixage");
            var fmt = ParseFormat(format);
            SampleRate = fmt.SampleRate;
            Channels = fmt.Channels;
            _analyzer.SetSampleRate(fmt.SampleRate);

            const long bufferDuration = 1_000_000; // 100 ms en unités de 100 ns
            Check(client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback, bufferDuration, 0, format, IntPtr.Zero), "initialisation loopback");
            var captureIid = typeof(IAudioCaptureClient).GUID;
            Check(client.GetService(ref captureIid, out var captureObj), "service de capture");
            capture = (IAudioCaptureClient)captureObj;
            Check(client.Start(), "démarrage");

            DeviceDescription = $"{fmt.SampleRate} Hz, {fmt.Channels} canaux, {(fmt.IsFloat ? "flottant" : "entier")} {fmt.BitsPerSample} bits";
            LastError = null;
            _log.Info("Audio", "Capture loopback démarrée : " + DeviceDescription);

            float[] mono = new float[8192];
            var lastData = DateTime.UtcNow;
            var lastDeviceCheck = DateTime.UtcNow;
            while (_running)
            {
                Thread.Sleep(10);
                bool gotData = false;
                Check(capture.GetNextPacketSize(out uint packet), "lecture");
                while (packet > 0)
                {
                    Check(capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _), "tampon");
                    int n = (int)Math.Min(frames, (uint)mono.Length);
                    if ((flags & 0x2) != 0) Array.Clear(mono, 0, n); // AUDCLNT_BUFFERFLAGS_SILENT
                    else Downmix(data, n, fmt, mono);
                    _analyzer.AddSamples(new ReadOnlySpan<float>(mono, 0, n));
                    Check(capture.ReleaseBuffer(frames), "libération du tampon");
                    Check(capture.GetNextPacketSize(out packet), "lecture");
                    gotData = true;
                }

                var now = DateTime.UtcNow;
                if (gotData) lastData = now;
                else if ((now - lastData).TotalMilliseconds > 50)
                {
                    // Le loopback ne fournit aucune donnée quand rien n'est joué : on injecte du silence.
                    _analyzer.AddSilence((int)(fmt.SampleRate * (now - lastData).TotalSeconds));
                    lastData = now;
                }

                if ((now - lastDeviceCheck).TotalSeconds > 3)
                {
                    lastDeviceCheck = now;
                    if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var current) == 0)
                    {
                        current.GetId(out var idPtr);
                        string id = Marshal.PtrToStringUni(idPtr) ?? "";
                        Marshal.FreeCoTaskMem(idPtr);
                        Marshal.ReleaseComObject(current);
                        if (id != deviceId)
                        {
                            _log.Info("Audio", "Périphérique de sortie modifié : reconnexion de la capture.");
                            break;
                        }
                    }
                }
            }
            client.Stop();
        }
        finally
        {
            if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
            if (capture != null) Marshal.ReleaseComObject(capture);
            if (client != null) Marshal.ReleaseComObject(client);
            if (device != null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private readonly record struct WaveFormat(int SampleRate, int Channels, int BitsPerSample, int BlockAlign, bool IsFloat);

    private static readonly Guid FloatSubtype = new("00000003-0000-0010-8000-00aa00389b71");

    private static WaveFormat ParseFormat(IntPtr p)
    {
        ushort tag = (ushort)Marshal.ReadInt16(p, 0);
        int channels = (ushort)Marshal.ReadInt16(p, 2);
        int rate = Marshal.ReadInt32(p, 4);
        int blockAlign = (ushort)Marshal.ReadInt16(p, 12);
        int bits = (ushort)Marshal.ReadInt16(p, 14);
        bool isFloat = tag == 3;
        if (tag == 0xFFFE)
        {
            var sub = Marshal.PtrToStructure<Guid>(p + 24);
            isFloat = sub == FloatSubtype;
        }
        return new WaveFormat(rate, Math.Max(1, channels), bits, blockAlign, isFloat);
    }

    private static unsafe void Downmix(IntPtr data, int frames, WaveFormat f, float[] mono)
    {
        byte* b = (byte*)data;
        int bytesPerSample = f.BitsPerSample / 8;
        for (int i = 0; i < frames; i++)
        {
            float sum = 0;
            byte* frame = b + i * f.BlockAlign;
            for (int c = 0; c < f.Channels; c++)
            {
                byte* s = frame + c * bytesPerSample;
                float v;
                if (f.IsFloat && f.BitsPerSample == 32) v = *(float*)s;
                else if (f.BitsPerSample == 16) v = *(short*)s / 32768f;
                else if (f.BitsPerSample == 24) v = ((s[0] << 8) | (s[1] << 16) | (s[2] << 24)) / 2147483648f;
                else if (f.BitsPerSample == 32) v = *(int*)s / 2147483648f;
                else v = 0;
                sum += v;
            }
            mono[i] = sum / f.Channels;
        }
    }

    private static void Check(int hr, string step)
    {
        if (hr < 0) throw new COMException($"WASAPI ({step}) : 0x{hr:X8}", hr);
    }

    public void Dispose() => Stop();

    // ---------------- Interop COM ----------------
    private enum EDataFlow { Render = 0, Capture = 1 }
    private enum ERole { Console = 0, Multimedia = 1, Communications = 2 }
    private enum AudioClientShareMode { Shared = 0, Exclusive = 1 }

    [Flags]
    private enum AudioClientStreamFlags { None = 0, Loopback = 0x00020000 }

    [Flags]
    private enum ClsCtx { All = 0x17 }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, ClsCtx clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr properties);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        [PreserveSig] int Initialize(AudioClientShareMode shareMode, AudioClientStreamFlags streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr audioSessionGuid);
        [PreserveSig] int GetBufferSize(out uint bufferFrames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(AudioClientShareMode shareMode, IntPtr format, out IntPtr closestMatch);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr eventHandle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
