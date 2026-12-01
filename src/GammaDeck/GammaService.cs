using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GammaDeck;

public sealed record MonitorInfo(string DeviceName, string Label);

/// <summary>
/// Reads and writes the GPU output gamma ramp per display via GDI.
/// The ramps found at startup are kept so they can be restored on exit or crash.
/// </summary>
public sealed class GammaService
{
    private readonly Dictionary<string, ushort[]> _original = new();
    private bool _closed;

    public IReadOnlyList<MonitorInfo> Monitors { get; private set; } = Array.Empty<MonitorInfo>();

    public GammaService()
    {
        RefreshMonitors();
    }

    /// <summary>
    /// Re-enumerates attached displays and captures the startup ramp of any newly connected monitor.
    /// Existing original ramps are preserved so already-modified displays keep their true baseline.
    /// </summary>
    public void RefreshMonitors()
    {
        var list = EnumerateMonitors();
        foreach (var m in list)
        {
            if (_original.ContainsKey(m.DeviceName)) continue;
            var ramp = GetRamp(m.DeviceName);
            if (ramp != null) _original[m.DeviceName] = ramp;
        }
        Monitors = list;
    }

    public bool SetRamp(string device, ushort[] ramp) => !_closed && Write(device, ramp);

    /// <summary>Restores the ramps captured at startup on all displays.</summary>
    public void RestoreOriginal()
    {
        foreach (var (device, ramp) in _original) Write(device, ramp);
    }

    /// <summary>Restores the ramps captured at startup for the specified displays.</summary>
    public void RestoreOriginal(IEnumerable<string> devices)
    {
        foreach (var device in devices)
        {
            if (_original.TryGetValue(device, out var ramp)) Write(device, ramp);
        }
    }

    /// <summary>Restores the original ramps and blocks any further changes (used on exit/crash).</summary>
    public void RestoreAndClose()
    {
        _closed = true;
        RestoreOriginal();
    }

    private static bool Write(string device, ushort[] ramp)
    {
        IntPtr hdc = Native.CreateDC(null, device, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) return false;
        try { return Native.SetDeviceGammaRamp(hdc, ramp); }
        finally { Native.DeleteDC(hdc); }
    }

    private static ushort[]? GetRamp(string device)
    {
        IntPtr hdc = Native.CreateDC(null, device, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) return null;
        try
        {
            var ramp = new ushort[768];
            return Native.GetDeviceGammaRamp(hdc, ramp) ? ramp : null;
        }
        finally { Native.DeleteDC(hdc); }
    }

    private static List<MonitorInfo> EnumerateMonitors()
    {
        var list = new List<MonitorInfo>();
        var adapter = new Native.DISPLAY_DEVICE { cb = Marshal.SizeOf<Native.DISPLAY_DEVICE>() };
        for (uint i = 0; Native.EnumDisplayDevices(null, i, ref adapter, 0); i++)
        {
            if ((adapter.StateFlags & Native.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;

            var monitor = new Native.DISPLAY_DEVICE { cb = Marshal.SizeOf<Native.DISPLAY_DEVICE>() };
            string friendly = Native.EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, 0)
                ? monitor.DeviceString
                : adapter.DeviceString;
            string number = adapter.DeviceName.Replace(@"\\.\DISPLAY", "");
            string primary = (adapter.StateFlags & Native.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0 ? "  ★" : "";
            list.Add(new MonitorInfo(adapter.DeviceName, $"{number}: {friendly}{primary}"));
        }
        return list;
    }
}
