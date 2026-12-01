using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GammaDeck;

/// <summary>
/// Talks to the monitor itself over DDC/CI (like its on-screen menu). Only sharpness (VCP 0x87) is used.
/// Laptop panels and monitors with DDC/CI turned off do not answer. Calls are slow (~50 ms),
/// so they run on a single background worker, in order.
/// </summary>
internal static class Ddc
{
    private const byte VcpSharpness = 0x87;

    /// <summary>Sharpness values found before GammaDeck first changed them, per GDI device name.</summary>
    private static readonly Dictionary<string, uint> _original = new();
    private static readonly object _lock = new();
    private static Task _queue = Task.CompletedTask;

    public sealed record SharpnessInfo(uint Current, uint Max);

    /// <summary>Reads the monitor's sharpness, or null when the monitor does not support it.</summary>
    public static Task<SharpnessInfo?> ReadSharpnessAsync(string device) =>
        Enqueue(() =>
        {
            SharpnessInfo? info = null;
            WithPhysicalMonitor(device, h =>
            {
                if (GetVCPFeatureAndVCPFeatureReply(h, VcpSharpness, IntPtr.Zero, out uint cur, out uint max) && max > 0)
                    info = new SharpnessInfo(cur, max);
            });
            return info;
        });

    /// <summary>Sets sharpness as a percentage (0..100) of the monitor's range.</summary>
    public static Task SetSharpnessAsync(string device, int percent) =>
        Enqueue(() =>
        {
            WithPhysicalMonitor(device, h =>
            {
                if (!GetVCPFeatureAndVCPFeatureReply(h, VcpSharpness, IntPtr.Zero, out uint cur, out uint max) || max == 0)
                    return;
                lock (_lock)
                {
                    if (!_original.ContainsKey(device)) _original[device] = cur;
                }
                uint value = (uint)Math.Round(Math.Clamp(percent, 0, 100) / 100.0 * max);
                if (value != cur) SetVCPFeature(h, VcpSharpness, value);
            });
            return true;
        });

    /// <summary>Puts back the sharpness values found before GammaDeck changed them.</summary>
    public static Task RestoreAsync(IEnumerable<string>? devices = null) =>
        Enqueue(() =>
        {
            Dictionary<string, uint> targets;
            lock (_lock)
            {
                targets = new Dictionary<string, uint>(_original);
                if (devices != null)
                {
                    var keep = new HashSet<string>(devices);
                    foreach (var k in _original.Keys) if (!keep.Contains(k)) targets.Remove(k);
                }
                foreach (var k in targets.Keys) _original.Remove(k);
            }
            foreach (var (device, value) in targets)
                WithPhysicalMonitor(device, h => SetVCPFeature(h, VcpSharpness, value));
            return true;
        });

    /// <summary>Blocking restore for shutdown (bounded wait).</summary>
    public static void RestoreBlocking()
    {
        bool any;
        lock (_lock) any = _original.Count > 0;
        if (any) RestoreAsync().Wait(TimeSpan.FromSeconds(2));
    }

    private static Task<T> Enqueue<T>(Func<T> work)
    {
        lock (_lock)
        {
            var next = _queue.ContinueWith(_ =>
            {
                try { return work(); }
                catch (Exception) { return default!; }
            }, TaskScheduler.Default);
            _queue = next;
            return next;
        }
    }

    private static void WithPhysicalMonitor(string device, Action<IntPtr> action)
    {
        IntPtr hmon = FindMonitor(device);
        if (hmon == IntPtr.Zero) return;
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hmon, out uint count) || count == 0) return;

        var monitors = new PHYSICAL_MONITOR[count];
        if (!GetPhysicalMonitorsFromHMONITOR(hmon, count, monitors)) return;
        try
        {
            foreach (var m in monitors) action(m.hPhysicalMonitor);
        }
        finally
        {
            DestroyPhysicalMonitors(count, monitors);
        }
    }

    private static IntPtr FindMonitor(string device)
    {
        IntPtr found = IntPtr.Zero;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hmon, _, _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hmon, ref info) && string.Equals(info.szDevice, device, StringComparison.OrdinalIgnoreCase))
            {
                found = hmon;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // ---- Interop ----

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte code, IntPtr type, out uint current, out uint max);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetVCPFeature(IntPtr hMonitor, byte code, uint value);
}
