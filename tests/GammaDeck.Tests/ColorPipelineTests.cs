using System;
using System.Collections.Generic;
using Xunit;

namespace GammaDeck.Tests;

public sealed class ColorPipelineTests
{
    private static void AssertMonotonic(ushort[] ramp)
    {
        for (int c = 0; c < 3; c++)
            for (int i = 1; i < 256; i++)
                Assert.True(ramp[c * 256 + i] >= ramp[c * 256 + i - 1], $"channel {c} drops at {i}");
    }

    [Fact]
    public void DefaultSettings_ProduceIdentityRamp()
    {
        var ramp = new ColorSettings().BuildRamp();
        for (int c = 0; c < 3; c++)
            for (int i = 0; i < 256; i++)
                Assert.Equal((ushort)Math.Round(i / 255.0 * 65535), ramp[c * 256 + i]);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(-100)]
    public void ShadowsAndHighlights_StayMonotonicAtExtremes(double amount)
    {
        AssertMonotonic(new ColorSettings { Shadows = amount, Highlights = amount }.BuildRamp());
    }

    [Fact]
    public void PositiveShadows_LiftDarkTonesMoreThanBrightOnes()
    {
        var s = new ColorSettings { Shadows = 60 };
        double darkLift = s.Map(0, 0.15) - 0.15;
        double brightLift = s.Map(0, 0.9) - 0.9;
        Assert.True(darkLift > 0.05);
        Assert.True(darkLift > brightLift);
    }

    [Fact]
    public void BlackAndWhiteLevels_SetOutputRange()
    {
        var s = new ColorSettings { BlackLevel = 0.1, WhiteLevel = 0.8 };
        Assert.Equal(0.1, s.Map(0, 0), 6);
        Assert.Equal(0.8, s.Map(0, 1), 6);
    }

    [Fact]
    public void BlackPoint_CrushesInputBelowIt()
    {
        var s = new ColorSettings { BlackPoint = 0.2 };
        Assert.Equal(0, s.Map(1, 0.15), 6);
        Assert.Equal(1, s.Map(1, 1), 6);
    }

    [Fact]
    public void ExposureAndGamma_BrightenMidtones()
    {
        Assert.True(new ColorSettings { Exposure = 50 }.Map(0, 0.3) > 0.5);
        Assert.True(new ColorSettings { Gamma = 2 }.Map(0, 0.5) > 0.7);
    }

    [Fact]
    public void WarmTemperature_KeepsRedAndCutsBlue()
    {
        var gains = new ColorSettings { Temperature = 3500 }.ChannelGains();
        Assert.Equal(1, gains[0], 3);
        Assert.True(gains[2] < 0.7);

        var neutral = new ColorSettings().ChannelGains();
        Assert.All(neutral, g => Assert.Equal(1, g, 3));
    }

    [Fact]
    public void MagentaTint_CutsGreen()
    {
        var gains = new ColorSettings { GreenMagenta = 100 }.ChannelGains();
        Assert.True(gains[1] < gains[0]);
        Assert.True(gains[1] < gains[2]);
    }

    [Fact]
    public void ToneCurve_PassesThroughPointsAndStaysMonotonic()
    {
        var curve = new ToneCurve(new List<CurvePoint> { new(0, 0), new(0.25, 0.5), new(1, 1) });
        Assert.Equal(0.5, curve.Eval(0.25), 6);
        double prev = 0;
        for (int i = 0; i <= 100; i++)
        {
            double v = curve.Eval(i / 100.0);
            Assert.True(v >= prev - 1e-9);
            prev = v;
        }
    }

    [Fact]
    public void CurveSettings_ChangeOnlyTheirChannel()
    {
        var s = new ColorSettings();
        s.Curves.Red = new List<CurvePoint> { new(0, 0), new(0.5, 0.8), new(1, 1) };
        var ramp = s.BuildRamp();
        Assert.True(ramp[128] > ramp[256 + 128]);
        Assert.Equal(ramp[256 + 128], ramp[512 + 128]);
    }

    [Fact]
    public void QuickOverlay_DimsAndWarms()
    {
        var dim = new QuickOverlay(50, false);
        Assert.Equal(0.5, dim.Gain(0), 6);
        Assert.Equal(0.5, dim.Gain(2), 6);

        var eye = new QuickOverlay(0, true);
        Assert.Equal(1, eye.Gain(0), 3);
        Assert.True(eye.Gain(2) < 0.8);

        var ramp = new ColorSettings().BuildRamp(dim);
        Assert.InRange(ramp[255], 32000, 33500);
    }

    [Fact]
    public void MigrateUniformChannels_MovesEqualChannelsToGlobal()
    {
        var s = ColorSettings.Uniform(1.6, 5, 0);
        Assert.True(s.MigrateUniformChannels());
        Assert.Equal(1.6, s.Gamma);
        Assert.True(s.Red.IsNeutral && s.Green.IsNeutral && s.Blue.IsNeutral);

        var perChannel = new ColorSettings { Red = new ChannelSettings { Gamma = 1.4 } };
        Assert.False(perChannel.MigrateUniformChannels());
        Assert.Equal(1.4, perChannel.Red.Gamma);
    }

    [Fact]
    public void Clone_DeepCopiesCurves()
    {
        var a = new ColorSettings();
        var b = a.Clone();
        b.Curves.Master.Add(new CurvePoint(0.5, 0.9));
        Assert.Equal(2, a.Curves.Master.Count);
    }
}

public sealed class ColorMatrixTests
{
    private static double[] Apply(double[] m, double r, double g, double b) => new[]
    {
        m[0] * r + m[1] * g + m[2] * b,
        m[3] * r + m[4] * g + m[5] * b,
        m[6] * r + m[7] * g + m[8] * b,
    };

    [Fact]
    public void DefaultSettings_NeedNoMatrix()
    {
        var s = new ColorSettings();
        Assert.False(s.NeedsMatrix);
        Assert.True(ColorMath.IsIdentity(ColorMath.EffectMatrix(s)));
    }

    [Fact]
    public void FullBlackWhite_ProducesGrey()
    {
        var m = ColorMath.EffectMatrix(new ColorSettings { BlackWhite = 100 });
        var o = Apply(m, 1, 0.2, 0.1);
        Assert.Equal(o[0], o[1], 6);
        Assert.Equal(o[1], o[2], 6);
    }

    [Fact]
    public void Saturation_PreservesGreyAndBoostsColor()
    {
        var m = ColorMath.Saturation(1.5);
        var grey = Apply(m, 0.4, 0.4, 0.4);
        Assert.All(grey, v => Assert.Equal(0.4, v, 6));

        var red = Apply(m, 0.8, 0.2, 0.2);
        Assert.True(red[0] - red[1] > 0.6);
    }

    [Theory]
    [InlineData(ColorblindType.Protanopia)]
    [InlineData(ColorblindType.Deuteranopia)]
    [InlineData(ColorblindType.Tritanopia)]
    public void ColorblindCorrection_ZeroStrengthIsIdentity_AndGreyStaysNearGrey(ColorblindType type)
    {
        Assert.True(ColorMath.IsIdentity(ColorMath.ColorblindCorrection(type, 0)));

        var grey = Apply(ColorMath.ColorblindCorrection(type, 1), 0.5, 0.5, 0.5);
        Assert.All(grey, v => Assert.InRange(v, 0.45, 0.55));
    }

    [Fact]
    public void DeuteranopiaCorrection_SeparatesRedFromGreen()
    {
        var m = ColorMath.ColorblindCorrection(ColorblindType.Deuteranopia, 1);
        Assert.False(ColorMath.IsIdentity(m));
        var red = Apply(m, 0.8, 0.2, 0.2);
        var orig = new[] { 0.8, 0.2, 0.2 };
        double change = Math.Abs(red[0] - orig[0]) + Math.Abs(red[1] - orig[1]) + Math.Abs(red[2] - orig[2]);
        Assert.True(change > 0.05);
    }

    [Fact]
    public void KelvinToRgb_6500IsNearWhite()
    {
        var (r, g, b) = ColorMath.KelvinToRgb(6500);
        Assert.InRange(r, 0.97, 1.0);
        Assert.InRange(g, 0.95, 1.0);
        Assert.InRange(b, 0.95, 1.0);
    }
}
