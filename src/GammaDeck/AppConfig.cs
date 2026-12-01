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
    /// <summary>Optional foreground executable name(s), comma-separated (e.g. EscapeFromTarkov.exe).</summary>
    public string ProcessName { get; set; } = "";
    public ColorSettings Settings { get; set; } = new();
}

/// <summary>Persisted as JSON in %AppData%\GammaDeck\config.json.</summary>
public sealed class AppConfig
{
    /// <summary>"en" or "tr"; empty = follow the system language.</summary>
    public string Language { get; set; } = "";
    public bool Reapply { get; set; } = true;
    public bool AutoProfile { get; set; } = true;
    public bool ApplyOnStartup { get; set; } = false;
    public string LastProfile { get; set; } = "";
    public string ResetHotkey { get; set; } = "Ctrl+Alt+0";
    public List<Profile> Profiles { get; set; } = new();

    internal static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GammaDeck");
    private static string DefaultFilePath => Path.Combine(Dir, "config.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppConfig Load() => Load(DefaultFilePath);

    internal static AppConfig Load(string filePath)
    {
        if (!File.Exists(filePath)) return CreateDefault();
        try
        {
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(filePath), Options) ?? CreateDefault();
        }
        catch (Exception)
        {
            // Keep the unreadable file for the user instead of silently overwriting it.
            string dir = Path.GetDirectoryName(filePath) ?? Dir;
            File.Copy(filePath, Path.Combine(dir, "config.bad.json"), true);
            return CreateDefault();
        }
    }

    public void Save() => Save(DefaultFilePath);

    internal void Save(string filePath)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(filePath, JsonSerializer.Serialize(this, Options));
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
