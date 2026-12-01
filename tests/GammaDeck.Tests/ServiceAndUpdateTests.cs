using System;
using System.IO;
using Xunit;

namespace GammaDeck.Tests;

public sealed class ServiceAndUpdateTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "GammaDeck.Tests." + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
    }

    [Fact]
    public void RampsEqual_DetectsIdenticalAndModifiedRamps()
    {
        var a = ColorSettings.Uniform(1.5, 5, 0).BuildRamp();
        var b = ColorSettings.Uniform(1.5, 5, 0).BuildRamp();

        Assert.True(GammaService.RampsEqual(a, b));

        b[300] ^= 1;
        Assert.False(GammaService.RampsEqual(a, b));
        Assert.False(GammaService.RampsEqual(a, new ushort[10]));
    }

    [Fact]
    public void OverrideLog_CapsFileSizeAtMaxLines()
    {
        string logPath = Path.Combine(_tempDir, "overrides.log");
        var now = new DateTime(2026, 12, 1, 11, 30, 0);

        for (int i = 0; i < 81; i++)
            OverrideLog.Record(logPath, @"\\.\DISPLAY1", $"app{i}.exe", now.AddSeconds(i));

        Assert.Equal(OverrideLog.MaxLines, File.ReadAllLines(logPath).Length);

        for (int i = 81; i < 95; i++)
            OverrideLog.Record(logPath, @"\\.\DISPLAY1", $"app{i}.exe", now.AddSeconds(i));

        var lines = File.ReadAllLines(logPath);
        Assert.InRange(lines.Length, OverrideLog.MaxLines, 80);
        Assert.Contains("app94.exe", lines[^1]);
        Assert.DoesNotContain("app0.exe", lines[0]);
    }

    [Theory]
    [InlineData("v1.2.3", 1, 2, 3, 0)]
    [InlineData("V2.0", 2, 0, 0, 0)]
    [InlineData("1.0.5-rc1", 1, 0, 5, 0)]
    public void TryParseVersion_ParsesTags(string tag, int maj, int min, int build, int rev)
    {
        Assert.True(UpdateChecker.TryParseVersion(tag, out var parsed));
        Assert.Equal(new Version(maj, min, build, rev), parsed);
    }

    [Fact]
    public void ParseLatestRelease_ReturnsUpdateOnlyWhenNewer()
    {
        var current = new Version(1, 0, 0, 0);

        string newerJson = """
            {
              "tag_name": "v1.1.0",
              "html_url": "https://github.com/AlperenNyKs/GammaDeck/releases/tag/v1.1.0"
            }
            """;
        var update = UpdateChecker.ParseLatestRelease(newerJson, current);
        Assert.NotNull(update);
        Assert.Equal("v1.1.0", update!.Tag);
        Assert.Equal("https://github.com/AlperenNyKs/GammaDeck/releases/tag/v1.1.0", update.Url);

        string sameJson = """{ "tag_name": "v1.0.0", "html_url": "https://github.com/AlperenNyKs/GammaDeck/releases/tag/v1.0.0" }""";
        Assert.Null(UpdateChecker.ParseLatestRelease(sameJson, current));

        string olderJson = """{ "tag_name": "v0.9.5" }""";
        Assert.Null(UpdateChecker.ParseLatestRelease(olderJson, current));
    }

    [Fact]
    public void ParseLatestRelease_FallsBackOnUntrustedUrl()
    {
        string json = """
            {
              "tag_name": "v1.2.0",
              "html_url": "https://evil.example.com/fake"
            }
            """;
        var update = UpdateChecker.ParseLatestRelease(json, new Version(1, 0, 0, 0));
        Assert.NotNull(update);
        Assert.Equal(UpdateChecker.ReleasesPageUrl, update!.Url);
    }
}
