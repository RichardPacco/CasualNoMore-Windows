namespace CasualNoMore;

/// <summary>
/// A lista Quero jogar do site, com o tempo, a dificuldade e as perdíveis de cada jogo. A lista é uma consulta ao abrir a aba; os números são uma por jogo,
/// guardados no computador: ao abrir, busca só os que faltam, e a pessoa atualiza um jogo ou todos quando quiser.
/// </summary>
public sealed class WantViewModel : IDisposable
{
    /// <summary>Até quantas horas de mastery; 0 = qualquer.</summary>
    public static readonly int[] Limits = [0, 5, 10, 20, 50];
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);
    /// <summary>De quanto em quanto tempo a lista mostra o que chegou: a cada jogo, as linhas não parariam de trocar de lugar.</summary>
    static readonly TimeSpan Redraw = TimeSpan.FromSeconds(5);
    readonly Watcher _watcher;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly Func<bool> _playing;
    readonly Func<DateTime> _now;
    readonly StatsFetcher _fetcher;
    readonly Dictionary<string, LazyImage> _pictures = [];
    readonly HashSet<int> _tried = [];
    DateTime? _listAt;
    DateTime _drawnAt;
    int _turn, _noted;
    bool _open, _halted, _arrived;
    string _find = "", _console = "", _strip = "";
    int _limit;
    bool _noMissable;
    Func<string> _note = () => "";

    /// <param name="playing">Se a pessoa está jogando agora.</param>
    /// <param name="clock">Os testes passam outro relógio.</param>
    public WantViewModel(Watcher watcher, Settings settings, ImageCache images, Func<bool> playing, Func<DateTime>? clock = null)
    {
        (_watcher, _settings, _images, _playing, _now) = (watcher, settings, images, playing, clock ?? (() => DateTime.UtcNow));
        _fetcher = new(() => watcher.Api, settings.Stats, playing, () => watcher.LimitLeft, _now);
        _fetcher.Arrived += () => _arrived = true;
        _fetcher.Ended += Ended;
        watcher.Switched += Forget;
        watcher.Changed += Refresh; // o jogo na tela mudou
    }

    public void Dispose()
    {
        _watcher.Switched -= Forget;
        _watcher.Changed -= Refresh;
        _fetcher.Ended -= Ended;
        _fetcher.Stop();
        _settings.Stats.Save();
    }

    /// <summary>A lista ou o que se vê nela mudou.</summary>
    public event Action? Changed;
    /// <summary>Só o andamento da busca mudou.</summary>
    public event Action? Progressed;

    public WantOptions Options => _settings.Data.Want;
    public int CurrentGame => _settings.Data.GameId;
    public DateTime Now => _now();

    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value) return;
            _open = value;
            if (!value) return;
            // cada visita à aba tenta de novo o que falhou ou foi parado na anterior
            _halted = false;
            _tried.Clear();
            Refresh();
            _ = LoadAsync();
        }
    }

    // ---------- a lista ----------

    /// <summary>null enquanto não chega.</summary>
    public IReadOnlyList<WantedGame>? Games { get; private set; }
    public ApiException? Error { get; private set; }
    /// <summary>É de outra pessoa, e o site só a mostra se os dois se seguirem. Se a chave fosse mesmo inválida, o app já teria voltado à tela de entrada.</summary>
    public bool IsPrivate => Error?.Kind == ApiErrorKind.Auth;
    public bool IsLoading { get; private set; }

    /// <summary>Todos, menos os que as opções escondem.</summary>
    public IReadOnlyList<WantEntry> Available { get; private set; } = [];
    /// <summary>Os que passam pelos filtros, na ordem escolhida.</summary>
    public IReadOnlyList<WantEntry> Shown { get; private set; } = [];
    /// <summary>Os consoles da lista, com quantos jogos cada um tem.</summary>
    public IReadOnlyList<(string Name, int Count)> Consoles { get; private set; } = [];

    /// <summary>Muda quando a pessoa pede outra ordem ou outro filtro: a lista volta ao começo.</summary>
    public int Turn { get; private set; }

    public string Find { get => _find; set => Filter(ref _find, value); }
    /// <summary>Uma das <see cref="Limits"/>.</summary>
    public int Limit { get => _limit; set => Filter(ref _limit, value); }
    /// <summary>Vazio = todos.</summary>
    public string Console { get => _console; set => Filter(ref _console, value); }
    /// <summary>Só os que não têm perdíveis. Os que ainda não têm os números ficam de fora: não dá para saber.</summary>
    public bool NoMissable { get => _noMissable; set => Filter(ref _noMissable, value); }
    public bool IsFiltered => _find.Trim() != "" || _limit != 0 || _console != "" || _noMissable;

    void Filter<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Turn++;
        Refresh();
    }

    public void ClearFilters()
    {
        (_find, _limit, _console, _noMissable) = ("", 0, "", false);
        Turn++;
        Refresh();
    }

    /// <summary>A mesma ordem de novo inverte.</summary>
    public void SortBy(string order)
    {
        (Options.Down, Options.Order) = (Options.Order == order ? !Options.Down : WantOrder.StartsDown(order), order);
        Turn++;
        Save();
    }

    /// <summary>Uma opção mudou.</summary>
    public void Save()
    {
        _settings.Save();
        Refresh();
        FetchMissing();
    }

    void Refresh()
    {
        if (!_open) return; // ao abrir, refaz tudo
        (_drawnAt, _arrived) = (_now(), false);
        Available = (Games ?? []).Where(g => (Options.Hacks || !g.IsHack) && (Options.Subsets || !g.IsSubset) && (Options.Empty || g.Achievements > 0))
            .Select(g => new WantEntry(g, _settings.Stats.Of(g.Id))).ToList();
        Consoles = Available.GroupBy(e => e.Game.ShortConsole).Select(g => (g.Key, g.Count())).OrderBy(c => c.Key, StringComparer.Create(Lang.Culture, true)).ToList();
        if (_console != "" && Games != null && Consoles.All(c => c.Name != _console)) _console = ""; // a lista mudou, e não há mais nenhum dele
        var text = _find.Trim();
        Shown = WantOrder.Sort(Available.Where(e => (_console == "" || e.Game.ShortConsole == _console)
            && (_limit == 0 || e.Stats?.Mastery is { } seconds && seconds <= _limit * 3600)
            && (!_noMissable || e.Stats?.Missable == 0)
            && Lang.Culture.CompareInfo.IndexOf(e.Game.Title, text, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0), Options.Order, Options.Down);
        Changed?.Invoke();
    }

    /// <summary>A mesma imagem para o mesmo endereço: refazer a tela não a faz piscar.</summary>
    public LazyImage Picture(string path)
    {
        if (_pictures.TryGetValue(path, out var image)) return image;
        _pictures[path] = image = new(_images);
        image.SetPath(path);
        return image;
    }

    void Forget()
    {
        _turn++;
        (Games, Error, _listAt, IsLoading, _halted) = (null, null, null, false, false);
        _tried.Clear();
        _fetcher.Forget();
        ClearFilters();
        if (_open) _ = LoadAsync();
    }

    /// <summary>Busca a lista, se não veio ou ficou velha. Force: a pessoa pediu para atualizar.</summary>
    public async Task LoadAsync(bool force = false)
    {
        if (IsLoading) return;
        if (!force && Games != null && _listAt is { } at && Now - at < Fresh) { FetchMissing(); return; }
        var turn = _turn;
        (IsLoading, Error) = (true, null);
        Refresh();
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            var games = await _watcher.Api.WantToPlayAsync();
            if (turn != _turn) return;
            (Games, _listAt) = (games.DistinctBy(g => g.Id).ToList(), Now);
        }
        catch (ApiException e)
        {
            if (turn != _turn) return;
            Error = e;
            if (IsPrivate) Games = null;
        }
        finally { if (turn == _turn) IsLoading = false; }
        Refresh();
        FetchMissing();
    }

    // ---------- os números de cada jogo ----------

    public StatsFetcher Fetcher => _fetcher;
    IEnumerable<WantEntry> WithSet => Available.Where(e => e.Game.Achievements > 0);
    /// <summary>De quantos jogos já há números, entre os que têm conquistas.</summary>
    public (int Have, int Total) Known => (WithSet.Count(e => e.Stats != null), WithSet.Count());
    /// <summary>Quando chegaram os números mais antigos da lista.</summary>
    public DateTime? Oldest => WithSet.Min(e => e.Stats?.At);

    void FetchMissing() => FetchMissing(false);

    /// <param name="asked">A pessoa pediu: vale mesmo com a busca automática desligada e para os que já falharam.</param>
    public void FetchMissing(bool asked)
    {
        if (!_open || _fetcher.IsRunning || !asked && (!Options.Auto || _halted)) return;
        var missing = WithSet.Where(e => e.Stats == null && (asked || !_tried.Contains(e.Game.Id))).Select(e => e.Game.Id).ToList();
        if (missing.Count == 0) return;
        _tried.UnionWith(missing);
        _fetcher.Start(missing);
        Tick();
    }

    /// <summary>Todos de novo. Pedido durante o jogo, não espera ele acabar.</summary>
    public void UpdateAll()
    {
        if (_fetcher.IsRunning) return;
        (_halted, _hashesFailed) = (false, 0);
        _fetcher.Start(WithSet.Select(e => e.Game.Id), _playing());
        _settings.Hashes.Outdate(WithSet.Select(e => e.Game.Id));
        Tick();
    }

    public void Continue() { _halted = false; _fetcher.Resume(); Tick(); }
    public void Insist() { _fetcher.Insist(); Tick(); }
    public void Stop() { _halted = true; _fetcher.Stop(); }

    void Ended()
    {
        if (_fetcher.Error != null) _halted = true;
        Refresh();
        FetchMissing(); // um jogo entrou na lista no meio da busca
        Progress();
    }

    /// <summary>Chamado várias vezes por segundo. A busca continua com a aba fechada.</summary>
    public void Tick()
    {
        _fetcher.Tick();
        if (!_open) return;
        if (_arrived && Now - _drawnAt >= Redraw) Refresh();
        if (WantsHashes(_card) && _hashesOf == 0 && Updating != _card && _hashesFailed != _card && Now - _cardAt >= Settle) _ = AskHashesAsync(_card);
        Progress();
    }

    void Progress()
    {
        var strip = $"{_fetcher.IsRunning} {_fetcher.Done} {_fetcher.Total} {_fetcher.IsHeld} {Math.Ceiling(_fetcher.Wait.TotalSeconds)} {_fetcher.Error?.Kind}";
        if (strip == _strip) return;
        _strip = strip;
        Progressed?.Invoke();
    }

    /// <summary>O jogo que está sendo atualizado a pedido, ou 0.</summary>
    public int Updating { get; private set; }

    /// <summary>O que dizer da última atualização deste jogo, ou vazio.</summary>
    public string NoteOf(int game) => _noted == game ? _note() : "";

    /// <summary>Atualiza os números de um jogo só, sem esperar a busca dos outros.</summary>
    public async Task UpdateAsync(int game)
    {
        if (Updating != 0) return;
        (Updating, _noted, _note) = (game, game, () => Lang.T("refreshing"));
        Refresh();
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            await _fetcher.AskAsync(game);
            _settings.Stats.Save();
            _settings.Hashes.Outdate([game]);
            if (Options.Hashes)
            {
                _settings.Hashes.Put(game, await _watcher.Api.HashesAsync(game));
                if (_hashesFailed == game) _hashesFailed = 0;
            }
            _note = () => Lang.T("wantUpdated");
        }
        catch (ApiException e) { _note = () => e.Message; }
        finally { Updating = 0; }
        Refresh();
    }

    // ---------- os hashes, na ficha ----------

    /// <summary>A ficha só os busca depois de parar num jogo: quem passa por vários com as setas ou digita na busca não gasta uma consulta em cada um.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);
    int _card, _hashesOf, _hashesFailed;
    bool _cardChosen;
    DateTime _cardAt;
    ApiException? _hashesError;

    /// <summary>A ficha mostra este jogo.</summary>
    /// <param name="chosen">A pessoa o escolheu. Senão, é só o primeiro da lista, que pode mudar a cada resposta enquanto a busca dos números anda.</param>
    public void Show(int game, bool chosen)
    {
        if (game != _card) (_card, _cardAt) = (game, Now);
        _cardChosen = chosen;
    }

    public IReadOnlyList<GameHash>? HashesOf(int game) => _settings.Hashes.Of(game);
    /// <summary>Por que não vieram, se não vieram.</summary>
    public ApiException? HashesErrorOf(int game) => _hashesFailed == game && HashesOf(game) == null ? _hashesError : null;
    /// <summary>Serão buscados sem a pessoa fazer mais nada. Um jogo que ainda não tem set não tem o que aceitar, e a resposta guardada ficaria velha quando o set saísse.</summary>
    public bool WantsHashes(int game) => Options.Hashes && game != 0 && game == _card && (_cardChosen || !_fetcher.IsRunning) && _settings.Hashes.Needs(game) && WithSet.Any(e => e.Game.Id == game);

    public async Task AskHashesAsync(int game)
    {
        if (_hashesOf != 0) return;
        (_hashesOf, _hashesFailed, _hashesError) = (game, 0, null);
        Refresh();
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            _settings.Hashes.Put(game, await _watcher.Api.HashesAsync(game));
        }
        catch (ApiException e) { (_hashesFailed, _hashesError) = (game, e); }
        finally { _hashesOf = 0; }
        Refresh();
    }

    // ---------- como se escreve ----------

    /// <summary>Uma casa decimal até 10, sem ",0".</summary>
    static string Short(double value) => value.ToString(value < 10 ? "0.#" : "N0", Lang.Culture);

    /// <summary>"~5,5 h" ou, com menos de uma hora, "~40 min".</summary>
    public static string Hours(int seconds) => Math.Round(seconds / 60.0) is var minutes && minutes < 60 ? $"~{Math.Max(1, minutes)} min" : $"~{Short(seconds / 3600.0)} h";

    /// <summary>O valor de uma das <see cref="WantOrder"/>, ou null se o site não o tem ou ele ainda não chegou.</summary>
    public static string? Text(WantEntry e, string column)
    {
        string? Number(int? n) => n?.ToString("N0", Lang.Culture);
        return column switch
        {
            WantOrder.Mastery => e.Stats?.Mastery is { } mastery ? Hours(mastery) : null,
            WantOrder.Beat => e.Stats?.Beat is { } beat ? Hours(beat) : null,
            WantOrder.Points => Number(e.Game.Points),
            WantOrder.Rate => e.Rate is { } rate ? Short(rate) : null,
            WantOrder.Retro => Number(e.Stats?.RetroPoints),
            WantOrder.Missable => e.Stats?.Missable is { } missable ? missable == 0 ? Lang.T("wantNone") : Number(missable) : null,
            WantOrder.Rarest => e.Stats?.Rarest is { } percent ? AchievementItem.Format(percent) : null,
            WantOrder.Players => Number(e.Stats?.Players),
            WantOrder.Achievements => Number(e.Game.Achievements),
            WantOrder.Ratio => e.Ratio is { } ratio ? ratio.ToString("0.00", Lang.Culture) + "x" : null,
            WantOrder.Console => e.Game.ShortConsole,
            _ => e.Game.Name,
        };
    }
}
