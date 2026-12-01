using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GammaDeck;

public sealed class Profile
{
    public string Name { get; set; } = "";
    public string Hotkey { get; set; } = "";
    /// <summary>GDI device name (e.g. \\.\DISPLAY1); empty = all monitors.</summary>
    public string Monitor { get; set; } = "";
    public ColorSettings Settings { get; set; } = new();
}

/// <summary>Persisted as JSON in %AppData%\GammaDeck\config.json.</summary>
public sealed class AppConfig
{
    /// <summary>"en" or "tr"; empty = follow the system language.</summary>
    public string Language { get; set; } = "";
    public bool Reapply { get; set; } = true;
    public string ResetHotkey { get; set; } = "Ctrl+Alt+0";
    public List<Profile> Profiles { get; set; } = new();

    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GammaDeck");
    private static string FilePath => Path.Combine(Dir, "config.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppConfig Load()
    {
        if (!File.Exists(FilePath)) return CreateDefault();
        try
        {
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath), Options) ?? CreateDefault();
        }
        catch (Exception)
        {
            // Keep the unreadable file for the user instead of silently overwriting it.
            File.Copy(FilePath, Path.Combine(Dir, "config.bad.json"), true);
            return CreateDefault();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
    }

    private static AppConfig CreateDefault() => new()
    {
        Profiles =
        {
            new Profile { Name = "Desktop", Hotkey = "Ctrl+Alt+1" },
            new Profile { Name = "Tarkov Night", Hotkey = "Ctrl+Alt+2", Settings = ColorSettings.Uniform(1.6, 5, 0) },
        },
    };
}
