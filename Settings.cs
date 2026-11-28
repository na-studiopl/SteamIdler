using System.Text.Json;

namespace SteamIdler;

// A null Language follows the Windows display language.
sealed record Settings(bool KeepAwake = true, bool CloseToTray = true, string? Language = null)
{
    public static Settings Load(string file)
    {
        try
        {
            return File.Exists(file)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new Settings()
                : new Settings();
        }
        catch (JsonException)
        {
            return new Settings();
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(this));
    }
}
