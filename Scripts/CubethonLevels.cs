// Shared level settings; gameplay behavior still lives in the existing scripts.
public static class CubethonLevels
{
    public const int Count = 6;
    public static readonly string[] Names = {
        "First Steps", "Zigzag Run", "Double Trouble", "Tight Turns", "Hazard Rush", "Final Gauntlet"
    };
    public static int FromScene(string name)
    {
        const string prefix = "CubethonLevel";
        if (!name.StartsWith(prefix)) return 0;
        int level;
        return int.TryParse(name.Substring(prefix.Length), out level) && level >= 1 && level <= Count ? level : 0;
    }
    public static string Scene(int level) { return "CubethonLevel" + level; }
    public static float FinishZ(int level) { return 105f + 25f * (level-1); }
    public static float Speed(int level) { return 8f + .8f * (level-1); }
    public static float TimeLimit(int level) { return 95f + 10f * (level-1); }
}
