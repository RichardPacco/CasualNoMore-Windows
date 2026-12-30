namespace CasualNoMore;

/// <param name="Id">Vazio = o usuário acompanhado.</param>
/// <param name="Points">A <see cref="Followed.Sign"/>, ou null se não se sabe.</param>
public sealed record FeedPerson(string Id, string Name, string? Points)
{
    public bool IsMe => Id == "";
}

/// <summary>
/// O Mural: as conquistas do usuário acompanhado e de quem a conta da chave segue. A lista de quem ela segue é uma consulta e diz os pontos de cada um: só
/// quem teve os pontos mudados é consultado de novo, uma pessoa por segundo. Fechado, não consulta nada.
/// </summary>
public sealed class FeedViewModel : IDisposable
{
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(2);
    /// <summary>De quanto em quanto tempo o mural aberto se atualiza.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(5);
    /// <summary>Erros seguidos que encerram a busca: o site está com problemas.</summary>
    const int MaxFailures = 5;
    /// <summary>Quantas vezes seguidas o site pode pedir para esperar.</summary>
    const int MaxWaits = 4;
    /// <summary>Ao descer, quantos períodos seguidos sem nada antes de perguntar se continua.</summary>
    const int MaxEmpty = 3;
    readonly Watcher _watcher;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly Func<DateTime> _now;
    readonly FeedStore _store;
    readonly Dictionary<string, LazyImage> _pictures = [];
    List<Followed>? _list;
    List<FeedRequest> _queue = [];
    DateTime? _listAt;
    DateTime _next, _again;
    int _turn, _run, _failures, _waits, _empty, _found;
    bool _open, _asking, _limited;
    string _strip = "";

    /// <param name="clock">Os testes passam outro relógio.</param>
    public FeedViewModel(Watcher watcher, Settings settings, ImageCache images, Func<DateTime>? clock = null)
    {
        (_watcher, _settings, _images, _now, _store) = (watcher, settings, images, clock ?? (() => DateTime.UtcNow), new(settings));
        watcher.Switched += Forget;
    }

    public void Dispose()
    {
        _watcher.Switched -= Forget;
        Stop();
        _store.Save(Now);
    }

    /// <summary>O mural ou quem aparece nele mudou.</summary>
    public event Action? Changed;
    /// <summary>Só o andamento da busca mudou.</summary>
    public event Action? Progressed;

    public FeedOptions Options => _settings.Data.Feed;
    public int CurrentGame => _settings.Data.GameId;
    public DateTime Now => _now();

    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value) return;
            _open = value;
            if (value) { Refresh(); _ = LoadAsync(); }
            else { Stop(); _store.Save(Now); }
        }
    }

    // ---------- quem aparece ----------

    /// <summary>null enquanto a lista de quem a pessoa segue não chega.</summary>
    public IReadOnlyList<Followed>? Following => _list;
    /// <summary>Por que a lista não veio.</summary>
    public ApiException? Error { get; private set; }
    public bool IsLoading { get; private set; }
    /// <summary>Quando o mural ficou em dia pela última vez.</summary>
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>O usuário acompanhado primeiro, e os outros pelo nome.</summary>
    public IReadOnlyList<FeedPerson> People { get; private set; } = [];
    public IReadOnlyList<FeedPerson> Shown { get; private set; } = [];
    public FeedPerson? Find(string id) => People.FirstOrDefault(p => p.Id == id);
    public bool IsHidden(FeedPerson person) => Options.Hidden.Contains(person.Id);
    /// <summary>Quantas conquistas desta pessoa estão no mural.</summary>
    public int CountOf(FeedPerson person) => _counts.GetValueOrDefault(person.Id);
    Dictionary<string, int> _counts = [];

    /// <summary>Esconde ou mostra. Quem está escondido não gasta consulta, e o que já veio não se perde.</summary>
    public void Show(IEnumerable<FeedPerson> people, bool on)
    {
        foreach (var person in people) if (on) Options.Hidden.Remove(person.Id); else Options.Hidden.Add(person.Id);
        Save();
        if (_open && !IsLoading) CatchUp();
    }

    /// <summary>Uma opção mudou.</summary>
    public void Save()
    {
        _settings.Save();
        Refresh();
    }

    // ---------- o mural ----------

    public IReadOnlyList<FeedLine> Lines { get; private set; } = [];
    /// <summary>Desde quando ele está completo.</summary>
    public DateTime? Since => FeedPlan.Floor(_store.Spans, Ids);
    public bool IsOver => FeedPlan.IsOver(_store.Spans, Ids);
    IEnumerable<string> Ids => Shown.Select(p => p.Id);

    void Refresh()
    {
        if (!_open) return; // ao abrir, refaz tudo
        var name = _watcher.Profile?.User ?? _watcher.Api.Username;
        var others = (_list ?? []).Select(f => new FeedPerson(f.Id, f.User, Followed.Sign(f.Points, f.Softcore))).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase);
        // quem segue o usuário acompanhado já o tem na lista
        People = (_list ?? []).Any(f => f.User.Equals(name, StringComparison.OrdinalIgnoreCase)) ? others.ToList()
            : [new("", name, _watcher.Profile is { } p ? Followed.Sign(p.Points, p.SoftcorePoints) : null), .. others];
        Shown = People.Where(p => !IsHidden(p)).ToList();
        var (ids, since) = (Ids.ToHashSet(), Since);
        // sem a lista não há nomes para mostrar
        var unlocks = _list == null ? [] : _store.Unlocks.Where(u => ids.Contains(u.Person) && u.At >= since && (Options.Softcore || u.Hardcore)).ToList();
        _counts = unlocks.GroupBy(u => u.Person).ToDictionary(g => g.Key, g => g.Count());
        Lines = FeedPlan.Lines(unlocks);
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

    /// <summary>O usuário acompanhado é outro. Quem a conta da chave segue continua igual.</summary>
    void Forget()
    {
        _turn++;
        Stop();
        (IsLoading, Error, _listAt) = (false, null, null);
        _store.KeepOnly(_store.Spans.Keys.Where(p => p != "").ToHashSet());
        Options.Hidden.Remove("");
        if (!_open) return;
        Refresh();
        _ = LoadAsync();
    }

    /// <summary>A pessoa pediu para atualizar.</summary>
    public Task RefreshAsync() => LoadAsync(true, true);
    /// <summary>Buscando o que há de novo.</summary>
    public bool IsRefreshing => IsLoading || IsRunning && !IsOlder;

    /// <summary>Busca a lista, se não veio ou ficou velha, e depois quem mudou.</summary>
    /// <param name="force">A lista de novo, mesmo recente.</param>
    /// <param name="asked">A pessoa pediu: o usuário acompanhado entra sempre, porque os pontos que o app tem dele podem ser de um minuto atrás.</param>
    public async Task LoadAsync(bool force = false, bool asked = false)
    {
        if (IsLoading) return;
        _again = Now + Every;
        if (force || _list == null || _listAt is not { } at || Now - at >= Fresh)
        {
            var turn = _turn;
            (IsLoading, Error) = (true, null);
            Refresh();
            try
            {
                if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
                var list = await _watcher.Api.FollowingAsync();
                if (turn != _turn) return;
                (_list, _listAt) = (list.Where(f => f.Id != "" && f.User != "").DistinctBy(f => f.Id).ToList(), Now);
                Prune();
            }
            catch (ApiException e)
            {
                if (turn != _turn) return;
                Error = e;
            }
            finally { if (turn == _turn) IsLoading = false; }
            Refresh();
        }
        if (_open && Error == null) CatchUp(true, asked);
        Progress();
    }

    void Prune()
    {
        var known = _list!.Select(f => f.Id).Append("").ToHashSet();
        _store.KeepOnly(known);
        if (Options.Hidden.RemoveWhere(id => !known.Contains(id)) > 0) _settings.Save();
    }

    // ---------- a busca ----------

    public bool IsRunning { get; private set; }
    /// <summary>Buscando o que veio antes, e não o que há de novo.</summary>
    public bool IsOlder { get; private set; }
    /// <summary>Por que a última busca parou antes do fim.</summary>
    public ApiException? Stopped { get; private set; }
    public int Done { get; private set; }
    public int Total => _queue.Count;
    /// <summary>Quem não deu para consultar, com os outros funcionando.</summary>
    public IReadOnlyList<string> Skipped => _skipped;
    readonly List<string> _skipped = [];
    /// <summary>Quanto falta da espera que o site pediu.</summary>
    public TimeSpan Wait
    {
        get
        {
            if (!IsRunning) return TimeSpan.Zero;
            var (mine, site) = (_limited ? _next - Now : TimeSpan.Zero, _watcher.LimitLeft);
            return mine > site ? mine : site;
        }
    }

    /// <summary>Quem mudou desde a última busca. Com uma em andamento, entra no fim da fila.</summary>
    /// <param name="visit">Ao abrir ou atualizar, consulta também quem não se sabe se mudou.</param>
    void CatchUp(bool visit = false, bool asked = false)
    {
        if (_list == null) return;
        var plan = FeedPlan.Refresh(_store.Spans, Shown.Select(p => (p.Id, p.Points ?? (visit ? null : _store.Spans.GetValueOrDefault(p.Id)?.Points))).ToList(), Now, asked ? "" : null);
        if (IsRunning)
        {
            var waiting = _queue.Skip(Done).Select(q => q.Person).ToHashSet();
            _queue.AddRange(plan.Where(q => !waiting.Contains(q.Person)));
        }
        else if (plan.Count > 0) Begin(plan, false);
        else (UpdatedAt, Stopped) = (Now, null);
        Progress();
    }

    /// <summary>Mais um período para trás.</summary>
    public void LoadOlder()
    {
        if (!_open || IsRunning || IsLoading || _list == null) return;
        _empty = 0;
        Begin(FeedPlan.Older(_store.Spans, Ids), true);
        Tick();
    }

    /// <summary>Continua de onde parou: o que já veio não é pedido de novo.</summary>
    public void Retry()
    {
        if (Stopped != null && IsOlder) LoadOlder(); else _ = LoadAsync(Error != null);
    }

    void Begin(List<FeedRequest> requests, bool older)
    {
        if (requests.Count == 0) return;
        _run++;
        _skipped.Clear();
        (_queue, Done, IsOlder, IsRunning, Stopped, _asking, _limited, _failures, _waits, _found) = (requests, 0, older, true, null, false, false, 0, 0, 0);
    }

    public void Stop()
    {
        _run++;
        (IsRunning, _asking) = (false, false);
        Progress();
    }

    void End(ApiException? error)
    {
        (IsRunning, _asking, Stopped) = (false, false, error);
        if (error == null && !IsOlder) UpdatedAt = Now;
        _store.Save(Now);
        // um período sem nada: tenta o anterior
        if (error == null && IsOlder && _found == 0 && !IsOver && ++_empty < MaxEmpty) Begin(FeedPlan.Older(_store.Spans, Ids), true);
        Refresh();
        if (error == null && IsOlder && !IsRunning) CatchUp(); // alguém que voltou a aparecer enquanto isso
        Progress();
    }

    /// <summary>Chamado várias vezes por segundo; só consulta quando chega a hora.</summary>
    public void Tick()
    {
        if (!_open) return;
        if (IsRunning)
        {
            while (Done < Total && !_asking && Shown.All(p => p.Id != _queue[Done].Person)) Done++; // escondida enquanto esperava a vez
            if (Done >= Total && !_asking) End(null);
            else if (!_asking && Now >= _next && _watcher.LimitLeft <= TimeSpan.Zero) _ = NextAsync();
        }
        else if (Options.Auto && !IsLoading && Now >= _again) _ = LoadAsync(true);
        Progress();
    }

    async Task NextAsync()
    {
        var (run, ask) = (_run, _queue[Done]);
        (_asking, _limited, _next) = (true, false, Now + StatsFetcher.Pace);
        try
        {
            var got = await _watcher.Api.UnlocksAsync(ask.Person == "" ? _watcher.Api.Username : ask.Person, ask.From, ask.To);
            if (run != _run) return;
            _store.Put(ask, got);
            _found += got.Count(u => Options.Softcore || u.Hardcore);
            (_failures, _waits) = (0, 0);
        }
        catch (ApiException) when (run != _run) { return; }
        catch (ApiException e) when (e.Kind == ApiErrorKind.NotFound) { _store.Put(ask, []); } // o site não a conhece mais: não segura os outros
        catch (ApiException e) when (e.Kind == ApiErrorKind.RateLimit && ++_waits <= MaxWaits)
        {
            // a mesma pessoa, de novo, depois da espera
            var wait = TimeSpan.FromSeconds(15 * Math.Pow(2, _waits));
            (_asking, _limited, _next) = (false, true, Now + (e.RetryAfter > wait ? e.RetryAfter : wait));
            return;
        }
        catch (ApiException e)
        {
            // para trás, pular alguém deixaria um buraco
            if (IsOlder || e.Kind != ApiErrorKind.Server || ++_failures >= MaxFailures) { End(e); return; }
            _skipped.Add(Find(ask.Person)?.Name ?? "");
        }
        _asking = false;
        Done++;
        if (Done >= Total) End(null); else Refresh();
    }

    void Progress()
    {
        var strip = $"{IsLoading} {IsRunning} {Done} {Total} {IsOlder} {Math.Ceiling(Wait.TotalSeconds)} {Stopped?.Kind} {Error?.Kind} {_skipped.Count} {UpdatedAt}";
        if (strip == _strip) return;
        _strip = strip;
        Progressed?.Invoke();
    }
}
