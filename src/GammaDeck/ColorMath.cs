using System;

namespace GammaDeck;

/// <summary>Small color helpers. 3x3 matrices are row-major and act on column vectors: out = M * rgb.</summary>
public static class ColorMath
{
    public static readonly double[] Identity = { 1, 0, 0, 0, 1, 0, 0, 0, 1 };

    /// <summary>Approximate blackbody color (Tanner Helland), each component 0..1.</summary>
    public static (double R, double G, double B) KelvinToRgb(double kelvin)
    {
        double t = Math.Clamp(kelvin, 1000, 40000) / 100.0;
        double r, g, b;

        if (t <= 66) r = 255;
        else r = 329.698727446 * Math.Pow(t - 60, -0.1332047592);

        if (t <= 66) g = 99.4708025861 * Math.Log(t) - 161.1195681661;
        else g = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);

        if (t >= 66) b = 255;
        else if (t <= 19) b = 0;
        else b = 138.5177312231 * Math.Log(t - 10) - 305.0447927307;

        return (Math.Clamp(r, 0, 255) / 255, Math.Clamp(g, 0, 255) / 255, Math.Clamp(b, 0, 255) / 255);
    }

    /// <summary>Fully saturated color for a hue in degrees, each component 0..1.</summary>
    public static (double R, double G, double B) HueToRgb(double hue)
    {
        double h = ((hue % 360) + 360) % 360 / 60.0;
        double x = 1 - Math.Abs(h % 2 - 1);
        return (int)h switch
        {
            0 => (1, x, 0),
            1 => (x, 1, 0),
            2 => (0, 1, x),
            3 => (0, x, 1),
            4 => (x, 0, 1),
            _ => (1, 0, x),
        };
    }

    public static double[] Multiply(double[] a, double[] b)
    {
        var m = new double[9];
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                m[r * 3 + c] = a[r * 3] * b[c] + a[r * 3 + 1] * b[3 + c] + a[r * 3 + 2] * b[6 + c];
        return m;
    }

    private static double[] Add(double[] a, double[] b, double scaleB = 1)
    {
        var m = new double[9];
        for (int i = 0; i < 9; i++) m[i] = a[i] + scaleB * b[i];
        return m;
    }

    /// <summary>Saturation matrix (Rec. 709 luma). 0 = grey, 1 = unchanged, 2 = double.</summary>
    public static double[] Saturation(double s)
    {
        const double lr = 0.2126, lg = 0.7152, lb = 0.0722;
        return new[]
        {
            lr + s * (1 - lr), lg - s * lg, lb - s * lb,
            lr - s * lr, lg + s * (1 - lg), lb - s * lb,
            lr - s * lr, lg - s * lg, lb + s * (1 - lb),
        };
    }

    // Daltonization (Fidaner et al.): simulate the deficiency in LMS space, then move the lost
    // contrast into channels the viewer can still see.
    private static readonly double[] RgbToLms =
    {
        17.8824, 43.5161, 4.11935,
        3.45565, 27.1554, 3.86714,
        0.0299566, 0.184309, 1.46709,
    };

    private static readonly double[] LmsToRgb =
    {
        0.0809444479, -0.130504409, 0.116721066,
        -0.0102485335, 0.0540193266, -0.113614708,
        -0.000365296938, -0.00412161469, 0.693511405,
    };

    private static readonly double[] ErrorShift =
    {
        0, 0, 0,
        0.7, 1, 0,
        0.7, 0, 1,
    };

    private static double[] SimulationLms(ColorblindType type) => type switch
    {
        ColorblindType.Protanopia => new[] { 0, 2.02344, -2.52581, 0, 1, 0, 0, 0, 1 },
        ColorblindType.Deuteranopia => new[] { 1, 0, 0, 0.494207, 0, 1.24827, 0, 0, 1 },
        _ => new[] { 1, 0, 0, 0, 1, 0, -0.395913, 0.801109, 0 },
    };

    /// <summary>Color-vision-deficiency simulation in RGB.</summary>
    public static double[] SimulateColorblind(ColorblindType type) =>
        Multiply(LmsToRgb, Multiply(SimulationLms(type), RgbToLms));

    /// <summary>Correction matrix: I + strength * Shift * (I - Sim).</summary>
    public static double[] ColorblindCorrection(ColorblindType type, double strength)
    {
        if (strength <= 0) return (double[])Identity.Clone();
        var error = Add(Identity, SimulateColorblind(type), -1);
        return Add(Identity, Multiply(ErrorShift, error), strength);
    }

    /// <summary>Combined saturation, black &amp; white and colorblind matrix for the settings.</summary>
    public static double[] EffectMatrix(ColorSettings s)
    {
        double sat = s.Saturation / 100.0 * (1 - Math.Clamp(s.BlackWhite, 0, 100) / 100.0);
        var m = Saturation(sat);
        if (s.ColorblindStrength > 0)
            m = Multiply(ColorblindCorrection(s.ColorblindType, s.ColorblindStrength / 100.0), m);
        return m;
    }

    public static bool IsIdentity(double[] m)
    {
        for (int i = 0; i < 9; i++)
            if (Math.Abs(m[i] - Identity[i]) > 1e-6) return false;
        return true;
    }
}
