namespace CasualNoMore;

/// <summary>O que a tela Jogando mostra no lugar principal.</summary>
public enum PlayState { NoGame, Loading, Empty, Mastered, Focus, Over }

/// <summary>
/// A tela Jogando, para ver de longe: uma conquista em foco, as que vêm depois, a sessão e o aviso de uma perdível por perto.
/// A pessoa está com o controle na mão: a em foco é sempre a primeira da ordem, e o único gesto é pular.
/// </summary>
public sealed class PlayViewModel : IDisposable
{
    /// <summary>Uma linha da fila.</summary>
    public sealed record Row(AchievementItem Item, string Note, bool Missable);

    /// <summary>Uma conquista que acabou de sair, ou o set completo.</summary>
    public sealed record Moment(string Heading, string Title, string Text, string Points, string Rarity, RarityTier Tier, LazyImage? Badge, string Turn);

    /// <summary>Quem pula várias seguidas não gasta uma consulta em cada: espera um pouco antes de pedir os comentários.</summary>
    internal static TimeSpan CommentsPause = TimeSpan.FromMilliseconds(700);
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly Settings _settings;
    readonly ImageCache _images;
    PlayClock _clock;
    readonly Func<DateTime>? _now;
    readonly Dictionary<int, PlaySession> _sessions = [];
    readonly HashSet<int> _snoozed = []; // "Agora não" vale até fechar o app
    readonly Dictionary<int, List<Comment>> _comments = []; // ficam na memória até fechar o app
    readonly Dictionary<int, DateTime> _failed = [];
    readonly HashSet<int> _asking = [];
    Dictionary<int, TypicalTime> _times = [];
    Game? _game;
    string? _presence;
    DateTime? _presenceAt, _grewAt, _retryAt;
    int _timesOf;
    bool _ready; // já se sabe se o site tem o tempo típico deste jogo
    bool _playing, _returned, _open;
    string _shown = "";

    /// <summary>A do jogo que está na tela. Cada um tem a sua: olhar outro jogo não mistura as contas nem perde a de antes.</summary>
    public PlaySession Session => _sessions.TryGetValue(_settings.Data.GameId, out var session) ? session : _sessions[_settings.Data.GameId] = new(_now);
    PlayOptions Options => _settings.Data.Play;

    /// <summary>Algo que a tela mostra mudou.</summary>
    public event Action? Changed;
    /// <summary>A pessoa começou a jogar.</summary>
    public event Action? Started;
    /// <summary>Conquistas para comemorar, na ordem.</summary>
    public event Action<IReadOnlyList<Moment>>? Unlocked;

    /// <param name="clock">Os testes passam outro relógio.</param>
    public PlayViewModel(Watcher watcher, MainViewModel model, Settings settings, ImageCache images, Func<DateTime>? clock = null)
    {
        (_watcher, _model, _settings, _images) = (watcher, model, settings, images);
        (_now, _clock, _open) = (clock, new(clock), settings.Data.Play.Open);
        Art = new(images);
        watcher.Switched += Forget;
        watcher.Changed += Look;
        watcher.Unlocked += OnUnlocked;
        watcher.Mastered += OnMastered;
        model.Refreshed += Refresh;
        Look();
    }

    public void Dispose()
    {
        _watcher.Switched -= Forget;
        _watcher.Changed -= Look;
        _watcher.Unlocked -= OnUnlocked;
        _watcher.Mastered -= OnMastered;
        _model.Refreshed -= Refresh;
    }

    /// <summary>Trocou de usuário: a sessão, o tempo de jogo e os avisos eram do anterior. Os tempos típicos e os comentários valem para todos.</summary>
    void Forget()
    {
        _sessions.Clear();
        _snoozed.Clear();
        _undo.Clear();
        _clock = new(_now);
        (_game, _presence, _presenceAt, _grewAt, _playing, _returned) = (null, null, null, null, false, false);
    }

    /// <summary>A tela está aberta. Com a pessoa na Lista, não se consulta o que só aparece aqui.</summary>
    public bool IsOpen
    {
        get => _open;
        set { if (_open != value) { _open = value; Refresh(); } }
    }

    // ---------- o que aparece ----------

    public PlayState State { get; private set; }
    public LazyImage Art { get; }
    /// <summary>As que faltam, sem as puladas, na ordem escolhida. A em foco é a primeira, a não ser que haja um aviso.</summary>
    public IReadOnlyList<AchievementItem> Waiting { get; private set; } = [];
    public AchievementItem? Focus { get; private set; }
    /// <summary>A pessoa a quis na frente: fixou ou disse que vai tentar. Senão, é só a próxima da ordem.</summary>
    public bool IsChosen { get; private set; }
    /// <summary>A em foco é uma perdível que está perto de passar.</summary>
    public bool IsWarning { get; private set; }
    /// <summary>Zero se a pessoa desligou o tempo de jogo.</summary>
    public TimeSpan Played => Options.PlayTime ? _clock.Played : TimeSpan.Zero;
    public Game? Game => _watcher.Game;
    Dictionary<int, TypicalTime> Times => Options.Typical ? _times : [];
    public bool HasTimes => Times.Count > 0;

    public TypicalTime? TimeOf(AchievementItem item) => Times.GetValueOrDefault(item.Id);

    /// <summary>As próximas; com o aviso de perdível, só as outras perdíveis.</summary>
    public IEnumerable<Row> Queue => Waiting.Where(i => i != Focus && (!IsWarning || i.Missable)).Select(i => new Row(i, Note(i), i.Missable));

    /// <summary>Os comentários mais novos da conquista em foco, ou null enquanto não chegam.</summary>
    public IReadOnlyList<Comment>? Comments => Focus is { } focus ? _comments.GetValueOrDefault(focus.Id) : null;
    /// <summary>O site não respondeu: tenta de novo sozinho daqui a pouco.</summary>
    public bool CommentsFailed => Focus is { } focus && _failed.ContainsKey(focus.Id);

    string Note(AchievementItem item)
    {
        var text = TimeOf(item) is not { } time ? Lang.T("unlockRate", item.Rarity)
            : Lang.T(time.Seconds >= Played.TotalSeconds * 0.9 ? "around" : "usually", Span(TimeSpan.FromSeconds(time.Seconds)));
        return item.Missable ? $"{Lang.T("missable")}, {text}" : text;
    }

    /// <summary>"6 h 40", "9 h" ou "25 min".</summary>
    public static string Span(TimeSpan time)
    {
        var minutes = (int)Math.Floor(time.TotalMinutes);
        return minutes < 60 ? Lang.T("spanMinutes", minutes) : minutes % 60 == 0 ? Lang.T("spanHours", minutes / 60) : Lang.T("span", minutes / 60, minutes % 60);
    }

    void Refresh()
    {
        var game = Game;
        if (_open && Options.Typical && game != null && _timesOf != game.Id) _ = LoadTimesAsync(game.Id);
        var skipped = game == null ? [] : SkippedOf(game.Id);
        var trying = game == null ? 0 : Options.Trying.GetValueOrDefault(game.Id);
        Waiting = PlayOrder.Sort(_model.Locked.Where(i => !skipped.Contains(i.Id)), Options.Order, Times, Played).OrderBy(i => i.Id == trying ? 0 : 1).ToList();
        var near = !Options.Warn || !Options.PlayTime || !Session.IsPlaying ? null : Waiting.Where(i => i.Missable && i.Id != trying && !_snoozed.Contains(i.Id) && TimeOf(i) is { } t && PlayOrder.IsNear(t, Played))
            .MinBy(i => TimeOf(i)!.Seconds);
        Focus = near ?? Waiting.FirstOrDefault();
        (IsWarning, IsChosen) = (near != null, near == null && Focus != null && (Focus.Id == trying || Focus.IsPinned));
        // sem esperar, a conquista em foco trocaria sozinha um instante depois de abrir
        State = game == null ? (_settings.Data.GameId == 0 ? PlayState.NoGame : PlayState.Loading)
            : !_ready && Options.Typical && Options.Order == PlayOrder.ByTime ? PlayState.Loading
            : Session.IsOver && !_returned ? PlayState.Over
            : game.Mastered ? PlayState.Mastered : Focus == null ? PlayState.Empty : PlayState.Focus;
        Art.SetPath(Options.Art ? game?.Art ?? "" : "");
        Changed?.Invoke();
    }

    /// <summary>As opções mudaram.</summary>
    public void Save()
    {
        _settings.Save();
        Refresh();
    }

    // ---------- o aviso de perdível ----------

    /// <summary>Vou tentar agora: o aviso sai, e ela fica na frente até sair ou ser pulada.</summary>
    public void Accept()
    {
        if (Game is not { } game || Focus is not { } focus) return;
        Options.Trying[game.Id] = focus.Id;
        Save();
    }

    /// <summary>Agora não: ela volta ao seu lugar na fila, e o aviso só reaparece na próxima vez que o app abrir.</summary>
    public void Snooze()
    {
        if (Focus is not { } focus) return;
        _snoozed.Add(focus.Id);
        Refresh();
    }

    // ---------- pular ----------

    static readonly TimeSpan UndoTime = TimeSpan.FromSeconds(20);
    readonly Stack<(int Game, List<int> Skipped)> _undo = [];
    DateTime? _undoAt;

    IReadOnlyList<int> SkippedOf(int game) => Options.Skipped.GetValueOrDefault(game) ?? [];
    public int SkippedCount => Game is { } game ? SkippedOf(game.Id).Count(id => _model.Find(id) is { Unlocked: false }) : 0;
    /// <summary>Logo depois de pular ou de trazer de volta, dá para desfazer, uma vez por passo.</summary>
    public bool CanUndo => _undoAt is { } at && Session.Now - at < UndoTime && _undo.TryPeek(out var last) && last.Game == Game?.Id;

    /// <summary>Tira a que está em foco e passa para a seguinte. Fica salvo.</summary>
    public void Skip()
    {
        if (Game is not { } game || Focus is not { } focus) return;
        Remember(game.Id);
        if (Options.Trying.GetValueOrDefault(game.Id) == focus.Id) Options.Trying.Remove(game.Id);
        if (IsWarning) _snoozed.Add(focus.Id); // já respondeu ao aviso: se ela voltar, ele não reabre na mesma hora
        Put(game.Id, [.. SkippedOf(game.Id), focus.Id]);
    }

    /// <summary>Traz de volta todas as puladas do jogo, de uma vez.</summary>
    public void BringAllBack()
    {
        if (Game is not { } game) return;
        Remember(game.Id);
        Put(game.Id, []);
    }

    void Remember(int game)
    {
        if (!CanUndo) _undo.Clear(); // o que ficou para trás não volta num Desfazer de agora
        _undo.Push((game, [.. SkippedOf(game)]));
    }

    public void Undo()
    {
        if (CanUndo && _undo.Pop() is var (game, before)) Put(game, before);
    }

    void Put(int game, List<int> skipped)
    {
        if (skipped.Count == 0) Options.Skipped.Remove(game); else Options.Skipped[game] = skipped;
        _undoAt = Session.Now;
        Save();
    }

    // ---------- a sessão ----------

    /// <summary>A pessoa quer ver a conquista, mesmo parada.</summary>
    public void Return()
    {
        _returned = true;
        Refresh();
    }

    /// <summary>Chegou algo do site: vê se dá sinal de que a pessoa está jogando.</summary>
    void Look()
    {
        var (game, profile) = (Game, _watcher.Profile);
        if (profile != null)
        {
            if (_presence != null && _presence != profile.RichPresence) _presenceAt = Session.Now;
            _presence = profile.RichPresence;
        }
        var switched = game != null && game.Id != _game?.Id;
        if (game != null && game != _game)
        {
            if (game.Id == _game?.Id && game.Played > _game.Played) _grewAt = Session.Now;
            if (switched) _grewAt = null; // era do jogo de antes
            _clock.Set(game.Id, game.Played);
            _game = game;
        }
        // só conta a atividade no jogo que está na tela
        if (profile != null && profile.LastGameId == _settings.Data.GameId)
            foreach (var at in new[] { profile.Seen, _presenceAt, _grewAt }) if (at is { } signal) Session.Signal(signal);
        if (switched) _returned = Session.IsOver; // trocou de jogo: quer ver as conquistas, não a sessão que já acabou
        Follow();
        Refresh();
    }

    void Follow()
    {
        if (Session.IsPlaying == _playing) return;
        _playing = !_playing;
        if (!_playing) return;
        _returned = false;
        Started?.Invoke();
    }

    /// <summary>Chamado pela janela algumas vezes por segundo.</summary>
    public void Tick()
    {
        _clock.Tick(Session.IsPlaying);
        Follow();
        if (_retryAt is { } at && Session.Now > at && _open && Options.Typical && Game is { } game) _ = LoadTimesAsync(game.Id);
        var now = $"{(int)Played.TotalMinutes} {(int)Session.Length.TotalMinutes} {_playing} {(Session.IsOver ? (int)Session.Idle.TotalMinutes : 0)} {CanUndo} {CanAsk}";
        if (now == _shown) return;
        _shown = now;
        Refresh();
    }

    // ---------- o que se busca a mais ----------

    /// <summary>O tempo típico de cada conquista: uma consulta por jogo, guardada por uma semana. Sem ele, a fila segue a ordem do site.</summary>
    async Task LoadTimesAsync(int game)
    {
        _ready = _timesOf == game; // tentando de novo: continua com o que já mostrava
        (_timesOf, _retryAt) = (game, null);
        if (!_ready) _times = [];
        try
        {
            var times = await _settings.CachedAsync($"times_{game}", () => _watcher.Api.TypicalTimesAsync(game));
            if (_timesOf != game) return; // já trocou de jogo
            _times = times.GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First());
        }
        catch (ApiException) when (_timesOf == game) { _retryAt = Session.Now + TimeSpan.FromMinutes(5); }
        catch (ApiException) { return; }
        _ready = true;
        Refresh();
    }

    /// <summary>Falta buscar os comentários da conquista em foco.</summary>
    bool CanAsk => Focus is { } focus && !_comments.ContainsKey(focus.Id) && !(_failed.TryGetValue(focus.Id, out var at) && Session.Now - at < TimeSpan.FromMinutes(1));

    /// <summary>Chamado pela tela quando a área de comentários está à vista: uma consulta por conquista.</summary>
    public void LoadComments()
    {
        if (Options.Comments && CanAsk && _asking.Add(Focus!.Id)) _ = LoadCommentsAsync(Focus.Id);
    }

    async Task LoadCommentsAsync(int id)
    {
        try
        {
            await Task.Delay(CommentsPause);
            if (Focus?.Id != id) return;
            // se o site pediu para esperar, não insiste
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            _comments[id] = (await _watcher.Api.LatestCommentsAsync(id)).Where(c => !c.IsAutomatic && c.Text != "").ToList();
            _failed.Remove(id);
        }
        catch (ApiException) { _failed[id] = Session.Now; }
        finally { _asking.Remove(id); }
        if (Focus?.Id == id) Refresh();
    }

    // ---------- comemorar ----------

    void OnUnlocked(IReadOnlyList<Achievement> unlocked)
    {
        Session.Add(unlocked);
        if (Game is { } game && Options.Trying.TryGetValue(game.Id, out var trying) && unlocked.Any(a => a.Id == trying && a.Unlocked)) Options.Trying.Remove(game.Id);
        Follow();
        Refresh();
        Unlocked?.Invoke(unlocked.Select((a, i) =>
        {
            var percent = AchievementItem.Share(Math.Max(a.NumAwarded, a.NumAwardedHardcore), Game?.Players ?? 0);
            var badge = new LazyImage(_images);
            badge.SetPath($"/Badge/{a.Badge}.png");
            return new Moment(Lang.T(a.Unlocked ? "momentUnlocked" : "momentSoftcore"), a.Title, a.Description, a.Unlocked ? Lang.T("pointsWon", a.Points) : "",
                Lang.T("unlockRate", AchievementItem.Format(percent)), AchievementItem.TierOf(percent), badge, unlocked.Count == 1 ? "" : Lang.T("momentTurn", i + 1, unlocked.Count));
        }).ToList());
    }

    void OnMastered(Mastery m) => Unlocked?.Invoke([new(Lang.T("masteryHeading"), Lang.T("masteryAll"), MasteryText(m), "", "", RarityTier.Legendary, null, "")]);

    public static string MasteryText(Mastery m) => Lang.T(m.Total == 1 ? "masterySummaryOne" : "masterySummary", m.Total, m.DaysText.ToLower(Lang.Culture))
        + (m.Percent > 0 ? " " + Lang.T("masteryRarest", m.Rarest.Title, AchievementItem.Format(m.Percent)) : "");
}
