using System;
using System.IO;
using Xunit;

namespace GammaDeck.Tests;

public sealed class AppConfigTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "GammaDeck.Tests." + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAllProperties()
    {
        Directory.CreateDirectory(_tempDir);
        string path = Path.Combine(_tempDir, "config.json");

        var cfg = new AppConfig
        {
            Language = "tr",
            Reapply = false,
            AutoProfile = true,
            ApplyOnStartup = true,
            LastProfile = "Tarkov Night",
            ResetHotkey = "Ctrl+Shift+0",
            Profiles =
            {
                new Profile
                {
                    Name = "Tarkov Night",
                    Hotkey = "Ctrl+Alt+2",
                    Monitor = @"\\.\DISPLAY1",
                    ProcessName = "EscapeFromTarkov.exe",
                    Settings = ColorSettings.Uniform(1.75, 10, 5),
                },
            },
        };

        cfg.Save(path);
        var loaded = AppConfig.Load(path);

        Assert.Equal("tr", loaded.Language);
        Assert.False(loaded.Reapply);
        Assert.True(loaded.AutoProfile);
        Assert.True(loaded.ApplyOnStartup);
        Assert.Equal("Tarkov Night", loaded.LastProfile);
        Assert.Equal("Ctrl+Shift+0", loaded.ResetHotkey);
        Assert.Single(loaded.Profiles);
        Assert.Equal("EscapeFromTarkov.exe", loaded.Profiles[0].ProcessName);
        Assert.Equal(1.75, loaded.Profiles[0].Settings.Red.Gamma);
    }

    [Fact]
    public void Load_CorruptJson_BacksUpBadFileAndReturnsDefaults()
    {
        Directory.CreateDirectory(_tempDir);
        string path = Path.Combine(_tempDir, "config.json");
        File.WriteAllText(path, "{ invalid json");

        var loaded = AppConfig.Load(path);

        Assert.True(File.Exists(Path.Combine(_tempDir, "config.bad.json")));
        Assert.Equal(2, loaded.Profiles.Count);
        Assert.Equal("Desktop", loaded.Profiles[0].Name);
    }
}
