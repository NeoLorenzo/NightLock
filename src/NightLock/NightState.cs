using System.Text.Json;

namespace NightLock;

/// <summary>How many unlocks have happened in the current night, so each one gets less time.</summary>
public sealed class NightState
{
    public DateTime Night { get; set; }
    public int Unlocks { get; set; }

    public static string DefaultPath => Path.Combine(Config.Dir, "state.json");

    /// <summary>Unlocks so far in the night that started at <paramref name="night"/> (0 for a new night).</summary>
    public static int UnlocksSoFar(DateTime night, string? path = null)
    {
        try
        {
            var s = JsonSerializer.Deserialize<NightState>(File.ReadAllText(path ?? DefaultPath));
            return s != null && s.Night == night ? s.Unlocks : 0;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static void Record(DateTime night, int unlocks, string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new NightState { Night = night, Unlocks = unlocks }));
    }
}
