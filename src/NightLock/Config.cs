using System.Text.Json;

namespace NightLock;

/// <summary>User settings, stored as JSON in %LOCALAPPDATA%\NightLock\config.json.</summary>
public sealed class Config
{
    public TimeOnly LockStart { get; set; } = new(0, 0);
    public TimeOnly LockEnd { get; set; } = new(8, 0);
    public int WarningMinutes { get; set; } = 30;
    public int FinalWarningSeconds { get; set; } = 60;
    public int GraceMinutes { get; set; } = 5;
    public bool PlaySound { get; set; } = true;

    public string SleepTitle { get; set; } = "Listen, man, sleep is incredibly important.";
    public string SleepMessage { get; set; } =
        "You set this system up for a reason. Remember that?\n\n" +
        "You could maybe get some more work done, but really, it's time to go to bed.\n\n" +
        "If you want, set some runs or agents to run overnight.\n" +
        "You'll have time tomorrow, bro. Go to sleep.";
    public string FinalTitle { get; set; } = "Yo, time to get off.";
    public string FinalMessage { get; set; } = "Save literally everything.\n\nThis computer locks in one minute.";

    public static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NightLock");
    public static string DefaultPath => Path.Combine(Dir, "config.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Config Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Config>(File.ReadAllText(path), Json) ?? new Config();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // A broken file must never stop the lock from working: fall back to defaults.
        }
        return new Config();
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }

    public Config Clone() => JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(this, Json), Json)!;
}
