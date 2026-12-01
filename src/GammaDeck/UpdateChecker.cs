using System;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace GammaDeck;

internal sealed record UpdateInfo(string Tag, string Url);

/// <summary>
/// Lightweight one-shot GitHub release checker (no background polling or auto-downloading).
/// </summary>
internal static class UpdateChecker
{
    private const string LatestApiUrl = "https://api.github.com/repos/AlperenNyKs/GammaDeck/releases/latest";
    internal const string ReleasesPageUrl = "https://github.com/AlperenNyKs/GammaDeck/releases/latest";

    public static Version CurrentVersion =>
        NormalizeVersion(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    public static string CurrentVersionText
    {
        get
        {
            var v = CurrentVersion;
            return $"v{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static async Task<(bool Ok, UpdateInfo? Update)> CheckAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("GammaDeck");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            string json = await client.GetStringAsync(LatestApiUrl).ConfigureAwait(false);
            return (true, ParseLatestRelease(json, CurrentVersion));
        }
        catch (Exception)
        {
            return (false, null);
        }
    }

    internal static UpdateInfo? ParseLatestRelease(string json, Version currentVersion)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("tag_name", out var tagEl)) return null;

        string? tag = tagEl.GetString();
        if (!TryParseVersion(tag, out var latest)) return null;

        if (latest <= NormalizeVersion(currentVersion)) return null;

        string url = ReleasesPageUrl;
        if (root.TryGetProperty("html_url", out var urlEl))
        {
            string? candidate = urlEl.GetString();
            if (!string.IsNullOrWhiteSpace(candidate) &&
                candidate.StartsWith("https://github.com/AlperenNyKs/GammaDeck/", StringComparison.OrdinalIgnoreCase))
            {
                url = candidate;
            }
        }

        return new UpdateInfo(tag!.Trim(), url);
    }

    internal static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag)) return false;

        string cleaned = tag.Trim().TrimStart('v', 'V');
        int suffixIdx = cleaned.IndexOfAny(new[] { '-', '+' });
        if (suffixIdx >= 0) cleaned = cleaned[..suffixIdx];

        if (!Version.TryParse(cleaned, out var parsed)) return false;
        version = NormalizeVersion(parsed);
        return true;
    }

    private static Version NormalizeVersion(Version v) =>
        new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));

    public static void OpenReleasePage(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception) { /* ignore if shell cannot open browser */ }
    }
}
