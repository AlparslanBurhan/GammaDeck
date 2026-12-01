using System;
using System.Runtime.InteropServices;

namespace GammaDeck;

/// <summary>
/// Full-screen color matrix through the Windows Magnification API (the same mechanism as the
/// built-in Windows color filters). It is applied by the desktop compositor, so it affects all
/// monitors and works for windowed / borderless games; exclusive fullscreen bypasses it.
/// Windows removes the effect automatically when this process exits.
/// </summary>
internal static class ColorEffect
{
    private static bool _initialized;
    private static double[] _current = (double[])ColorMath.Identity.Clone();

    public static bool IsActive => _initialized;

    /// <summary>Applies the 3x3 matrix (out = M * rgb). Identity releases the magnifier entirely.</summary>
    public static bool Apply(double[] matrix)
    {
        if (ColorMath.IsIdentity(matrix))
        {
            Reset();
            return true;
        }
        if (_initialized && Same(matrix, _current)) return true;

        if (!_initialized)
        {
            if (!MagInitialize()) return false;
            _initialized = true;
        }

        // The magnifier uses row vectors ([r g b a 1] * M), so the 3x3 part is transposed.
        var effect = new MAGCOLOREFFECT { transform = new float[25] };
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                effect.transform[c * 5 + r] = (float)matrix[r * 3 + c];
        effect.transform[3 * 5 + 3] = 1;
        effect.transform[4 * 5 + 4] = 1;

        bool ok = MagSetFullscreenColorEffect(ref effect);
        if (ok) _current = (double[])matrix.Clone();
        return ok;
    }

    public static void Reset()
    {
        if (!_initialized) return;
        var identity = new MAGCOLOREFFECT { transform = new float[25] };
        for (int i = 0; i < 5; i++) identity.transform[i * 5 + i] = 1;
        MagSetFullscreenColorEffect(ref identity);
        MagUninitialize();
        _initialized = false;
        _current = (double[])ColorMath.Identity.Clone();
    }

    private static bool Same(double[] a, double[] b)
    {
        for (int i = 0; i < 9; i++)
            if (Math.Abs(a[i] - b[i]) > 1e-6) return false;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MAGCOLOREFFECT
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
        public float[] transform;
    }

    [DllImport("Magnification.dll", SetLastError = true)]
    private static extern bool MagInitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    private static extern bool MagUninitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    private static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT pEffect);
}
