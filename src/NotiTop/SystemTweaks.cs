using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace NotiTop;

/// <summary>
/// Turns Windows' own pop-ups (bottom-right banners) off, and puts them back exactly as they were.
/// Notifications still reach the notification center (Win + N).
/// </summary>
public static class WindowsBanners
{
    const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    static string BackupPath => Path.Combine(Settings.Folder, "banners-backup.json");

    // app key -> original ShowBanner value (null = value did not exist)
    static Dictionary<string, int?> LoadBackup()
    {
        try
        {
            if (File.Exists(BackupPath))
                return JsonSerializer.Deserialize<Dictionary<string, int?>>(File.ReadAllText(BackupPath)) ?? new();
        }
        catch { }
        return new();
    }

    static void SaveBackup(Dictionary<string, int?> b)
    {
        Directory.CreateDirectory(Settings.Folder);
        File.WriteAllText(BackupPath, JsonSerializer.Serialize(b));
    }

    /// <summary>Turns banners off for every app, remembering the original value first.</summary>
    public static void Hide()
    {
        using var root = Registry.CurrentUser.OpenSubKey(KeyPath);
        if (root == null) return;
        var backup = LoadBackup();
        bool changed = false;
        foreach (var name in root.GetSubKeyNames())
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"{KeyPath}\{name}", writable: true);
            if (k == null) continue;
            var current = k.GetValue("ShowBanner") as int?;
            if (current == 0) continue;
            if (!backup.ContainsKey(name)) { backup[name] = current; changed = true; }
            k.SetValue("ShowBanner", 0, RegistryValueKind.DWord);
        }
        if (changed) SaveBackup(backup);
    }

    /// <summary>Puts every banner back the way it was before NotiTop touched it.</summary>
    public static void Restore()
    {
        foreach (var (name, original) in LoadBackup())
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"{KeyPath}\{name}", writable: true);
            if (k == null) continue;
            if (original == null) k.DeleteValue("ShowBanner", throwOnMissingValue: false);
            else k.SetValue("ShowBanner", original.Value, RegistryValueKind.DWord);
        }
        try { File.Delete(BackupPath); } catch { }
    }
}

public static class StartWithWindows
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "NotiTop";

    public static bool IsOn
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string;
        }
    }

    public static void Set(bool on)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (k == null) return;
        if (on) k.SetValue(Name, $"\"{Environment.ProcessPath}\" --background");
        else k.DeleteValue(Name, throwOnMissingValue: false);
    }
}

public static class Shell
{
    /// <summary>Brings up the app that sent the notification; falls back to the notification center.</summary>
    public static void OpenApp(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) { OpenNotificationCenter(); return; }
        try { Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + appId) { UseShellExecute = true }); }
        catch { OpenNotificationCenter(); }
    }

    public static void OpenNotificationCenter()
    {
        try { Process.Start(new ProcessStartInfo("ms-actioncenter:") { UseShellExecute = true }); } catch { }
    }
}
