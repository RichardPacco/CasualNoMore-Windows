using System.Collections.ObjectModel;

namespace CasualNoMore;

public sealed class MainViewModel : Observable
{
    readonly Watcher _watcher;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly Dictionary<int, AchievementItem> _items = [];
    readonly HashSet<int> _fresh = [];
    int _shownGame;
    string _filter = "";
    Func<string> _status = () => Lang.T("connecting"); // funções: mudam junto com o idioma
    Func<string>? _banner;
    bool _showUnlocked;

    public MainViewModel(Watcher watcher, Settings settings, ImageCache images)
    {
        (_watcher, _settings, _images) = (watcher, settings, images);
        Avatar = new(images);
        GameIcon = new(images);
        Comments = new(watcher, images);
        watcher.Changed += Refresh;
        watcher.Unlocked += OnUnlocked;
        watcher.Updated += () => SetStatus(() => ""); // o rodapé só fala quando há algo errado
        watcher.Failed += (error, _) => SetStatus(() => error.Message); // a espera aparece na contagem
        Lang.Changed += OnLanguageChanged;
        Refresh();
    }

    public event Action? Celebrate;
    /// <summary>Jogo, fixadas ou idioma mudaram.</summary>
    public event Action? Refreshed;

    public ObservableCollection<AchievementItem> Pinned { get; } = [];
    public ObservableCollection<AchievementItem> Missable { get; } = [];
    public ObservableCollection<AchievementItem> Rows { get; } = [];
    /// <summary>A conquista do jogo atual, ou null.</summary>
    public AchievementItem? Find(int id) => _items.GetValueOrDefault(id);
    /// <summary>Todas as que faltam, perdíveis ou não, sem o filtro da tela principal.</summary>
    public IReadOnlyList<AchievementItem> Locked { get; private set; } = [];
    public LazyImage Avatar { get; }
    public LazyImage GameIcon { get; }
    public CommentsViewModel Comments { get; }

    public string UserName => _watcher.Profile?.User ?? _watcher.Api.Username;
    public string UserPoints => _watcher.Profile is not { } p ? ""
        : Lang.T("points", p.Points) + (p.SoftcorePoints > 0 ? string.Create(Lang.Culture, $" · {p.SoftcorePoints:N0} softcore") : "");
    public string GameTitle => _watcher.Game?.Title
        ?? Lang.T(_settings.Data.GameId != 0 ? "loadingGame" : "noGame");
    public string Console => _watcher.Game?.Console ?? "";
    public string Presence => _watcher.Game is { } g && _watcher.Profile is { } p && p.LastGameId == g.Id
        ? p.RichPresence : "";
    public string PercentText => _watcher.Game is { Achievements.Count: > 0 } g ? $"{100 * g.NumUnlocked / g.Achievements.Count}%" : "";
    public bool Mastered => _watcher.Game is { Mastered: true };
    public int Total => Math.Max(1, _watcher.Game?.Achievements.Count ?? 0);
    public int Done => _watcher.Game?.NumUnlocked ?? 0;
    public string DoneText => _watcher.Game is { } g ? Lang.T("achievements", g.NumUnlocked, g.Achievements.Count) : "";
    public string PointsText => _watcher.Game is { } g ? $"{g.PointsUnlocked}/{g.PointsTotal} pts" : "";
    public int LockedCount { get; private set; }
    public int UnlockedCount { get; private set; }

    public string MissableHint { get; private set; } = "";
    public string RowsHint { get; private set; } = "";
    string _countdown = "";
    /// <summary>Contagem regressiva do rodapé.</summary>
    public string Countdown { get => _countdown; private set => Set(ref _countdown, value); }

    public void UpdateCountdown()
    {
        var (left, retry) = _watcher.Next();
        Countdown = Lang.T(retry ? "retryIn" : "nextIn", (int)Math.Ceiling(left.TotalSeconds));
    }
    public string Status => _status();
    public string Banner => _banner?.Invoke() ?? "";

    void SetStatus(Func<string> status)
    {
        _status = status;
        Raise(nameof(Status));
    }

    void SetBanner(Func<string>? banner)
    {
        _banner = banner;
        Raise(nameof(Banner));
    }

    public void HideBanner() => SetBanner(null);

    /// <summary>A janela fechou: para de acompanhar o idioma.</summary>
    public void Detach() => Lang.Changed -= OnLanguageChanged;

    void OnLanguageChanged()
    {
        Refresh();
        UpdateCountdown();
        Comments.Relabel();
    }

    public string Filter { get => _filter; set { if (Set(ref _filter, value)) Refresh(); } }
    public bool ShowUnlocked
    {
        get => _showUnlocked;
        set { if (Set(ref _showUnlocked, value)) { Raise(nameof(ShowLocked)); Refresh(); } }
    }
    public bool ShowLocked { get => !_showUnlocked; set => ShowUnlocked = !value; }

    public bool FollowCurrent
    {
        get => _settings.Data.FollowCurrent;
        set { _settings.Data.FollowCurrent = value; _settings.Save(); Raise(); _ = _watcher.FollowAsync(); }
    }
    public bool Topmost
    {
        get => _settings.Data.Topmost;
        set { _settings.Data.Topmost = value; _settings.Save(); Raise(); }
    }
    public bool Sound
    {
        get => _settings.Data.Sound;
        set { _settings.Data.Sound = value; _settings.Save(); Raise(); }
    }
    public bool HideUnlocked
    {
        get => _settings.Data.HideUnlocked;
        set
        {
            _settings.Data.HideUnlocked = value;
            _settings.Save();
            Raise();
            Raise(nameof(UnlockedTabVisible));
            if (value) ShowUnlocked = false;
        }
    }

    public bool UnlockedTabVisible => !HideUnlocked;

    public void TogglePin(AchievementItem item)
    {
        _cleared = null;
        _settings.TogglePin(_shownGame, item.Id);
        Refresh();
    }

    bool _refreshing;

    public bool IsRefreshing { get => _refreshing; private set { if (Set(ref _refreshing, value)) Raise(nameof(RefreshText)); } }
    public string RefreshText => Lang.T(_refreshing ? "refreshing" : "refresh");

    /// <summary>Botão Atualizar. Dura pelo menos uma volta do ícone, para dar para ver.</summary>
    public async Task RefreshNowAsync()
    {
        if (_refreshing || _watcher.MustWait()) return;
        IsRefreshing = true;
        try { await Task.WhenAll(_watcher.RefreshAsync(), Task.Delay(800)); }
        finally { IsRefreshing = false; }
    }

    bool _huntEnabled;

    /// <summary>Com o modo streamer ligado, os cartões ganham o botão "caçando agora".</summary>
    public void EnableHunt(bool on)
    {
        _huntEnabled = on;
        Refresh();
    }

    public void ToggleHunt(AchievementItem item)
    {
        _settings.ToggleHunt(_shownGame, item.Id);
        Refresh();
    }

    // ---------- puladas na live ----------

    List<int>? _broughtBack; // o que o Trazer todas trouxe, para o Desfazer

    public int SkippedCount => Locked.Count(i => i.IsSkipped);
    /// <summary>A última que a pessoa pulou e que ainda está bloqueada, ou null.</summary>
    public AchievementItem? LastSkipped => _settings.SkippedOf(_shownGame).AsEnumerable().Reverse().Select(Find).FirstOrDefault(i => i is { IsSkipped: true });
    public bool CanUndoBringAll => _broughtBack != null;

    public void ToggleSkip(AchievementItem item)
    {
        _broughtBack = null;
        _settings.ToggleSkip(_shownGame, item.Id);
        Refresh();
    }

    /// <summary>Traz de volta todas as puladas do jogo atual.</summary>
    public void BringAllBack()
    {
        _broughtBack = [.. _settings.SkippedOf(_shownGame)];
        _settings.SetSkipped(_shownGame, []);
        Refresh();
    }

    public void UndoBringAll()
    {
        if (_broughtBack is not { } skipped) return;
        _broughtBack = null;
        _settings.SetSkipped(_shownGame, skipped);
        Refresh();
    }

    HashSet<int>? _cleared; // o que o Limpar tirou, para o Desfazer

    public bool CanClearPins => Pinned.Count > 0;
    public bool CanUndoClear => _cleared != null && _watcher.Game?.Id == _shownGame;

    /// <summary>Desfixa todas as conquistas do jogo atual.</summary>
    public void ClearPins()
    {
        _cleared = _settings.PinsOf(_shownGame);
        _settings.SetPins(_shownGame, []);
        Refresh();
    }

    public void UndoClearPins()
    {
        if (_cleared is not { } pins) return;
        _cleared = null;
        _settings.SetPins(_shownGame, pins);
        Refresh();
    }

    void OnUnlocked(IReadOnlyList<Achievement> achievements)
    {
        _fresh.UnionWith(achievements.Select(a => a.Id));
        Refresh();
        var titles = string.Join(", ", achievements.Select(a => a.Title));
        var text = achievements.All(a => !a.Unlocked) ? "unlockedSoftcore" : achievements.Count == 1 ? "unlockedOne" : "unlockedMany";
        SetBanner(() => Lang.T(text, titles));
        Celebrate?.Invoke();
    }

    void Refresh()
    {
        var game = _watcher.Game;
        if (game != null && game.Id != _shownGame)
        {
            _shownGame = game.Id;
            Comments.Close();
            _items.Clear();
            _fresh.Clear();
            (_cleared, _broughtBack) = (null, null);
            _banner = null;
            _settings.Save();
        }
        if (_watcher.Profile is { } profile) Avatar.SetPath(profile.Picture);
        GameIcon.SetPath(game?.Icon ?? "");

        var pins = game == null ? [] : _settings.PinsOf(game.Id);
        var skipped = game == null ? [] : _settings.SkippedOf(game.Id);
        var all = new List<AchievementItem>();
        foreach (var a in (game?.Achievements.Values.ToList() ?? []).OrderBy(a => a.Order).ThenBy(a => a.Id))
        {
            if (!_items.TryGetValue(a.Id, out var item)) _items[a.Id] = item = new(a.Id, _images);
            item.Update(a, game!.Players, pins.Contains(a.Id), _fresh.Contains(a.Id),
                hunting: _settings.Data.Hunting.GetValueOrDefault(game.Id) == a.Id, canHunt: _huntEnabled, skipped: skipped.Contains(a.Id));
            all.Add(item);
        }
        Locked = all.Where(i => !i.Unlocked).ToList();
        var text = _filter.Trim();
        var shown = all.Where(i => i.Matches(text)).ToList();
        var missable = shown.Where(i => i.Missable).ToList();
        var locked = shown.Where(i => !i.Model.Unlocked && !i.Missable).ToList();
        var unlocked = shown.Where(i => i.Model.Unlocked).OrderByDescending(i => i.Model.EarnedHardcore).ToList();
        var rows = _showUnlocked ? unlocked : locked;
        Sync(Pinned, all.Where(i => i.IsPinned).ToList()); // o filtro não esconde as fixadas
        Sync(Missable, missable);
        Sync(Rows, rows);
        LockedCount = locked.Count;
        UnlockedCount = unlocked.Count;

        MissableHint = game == null || missable.Count > 0 ? ""
            : text != "" ? Lang.T("noMissableMatch")
            : all.Any(i => i.Type == AchievementType.Missable) ? Lang.T("missableDone")
            : Lang.T("noMissable");
        RowsHint = game == null
            ? _settings.Data.GameId != 0 ? "" : Lang.T("pickGame")
            : rows.Count > 0 ? ""
            : game.Achievements.Count == 0 ? Lang.T("noAchievements")
            : text != "" ? Lang.T("noMatch")
            : Lang.T(_showUnlocked ? "noneUnlocked" : "noneLocked");
        Raise(""); // atualiza todas as propriedades calculadas
        Refreshed?.Invoke();
    }

    /// <summary>Ajusta a lista sem recriá-la, para não perder a posição da rolagem.</summary>
    internal static void Sync<T>(ObservableCollection<T> list, List<T> target) where T : class
    {
        var keep = target.ToHashSet();
        for (var i = list.Count - 1; i >= 0; i--)
            if (!keep.Contains(list[i])) list.RemoveAt(i);
        for (var i = 0; i < target.Count; i++)
        {
            if (i < list.Count && list[i] == target[i]) continue;
            var from = list.IndexOf(target[i]);
            if (from >= 0) list.Move(from, i); else list.Insert(i, target[i]);
        }
    }
}
