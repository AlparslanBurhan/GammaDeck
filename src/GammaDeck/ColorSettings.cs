using System;
using System.Collections.Generic;
using System.Linq;

namespace GammaDeck;

/// <summary>Per-channel fine tuning (Channels tab), applied after the global adjustments.</summary>
public sealed class ChannelSettings
{
    /// <summary>0.30 .. 3.00, 1.00 = neutral. Higher = brighter mid-tones.</summary>
    public double Gamma { get; set; } = 1.0;

    /// <summary>-100 .. 100, 0 = neutral.</summary>
    public double Brightness { get; set; }

    /// <summary>-100 .. 100, 0 = neutral.</summary>
    public double Contrast { get; set; }

    public ChannelSettings Clone() => (ChannelSettings)MemberwiseClone();

    /// <summary>Maps an input level (0..1) to an output level (0..1).</summary>
    public double Map(double x)
    {
        double v = Math.Pow(x, 1.0 / Gamma);
        v = (v - 0.5) * (1.0 + Contrast / 100.0) + 0.5 + Brightness / 200.0;
        return Math.Clamp(v, 0.0, 1.0);
    }

    public bool IsNeutral => Gamma == 1.0 && Brightness == 0 && Contrast == 0;

    public bool SameAs(ChannelSettings o) => Gamma == o.Gamma && Brightness == o.Brightness && Contrast == o.Contrast;
}

public sealed class CurvePoint
{
    public double X { get; set; }
    public double Y { get; set; }

    public CurvePoint() { }
    public CurvePoint(double x, double y) { X = x; Y = y; }
}

/// <summary>Tone curves edited on the Curves tab: a master curve plus one per channel.</summary>
public sealed class CurveSet
{
    public List<CurvePoint> Master { get; set; } = Identity();
    public List<CurvePoint> Red { get; set; } = Identity();
    public List<CurvePoint> Green { get; set; } = Identity();
    public List<CurvePoint> Blue { get; set; } = Identity();

    public static List<CurvePoint> Identity() => new() { new(0, 0), new(1, 1) };

    /// <summary>0 = master, 1/2/3 = R/G/B.</summary>
    public List<CurvePoint> this[int index]
    {
        get => index switch { 0 => Master, 1 => Red, 2 => Green, _ => Blue };
        set
        {
            switch (index)
            {
                case 0: Master = value; break;
                case 1: Red = value; break;
                case 2: Green = value; break;
                default: Blue = value; break;
            }
        }
    }

    public CurveSet Clone() => new()
    {
        Master = Copy(Master), Red = Copy(Red), Green = Copy(Green), Blue = Copy(Blue),
    };

    private static List<CurvePoint> Copy(List<CurvePoint> pts) => pts.Select(p => new CurvePoint(p.X, p.Y)).ToList();
}

public enum ColorblindType
{
    Protanopia = 1,
    Deuteranopia = 2,
    Tritanopia = 3,
}

/// <summary>
/// Everything a profile stores. Tone and white-balance settings go into the GPU gamma ramp;
/// saturation, black &amp; white and colorblind correction need a color matrix (see <see cref="ColorEffect"/>);
/// sharpness is sent to the monitor over DDC/CI (see <see cref="Ddc"/>).
/// </summary>
public sealed class ColorSettings
{
    // ---- Light ----
    /// <summary>0.30 .. 3.00, 1 = neutral.</summary>
    public double Gamma { get; set; } = 1.0;
    /// <summary>-100 .. 100 (= -2 .. +2 stops).</summary>
    public double Exposure { get; set; }
    /// <summary>-100 .. 100, additive offset.</summary>
    public double Brightness { get; set; }
    /// <summary>-100 .. 100, around mid grey.</summary>
    public double Contrast { get; set; }
    /// <summary>0 .. 0.5: input level that becomes black (crushes shadows).</summary>
    public double BlackPoint { get; set; }
    /// <summary>0 .. 0.5: lowest output level (lifts blacks).</summary>
    public double BlackLevel { get; set; }
    /// <summary>0.5 .. 1: highest output level.</summary>
    public double WhiteLevel { get; set; } = 1.0;
    /// <summary>-100 .. 100: lifts or deepens dark tones.</summary>
    public double Shadows { get; set; }
    /// <summary>-100 .. 100: lifts or lowers bright tones.</summary>
    public double Highlights { get; set; }

    // ---- Color ----
    /// <summary>Kelvin, 3000 .. 10000, 6500 = neutral.</summary>
    public double Temperature { get; set; } = 6500;
    /// <summary>-100 (green) .. 100 (magenta).</summary>
    public double GreenMagenta { get; set; }
    /// <summary>0 .. 360 degrees.</summary>
    public double TintHue { get; set; } = 30;
    /// <summary>0 .. 100 %.</summary>
    public double TintStrength { get; set; }
    /// <summary>0 .. 200 %, 100 = neutral. Needs the color matrix.</summary>
    public double Saturation { get; set; } = 100;

    // ---- Black & white / colorblind (color matrix) ----
    /// <summary>0 .. 100 %.</summary>
    public double BlackWhite { get; set; }
    public ColorblindType ColorblindType { get; set; } = ColorblindType.Deuteranopia;
    /// <summary>0 .. 100 %.</summary>
    public double ColorblindStrength { get; set; }

    // ---- Monitor (DDC/CI) ----
    /// <summary>0 .. 100 % of the monitor's sharpness range; -1 = leave the monitor alone.</summary>
    public int Sharpness { get; set; } = -1;

    // ---- Channels / curves ----
    public ChannelSettings Red { get; set; } = new();
    public ChannelSettings Green { get; set; } = new();
    public ChannelSettings Blue { get; set; } = new();
    public CurveSet Curves { get; set; } = new();

    public ChannelSettings this[int channel] => channel switch { 0 => Red, 1 => Green, _ => Blue };

    public static ColorSettings Uniform(double gamma, double brightness, double contrast)
    {
        var c = new ChannelSettings { Gamma = gamma, Brightness = brightness, Contrast = contrast };
        return new ColorSettings { Red = c.Clone(), Green = c.Clone(), Blue = c.Clone() };
    }

    public ColorSettings Clone()
    {
        var c = (ColorSettings)MemberwiseClone();
        c.Red = Red.Clone();
        c.Green = Green.Clone();
        c.Blue = Blue.Clone();
        c.Curves = Curves.Clone();
        return c;
    }

    /// <summary>True when the color matrix (saturation, B&amp;W, colorblind) would change anything.</summary>
    public bool NeedsMatrix => Saturation != 100 || BlackWhite > 0 || ColorblindStrength > 0;

    /// <summary>
    /// Moves equal, non-neutral R/G/B channel values (configs from v1.x) into the global sliders.
    /// Returns true when something was migrated.
    /// </summary>
    public bool MigrateUniformChannels()
    {
        if (Red.IsNeutral || !Red.SameAs(Green) || !Red.SameAs(Blue)) return false;
        if (Gamma != 1.0 || Brightness != 0 || Contrast != 0) return false;
        Gamma = Red.Gamma;
        Brightness = Red.Brightness;
        Contrast = Red.Contrast;
        Red = new();
        Green = new();
        Blue = new();
        return true;
    }

    /// <summary>Maps an input level (0..1) of one channel through the full tone pipeline.</summary>
    public double Map(int channel, double x) => Map(channel, x, ChannelGains(), new ToneCurve(Curves.Master), new ToneCurve(Curves[channel + 1]));

    private double Map(int channel, double x, double[] gains, ToneCurve master, ToneCurve curve)
    {
        // Input black point, exposure, gamma.
        double v = BlackPoint > 0 ? Math.Max(0, (x - BlackPoint) / (1 - BlackPoint)) : x;
        if (Exposure != 0) v *= Math.Pow(2, Exposure / 50.0);
        v = Math.Clamp(v, 0, 1);
        if (Gamma != 1.0) v = Math.Pow(v, 1.0 / Gamma);

        // Shadows / highlights: smooth bumps that keep the curve monotonic for |amount| <= 1.
        if (Shadows != 0) v += Shadows / 100.0 * v * (1 - v) * (1 - v);
        if (Highlights != 0) v += Highlights / 100.0 * v * v * (1 - v);

        v = (v - 0.5) * (1.0 + Contrast / 100.0) + 0.5 + Brightness / 200.0;
        v = Math.Clamp(v, 0, 1);

        // White balance / tint, then per-channel tuning and curves.
        v *= gains[channel];
        v = this[channel].Map(v);
        v = curve.Eval(master.Eval(v));

        // Output levels.
        return Math.Clamp(BlackLevel + v * (WhiteLevel - BlackLevel), 0, 1);
    }

    /// <summary>Per-channel multipliers from temperature, green-magenta and tint (max gain = 1).</summary>
    public double[] ChannelGains()
    {
        var (r, g, b) = ColorMath.KelvinToRgb(Temperature);
        var (nr, ng, nb) = ColorMath.KelvinToRgb(6500);
        double[] gains = { r / nr, g / ng, b / nb };

        if (GreenMagenta > 0) gains[1] *= 1 - GreenMagenta / 200.0;
        else if (GreenMagenta < 0) { gains[0] *= 1 + GreenMagenta / 200.0; gains[2] *= 1 + GreenMagenta / 200.0; }

        if (TintStrength > 0)
        {
            var (tr, tg, tb) = ColorMath.HueToRgb(TintHue);
            double t = TintStrength / 100.0;
            gains[0] *= 1 - t + t * tr;
            gains[1] *= 1 - t + t * tg;
            gains[2] *= 1 - t + t * tb;
        }

        double max = Math.Max(gains[0], Math.Max(gains[1], gains[2]));
        if (max > 0)
            for (int i = 0; i < 3; i++) gains[i] /= max;
        return gains;
    }

    /// <summary>Builds a 768-entry GDI gamma ramp (R, G, B).</summary>
    /// <param name="overlay">Quick tray adjustments (dim / eye care) applied on top.</param>
    public ushort[] BuildRamp(QuickOverlay? overlay = null)
    {
        var gains = ChannelGains();
        var master = new ToneCurve(Curves.Master);
        var ramp = new ushort[768];
        for (int c = 0; c < 3; c++)
        {
            var curve = new ToneCurve(Curves[c + 1]);
            double extra = overlay?.Gain(c) ?? 1.0;
            for (int i = 0; i < 256; i++)
                ramp[c * 256 + i] = (ushort)Math.Round(Math.Clamp(Map(c, i / 255.0, gains, master, curve) * extra, 0, 1) * 65535.0);
        }
        return ramp;
    }
}

/// <summary>Tray quick settings layered on top of whatever profile is active.</summary>
public sealed record QuickOverlay(double DimPercent, bool EyeCare)
{
    public const double EyeCareKelvin = 4200;

    public bool IsNeutral => DimPercent <= 0 && !EyeCare;

    public double Gain(int channel)
    {
        double g = 1 - Math.Clamp(DimPercent, 0, 90) / 100.0;
        if (EyeCare)
        {
            var (r, gg, b) = ColorMath.KelvinToRgb(EyeCareKelvin);
            var (nr, ng, nb) = ColorMath.KelvinToRgb(6500);
            double[] k = { r / nr, gg / ng, b / nb };
            g *= k[channel] / Math.Max(k[0], Math.Max(k[1], k[2]));
        }
        return g;
    }
}

/// <summary>Monotone cubic (Fritsch–Carlson) interpolation through curve points.</summary>
public sealed class ToneCurve
{
    private readonly double[] _x, _y, _m;
    private readonly bool _identity;

    public ToneCurve(IReadOnlyList<CurvePoint> points)
    {
        var pts = points.OrderBy(p => p.X).ToList();
        if (pts.Count < 2) pts = CurveSet.Identity();
        _x = pts.Select(p => Math.Clamp(p.X, 0, 1)).ToArray();
        _y = pts.Select(p => Math.Clamp(p.Y, 0, 1)).ToArray();
        _identity = pts.Count == 2 && _x[0] == 0 && _y[0] == 0 && _x[1] == 1 && _y[1] == 1;

        int n = _x.Length;
        var d = new double[n - 1];
        for (int i = 0; i < n - 1; i++)
        {
            double dx = _x[i + 1] - _x[i];
            d[i] = dx > 1e-9 ? (_y[i + 1] - _y[i]) / dx : 0;
        }
        _m = new double[n];
        _m[0] = d[0];
        _m[n - 1] = d[n - 2];
        for (int i = 1; i < n - 1; i++)
            _m[i] = d[i - 1] * d[i] <= 0 ? 0 : (d[i - 1] + d[i]) / 2;
        for (int i = 0; i < n - 1; i++)
        {
            if (d[i] == 0) { _m[i] = 0; _m[i + 1] = 0; continue; }
            double a = _m[i] / d[i], b = _m[i + 1] / d[i];
            double s = a * a + b * b;
            if (s > 9)
            {
                double t = 3 / Math.Sqrt(s);
                _m[i] = t * a * d[i];
                _m[i + 1] = t * b * d[i];
            }
        }
    }

    public double Eval(double x)
    {
        if (_identity) return x;
        int n = _x.Length;
        if (x <= _x[0]) return _y[0];
        if (x >= _x[n - 1]) return _y[n - 1];
        int i = 0;
        while (i < n - 2 && x > _x[i + 1]) i++;
        double h = _x[i + 1] - _x[i];
        if (h <= 1e-9) return _y[i + 1];
        double t = (x - _x[i]) / h, t2 = t * t, t3 = t2 * t;
        double v = (2 * t3 - 3 * t2 + 1) * _y[i] + (t3 - 2 * t2 + t) * h * _m[i]
                 + (-2 * t3 + 3 * t2) * _y[i + 1] + (t3 - t2) * h * _m[i + 1];
        return Math.Clamp(v, 0, 1);
    }
}
