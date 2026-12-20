using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using RgbFusion.Core.Input;
using RgbFusion.Core.Layout;

namespace RgbFusion.Platform;

/// <summary>
/// Crochet clavier bas niveau utilisé UNIQUEMENT pour les effets réactifs.
/// Chaque appui est immédiatement converti en numéro de zone (1 à 5) et en instant ; le code de la touche
/// n'est ni conservé, ni journalisé, ni transmis. Le crochet n'est installé que lorsqu'un effet réactif est actif.
/// Doit être installé depuis un thread disposant d'une boucle de messages (thread de l'interface).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int LLKHF_EXTENDED = 0x01;

    private readonly KeyboardActivity _activity;
    private readonly Func<double> _clock;
    private readonly LowLevelKeyboardProc _proc;
    // État « touche enfoncée » transitoire, uniquement pour ignorer la répétition automatique.
    private readonly bool[] _down = new bool[256];
    private IntPtr _hook = IntPtr.Zero;

    public KeyboardHook(KeyboardActivity activity, Func<double> clock)
    {
        _activity = activity;
        _clock = clock;
        _proc = Callback;
    }

    public bool IsInstalled => _hook != IntPtr.Zero;

    public void Install()
    {
        if (_hook != IntPtr.Zero) return;
        using var module = Process.GetCurrentProcess().MainModule;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(module?.ModuleName), 0);
        if (_hook == IntPtr.Zero) throw new InvalidOperationException($"Installation du crochet clavier impossible (erreur {Marshal.GetLastWin32Error()}).");
    }

    public void Uninstall()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        Array.Clear(_down);
        _activity.Clear();
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vk = data.vkCode & 0xFF;
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                if (!_down[vk])
                {
                    _down[vk] = true;
                    int id = G213Layout.KeyIdFromHook(data.scanCode, (data.flags & LLKHF_EXTENDED) != 0, vk);
                    int zone = G213Layout.ZoneForKeyId(id);
                    if (zone > 0) _activity.RegisterPress(zone - 1, _clock());
                }
            }
            else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
            {
                _down[vk] = false;
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Uninstall();

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public int vkCode;
        public int scanCode;
        public int flags;
        public int time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc proc, IntPtr hMod, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
