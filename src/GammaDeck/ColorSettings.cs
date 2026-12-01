using System;

namespace GammaDeck;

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

    public bool SameAs(ChannelSettings o) => Gamma == o.Gamma && Brightness == o.Brightness && Contrast == o.Contrast;
}

public sealed class ColorSettings
{
    public ChannelSettings Red { get; set; } = new();
    public ChannelSettings Green { get; set; } = new();
    public ChannelSettings Blue { get; set; } = new();

    public ChannelSettings this[int channel] => channel switch { 0 => Red, 1 => Green, _ => Blue };

    public static ColorSettings Uniform(double gamma, double brightness, double contrast)
    {
        var c = new ChannelSettings { Gamma = gamma, Brightness = brightness, Contrast = contrast };
        return new ColorSettings { Red = c.Clone(), Green = c.Clone(), Blue = c.Clone() };
    }

    public ColorSettings Clone() => new() { Red = Red.Clone(), Green = Green.Clone(), Blue = Blue.Clone() };

    /// <summary>Builds a 768-entry GDI gamma ramp (R, G, B).</summary>
    public ushort[] BuildRamp()
    {
        var ramp = new ushort[768];
        for (int c = 0; c < 3; c++)
            for (int i = 0; i < 256; i++)
                ramp[c * 256 + i] = (ushort)Math.Round(this[c].Map(i / 255.0) * 65535.0);
        return ramp;
    }
}
