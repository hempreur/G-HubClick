using System;
using System.Threading;
using RgbFusion.Core.Color;
using RgbFusion.Core.Layout;

namespace RgbFusion.Core.Engine;

/// <summary>
/// Transmet les images au périphérique en limitant le trafic USB : seules les zones modifiées sont envoyées,
/// la cadence est plafonnée, et une couleur identique sur toutes les zones utilise une commande unique.
/// </summary>
public sealed class FrameDispatcher
{
    private readonly Func<IRgbDevice?> _deviceProvider;
    private readonly RgbColor[] _sent = new RgbColor[G213Layout.ZoneCount];
    private readonly object _lock = new();
    private bool _needsFullRefresh = true;
    private double _lastSend = double.NegativeInfinity;
    private IRgbDevice? _lastDevice;
    private long _packets;
    private long _errors;
    private long _frames;

    public FrameDispatcher(Func<IRgbDevice?> deviceProvider) => _deviceProvider = deviceProvider;

    /// <summary>Cadence maximale d'envoi au périphérique (images par seconde).</summary>
    public double MaxRate { get; set; } = 30;

    public long PacketsSent => Interlocked.Read(ref _packets);
    public long Errors => Interlocked.Read(ref _errors);
    public long FramesSent => Interlocked.Read(ref _frames);
    public string? LastError { get; private set; }

    public event EventHandler<string>? SendFailed;

    /// <summary>Force le renvoi complet de toutes les zones à la prochaine image (après reconnexion ou reprise).</summary>
    public void ForceRefresh()
    {
        lock (_lock) _needsFullRefresh = true;
    }

    /// <summary>Soumet une image. Retourne le nombre de paquets envoyés.</summary>
    public int Submit(ReadOnlySpan<RgbColor> frame, double now)
    {
        lock (_lock)
        {
            var device = _deviceProvider();
            if (device is null || !device.IsConnected) return 0;
            if (!ReferenceEquals(device, _lastDevice))
            {
                _lastDevice = device;
                _needsFullRefresh = true;
            }

            int zoneCount = Math.Min(device.Capabilities.ZoneCount, Math.Min(frame.Length, _sent.Length));
            double rate = Math.Min(MaxRate, Math.Max(1, device.Capabilities.MaxUpdatesPerSecond));
            if (!_needsFullRefresh && now - _lastSend < 1.0 / rate - 1e-6) return 0;

            int changed = 0;
            bool allSame = true;
            for (int i = 0; i < zoneCount; i++)
            {
                if (_needsFullRefresh || frame[i] != _sent[i]) changed++;
                if (frame[i] != frame[0]) allSame = false;
            }
            if (changed == 0) return 0;

            int packets = 0;
            try
            {
                if (allSame && changed > 1 && zoneCount == device.Capabilities.ZoneCount)
                {
                    device.SetAllZones(frame[0]);
                    packets = 1;
                    for (int i = 0; i < zoneCount; i++) _sent[i] = frame[0];
                }
                else
                {
                    for (int i = 0; i < zoneCount; i++)
                    {
                        if (!_needsFullRefresh && frame[i] == _sent[i]) continue;
                        device.SetZoneColor(i, frame[i]);
                        _sent[i] = frame[i];
                        packets++;
                    }
                }
                _needsFullRefresh = false;
                _lastSend = now;
                Interlocked.Add(ref _packets, packets);
                Interlocked.Increment(ref _frames);
                return packets;
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _errors);
                LastError = ex.Message;
                _needsFullRefresh = true;
                SendFailed?.Invoke(this, ex.Message);
                return packets;
            }
        }
    }
}
