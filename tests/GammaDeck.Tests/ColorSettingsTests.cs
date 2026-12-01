using Xunit;

namespace GammaDeck.Tests;

public sealed class ColorSettingsTests
{
    [Fact]
    public void NeutralChannel_ProducesLinearRamp()
    {
        var ramp = ColorSettings.Uniform(1.0, 0, 0).BuildRamp();

        Assert.Equal(768, ramp.Length);
        for (int c = 0; c < 3; c++)
        {
            Assert.Equal((ushort)0, ramp[c * 256]);
            Assert.Equal((ushort)65535, ramp[c * 256 + 255]);
            for (int i = 1; i < 256; i++)
                Assert.True(ramp[c * 256 + i] > ramp[c * 256 + i - 1]);
        }
    }

    [Fact]
    public void GammaAboveOne_BrightensMidtones_BelowOne_DarkensMidtones()
    {
        var bright = new ChannelSettings { Gamma = 2.0 };
        var dark = new ChannelSettings { Gamma = 0.5 };

        Assert.True(bright.Map(0.5) > 0.5);
        Assert.True(dark.Map(0.5) < 0.5);
    }

    [Theory]
    [InlineData(3.0, 100, 100)]
    [InlineData(0.3, -100, -100)]
    public void ExtremeValues_ClampToValidRange(double gamma, double brightness, double contrast)
    {
        var settings = ColorSettings.Uniform(gamma, brightness, contrast);
        var ramp = settings.BuildRamp();

        Assert.All(ramp, v => Assert.InRange(v, (ushort)0, (ushort)65535));
    }

    [Fact]
    public void PerChannelSettings_WriteDistinctSlicesInRamp()
    {
        var settings = new ColorSettings
        {
            Red = new ChannelSettings { Gamma = 1.8 },
            Green = new ChannelSettings { Gamma = 1.0 },
            Blue = new ChannelSettings { Gamma = 0.6 },
        };

        var ramp = settings.BuildRamp();
        ushort rMid = ramp[128];
        ushort gMid = ramp[256 + 128];
        ushort bMid = ramp[512 + 128];

        Assert.True(rMid > gMid);
        Assert.True(gMid > bMid);
    }

    [Fact]
    public void Clone_ProducesIndependentCopy()
    {
        var original = ColorSettings.Uniform(1.5, 10, -5);
        var clone = original.Clone();

        clone.Red.Gamma = 2.2;
        Assert.Equal(1.5, original.Red.Gamma);
        Assert.False(original.Red.SameAs(clone.Red));
        Assert.True(original.Green.SameAs(clone.Green));
    }
}
