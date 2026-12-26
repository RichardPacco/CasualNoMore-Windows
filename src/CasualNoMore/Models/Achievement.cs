namespace CasualNoMore;

public enum UnlockState { Locked, Softcore, Hardcore }
public enum AchievementType { None, Progression, WinCondition, Missable }

public sealed class Achievement
{
    public required int Id { get; init; }
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public int Points { get; init; }
    public string Badge { get; init; } = "";
    public int Order { get; init; }
    public int NumAwarded { get; init; }
    public int NumAwardedHardcore { get; init; }
    public AchievementType Type { get; init; }
    public DateTime? Earned { get; set; }
    public DateTime? EarnedHardcore { get; set; }

    public UnlockState State => EarnedHardcore != null ? UnlockState.Hardcore
        : Earned != null ? UnlockState.Softcore : UnlockState.Locked;
    /// <summary>Como no app mobile, só hardcore conta.</summary>
    public bool Unlocked => State == UnlockState.Hardcore;
    public string BadgePath => $"/Badge/{Badge}{(Unlocked ? "" : "_lock")}.png";
}
