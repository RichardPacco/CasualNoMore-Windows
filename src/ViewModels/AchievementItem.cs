namespace CasualNoMore;

/// <summary>Mesmas faixas do app mobile.</summary>
public enum RarityTier { Common, Uncommon, Rare, Epic, Legendary, Pearlescent }

public sealed class AchievementItem(int id, ImageCache cache) : Observable
{
    bool _pinned, _fresh;

    public int Id => id;
    public LazyImage Badge { get; } = new(cache);
    public Achievement Model { get; private set; } = new() { Id = id };
    public string Title => Model.Title;
    public string Description => Model.Description;
    public bool Unlocked => Model.Unlocked;
    public AchievementType Type => Model.Type;
    public string Points => $"{Model.Points} pts";
    public string Status { get; private set; } = "";
    public string Rarity { get; private set; } = "";
    public string RarityHardcore { get; private set; } = "";
    public RarityTier Tier { get; private set; }
    public bool Missable => Model.Type == AchievementType.Missable && !Model.Unlocked;
    public bool CanPin => IsPinned || !Model.Unlocked;
    public string PinLabel => Lang.T(IsPinned ? "unpin" : "pin", Title);
    public bool IsPinned { get => _pinned; private set => Set(ref _pinned, value); }
    public bool IsSelected { get; private set; }

    /// <summary>Marca a conquista cujos comentários estão abertos.</summary>
    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        Raise(nameof(IsSelected));
    }

    public bool IsFresh { get => _fresh; private set => Set(ref _fresh, value); }

    internal static RarityTier TierOf(double percent) => percent switch
    {
        > 50 => RarityTier.Common,
        > 25 => RarityTier.Uncommon,
        > 10 => RarityTier.Rare,
        > 5 => RarityTier.Epic,
        > 1 => RarityTier.Legendary,
        _ => RarityTier.Pearlescent,
    };

    internal static double Percent(int count, int players) => players > 0 ? Math.Min(100, 100.0 * count / players) : 0;
    internal static string Format(double percent) => percent.ToString("0.0", Lang.Culture) + "%";

    /// <summary>"Caçando agora" na live.</summary>
    public bool IsHunting { get; private set; }
    public bool CanHunt { get; private set; }
    /// <summary>A pessoa tirou do card da live.</summary>
    public bool IsSkipped { get; private set; }
    public string SkipLabel => Lang.T(IsSkipped ? "unskip" : "skipOne", Title);
    public string HuntText => Lang.T(IsHunting ? "huntOn" : "huntOff");
    public bool Matches(string text) => Title.Contains(text, StringComparison.CurrentCultureIgnoreCase) || Description.Contains(text, StringComparison.CurrentCultureIgnoreCase);
    public string HuntLabel => Lang.T(IsHunting ? "unhunt" : "hunt", Title);

    public void Update(Achievement model, int players, bool pinned, bool fresh, bool hunting, bool canHunt, bool skipped)
    {
        Model = model;
        (IsHunting, CanHunt, IsSkipped) = (hunting && !model.Unlocked, canHunt && !model.Unlocked, skipped && !model.Unlocked);
        IsPinned = pinned;
        IsFresh = fresh;
        Badge.SetPath(model.BadgePath);
        // Raridade como no site: todos os desbloqueios ÷ total de jogadores.
        var percent = Percent(Math.Max(model.NumAwarded, model.NumAwardedHardcore), players);
        Rarity = Format(percent);
        RarityHardcore = Format(Percent(model.NumAwardedHardcore, players));
        Tier = TierOf(percent);
        Status = model.EarnedHardcore is { } at
            ? Lang.T("unlockedAt", at.ToLocalTime())
            : Lang.T(model.Earned != null ? "softcoreOnly" : "locked");
        foreach (var name in new[] { nameof(Title), nameof(Description), nameof(Unlocked), nameof(Type), nameof(Points),
                     nameof(Status), nameof(Rarity), nameof(RarityHardcore), nameof(Tier), nameof(Missable),
                     nameof(CanPin), nameof(PinLabel), nameof(IsHunting), nameof(CanHunt), nameof(HuntLabel), nameof(HuntText), nameof(IsSkipped), nameof(SkipLabel) }) Raise(name);
    }
}
