using System.Text.Json;

namespace CasualNoMore;

public sealed class Game
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string Console { get; init; } = "";
    public string Icon { get; init; } = "";
    public int Players { get; init; }
    /// <summary>Tempo total de jogo da conta, contado pelo site.</summary>
    public TimeSpan Played { get; init; }
    public Dictionary<int, Achievement> Achievements { get; init; } = [];

    public int NumUnlocked => Achievements.Values.Count(a => a.Unlocked);
    /// <summary>Todas as conquistas obtidas em hardcore.</summary>
    public bool Mastered => Achievements.Count > 0 && NumUnlocked == Achievements.Count;
    public int PointsUnlocked => Achievements.Values.Where(a => a.Unlocked).Sum(a => a.Points);
    public int PointsTotal => Achievements.Values.Sum(a => a.Points);

    public static Game Parse(JsonElement e)
    {
        if (e.Int("ID") == 0) throw new FormatException("Jogo sem ID.");
        return new()
        {
            Id = e.Int("ID"),
            Title = e.Text("Title"),
            Console = e.Text("ConsoleName"),
            Icon = e.Text("ImageIcon"),
            Players = e.Int("NumDistinctPlayers"),
            Played = TimeSpan.FromSeconds(Math.Max(0, e.Int("UserTotalPlaytime"))),
            Achievements = (e.Get("Achievements")?.Items() ?? []).Select(a => new Achievement
            {
                Id = a.Int("ID"),
                Title = a.Text("Title"),
                Description = a.Text("Description"),
                Points = a.Int("Points"),
                Badge = a.Text("BadgeName"),
                Order = a.Int("DisplayOrder"),
                NumAwarded = a.Int("NumAwarded"),
                NumAwardedHardcore = a.Int("NumAwardedHardcore"),
                Type = ParseType(a.Text("type")),
                Earned = a.Date("DateEarned"),
                EarnedHardcore = a.Date("DateEarnedHardcore"),
            }).ToDictionary(a => a.Id),
        };
    }

    static AchievementType ParseType(string text) =>
        text.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_') switch
        {
            "progression" => AchievementType.Progression,
            "win_condition" => AchievementType.WinCondition,
            "missable" => AchievementType.Missable,
            _ => AchievementType.None,
        };

    /// <summary>Marca o que consta nos desbloqueios recentes da conta.</summary>
    public void ApplyRecent(IEnumerable<RecentUnlock> recent)
    {
        foreach (var r in recent)
        {
            if (!Achievements.TryGetValue(r.AchievementId, out var a)) continue;
            if (r.Hardcore) a.EarnedHardcore ??= r.Date;
            a.Earned ??= r.Date;
        }
    }

    public Dictionary<int, UnlockState> States() =>
        Achievements.ToDictionary(p => p.Key, p => p.Value.State);
}
