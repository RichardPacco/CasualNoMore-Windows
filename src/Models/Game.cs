using System.Text.Json;

namespace CasualNoMore;

public sealed class Game
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string Console { get; init; } = "";
    public string Icon { get; init; } = "";
    // As imagens do jogo no site; vazio = ele não tem.
    public string Scene { get; init; } = "";
    public string TitleScreen { get; init; } = "";
    public string Box { get; init; } = "";
    /// <summary>A melhor imagem para o fundo da tela Jogando; vazio = nenhuma.</summary>
    public string Art => new[] { Scene, TitleScreen, Box }.FirstOrDefault(path => path != "") ?? "";
    public int Players { get; init; }
    /// <summary>Tempo total de jogo da conta, contado pelo site.</summary>
    public TimeSpan Played { get; init; }
    public Dictionary<int, Achievement> Achievements { get; init; } = [];

    public int NumUnlocked => Achievements.Values.Count(a => a.Unlocked);
    /// <summary>Todas as conquistas obtidas em hardcore.</summary>
    public bool Mastered => Achievements.Count > 0 && NumUnlocked == Achievements.Count;
    public int PointsUnlocked => Achievements.Values.Where(a => a.Unlocked).Sum(a => a.Points);
    public int PointsTotal => Achievements.Values.Sum(a => a.Points);

    /// <summary>No lugar das que faltam, o site manda uma imagem que diz "No Screenshot Found".</summary>
    const string NoPicture = "/Images/000002.png";

    public static Game Parse(JsonElement e)
    {
        if (e.Int("ID") == 0) throw new FormatException("Jogo sem ID.");
        string Picture(string name) => e.Text(name) is var path && path != NoPicture ? path : "";
        return new()
        {
            Id = e.Int("ID"),
            Title = e.Text("Title"),
            Console = e.Text("ConsoleName"),
            Icon = e.Text("ImageIcon"),
            Scene = Picture("ImageIngame"), TitleScreen = Picture("ImageTitle"), Box = Picture("ImageBoxArt"),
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
