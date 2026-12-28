using System.Text.Json;

namespace CasualNoMore;

/// <summary>Um jogo no perfil. Só hardcore conta, como no resto do app.</summary>
/// <param name="Award">A situação para o site: mastered, completed, beaten-hardcore, beaten-softcore ou vazio.</param>
public sealed record GameProgress(int Id, string Title, string Icon, string Console, int Total, int Earned, DateTime? Last, string Award, DateTime? AwardAt)
{
    public int Left => Math.Max(0, Total - Earned);
    /// <summary>O site mantém o título mesmo se o set ganhar conquistas depois.</summary>
    public bool Mastered => Award == "mastered" || Total > 0 && Earned >= Total;
    public bool Beaten => !Mastered && Award == "beaten-hardcore";

    public static GameProgress Parse(JsonElement e) => new(e.Int("GameID"), e.Text("Title"), e.Text("ImageIcon"), e.Text("ConsoleName"),
        e.Int("MaxPossible"), e.Int("NumAwardedHardcore"), e.Date("MostRecentAwardedDate"), e.Text("HighestAwardKind"), e.Date("HighestAwardDate"));
}

/// <summary>Uma conquista obtida em hardcore, em qualquer jogo.</summary>
public sealed record EarnedUnlock(int Id, DateTime At, string Title, string Badge, int Points, string Game)
{
    /// <summary>A linha pode ser de softcore: aí não conta.</summary>
    public static EarnedUnlock? Parse(JsonElement e) => e.Int("HardcoreMode") == 1 && e.Date("Date") is { } at
        ? new(e.Int("AchievementID"), at, e.Text("Title"), e.Text("BadgeName"), e.Int("Points"), e.Text("GameTitle")) : null;
}
