using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace NotiTop;

/// <summary>Everything the user can change. Saved as JSON in %APPDATA%\NotiTop\settings.json.</summary>
public class Settings
{
    // Behaviour
    public int Seconds { get; set; } = 6;
    public string Position { get; set; } = "TopCenter";   // TopCenter, TopLeft, TopRight, BottomCenter
    public int Width { get; set; } = 440;
    public int MaxVisible { get; set; } = 4;
    public bool Paused { get; set; }
    public bool HideWindowsBanners { get; set; }           // opt-in, reversible
    public List<string> MutedApps { get; set; } = new();
    public List<string> KnownApps { get; set; } = new();
    public bool FirstRunDone { get; set; }

    // Look
    public string Theme { get; set; } = "control";
    public string Accent { get; set; } = "#FF5A1F";
    public string Data { get; set; } = "#2FD4FF";
    public string Background { get; set; } = "#0A1116";
    public int BackgroundOpacity { get; set; } = 97;
    public string Border { get; set; } = "#1E2B33";
    public string Title { get; set; } = "#E8EEF2";
    public string Body { get; set; } = "#B9C8D0";
    public string Muted { get; set; } = "#93A7B2";
    public bool Halo { get; set; } = true;
    public bool PulseDot { get; set; } = true;
    public bool TimeBar { get; set; } = true;
    public bool Uppercase { get; set; } = true;
    public bool ShowAppIcon { get; set; } = true;

    // ---------------------------------------------------------------

    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NotiTop");
    static string FilePath => Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Current { get; private set; } = Load();
    public static event Action? Changed;

    static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch { /* broken file: start with defaults */ }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        Changed?.Invoke();
    }

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this))!;

    public void ApplyTheme(string id)
    {
        Theme = id;
        var t = Themes.Get(id);
        Accent = t.Accent; Data = t.Data; Background = t.Background; Border = t.Border;
        Title = t.Title; Body = t.Body; Muted = t.Muted; Halo = t.Halo; Uppercase = t.Uppercase;
    }
}

public record ThemePreset(string Id, string Name, string Accent, string Data, string Background,
                          string Border, string Title, string Body, string Muted, bool Halo, bool Uppercase);

public static class Themes
{
    public static readonly ThemePreset[] All =
    {
        new("control",  "Centro de control", "#FF5A1F", "#2FD4FF", "#0A1116", "#1E2B33", "#E8EEF2", "#B9C8D0", "#93A7B2", true,  true),
        new("graphite", "Grafito",           "#8AB4F8", "#8AB4F8", "#202124", "#3C4043", "#F1F3F4", "#C9CDD1", "#9AA0A6", false, false),
        new("light",    "Claro",             "#FF5A1F", "#0B7FA8", "#FFFFFF", "#DADFE3", "#111417", "#3A4248", "#6B767D", false, false),
        new("midnight", "Medianoche",        "#C792EA", "#7FDBCA", "#0F1020", "#2A2B45", "#ECEBFF", "#BDBCE0", "#8C8BB0", true,  false),
    };

    public static ThemePreset Get(string id) => Array.Find(All, t => t.Id == id) ?? All[0];
}
