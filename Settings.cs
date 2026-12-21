using System.Text.Json;
using Microsoft.Win32;

namespace GotifyWindows;

public class AppSettings
{
    public string ServerUrl { get; set; } = "";
    public string ClientToken { get; set; } = "";
    public int PopupSeconds { get; set; } = 6;
    public int RecentCount { get; set; } = 5;
    public int MinPriority { get; set; } = 0;
    public bool PlaySound { get; set; } = true;
    public bool LaunchOnBoot { get; set; } = true;

    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GotifyWindows");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "GotifyWindows";

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        ApplyAutostart();
    }

    public void ApplyAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key == null) return;
        if (LaunchOnBoot)
            key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
        else
            key.DeleteValue(RunName, false);
    }
}
