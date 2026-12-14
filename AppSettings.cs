using System.Text.Json;

namespace PasswordVault;

/// <summary>Small non-secret preferences, stored next to the vault file.</summary>
public sealed class AppSettings
{
    public bool MonitorEnabled { get; set; }
    public bool TrayHintShown { get; set; }
    /// <summary>The one-time "turn on the password monitor?" question has been asked.</summary>
    public bool MonitorPromptShown { get; set; }

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(VaultStore.DefaultPath)!, "settings.json");

    public static AppSettings Load(string? path = null)
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path ?? DefaultPath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
