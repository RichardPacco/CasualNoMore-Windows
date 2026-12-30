namespace CasualNoMore;

/// <summary>
/// O perfil do usuário atual: os jogos dele e o que ganhou nas últimas semanas. Pontos, posição e lema já vêm com a atividade que o app consulta
/// de tempos em tempos; o resto são duas consultas ao abrir, que ficam na memória por alguns minutos.
/// </summary>
public sealed class ProfileViewModel : IDisposable
{
    public const int Weeks = 14;
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly Func<DateTime> _now;
    readonly Dictionary<string, LazyImage> _pictures = [];
    DateTime? _gamesAt, _earnedAt;
    int _turn, _loading;
    bool _open;

    /// <param name="clock">Os testes passam outro relógio.</param>
    public ProfileViewModel(Watcher watcher, MainViewModel model, Settings settings, ImageCache images, Func<DateTime>? clock = null)
    {
        (_watcher, _model, _settings, _images, _now) = (watcher, model, settings, images, clock ?? (() => DateTime.UtcNow));
        watcher.Switched += Forget;
        watcher.Unlocked += Unlocked;
        model.Refreshed += Refresh;
    }

    public void Dispose()
    {
        _watcher.Switched -= Forget;
        _watcher.Unlocked -= Unlocked;
        _model.Refreshed -= Refresh;
    }

    /// <summary>Algo que a tela mostra mudou.</summary>
    public event Action? Changed;
    void Refresh() => Changed?.Invoke();

    ProfileOptions Options => _settings.Data.Profile;
    // cada parte desligada só economiza se nenhuma outra usa a mesma consulta
    bool WantsGames => Options.Near || Options.Mastered;
    bool WantsEarned => Options.Activity || Options.Latest;

    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value) return;
            _open = value;
            if (value) _ = LoadAsync();
        }
    }

    // ---------- o que aparece ----------

    public Profile? User => _watcher.Profile;
    /// <summary>null enquanto não chega.</summary>
    public IReadOnlyList<GameProgress>? Games { get; private set; }
    /// <summary>Do mais novo para o mais antigo; null enquanto não chega.</summary>
    public IReadOnlyList<EarnedUnlock>? Earned { get; private set; }
    public ApiException? GamesError { get; private set; }
    public ApiException? EarnedError { get; private set; }
    public bool IsLoading => _loading > 0;
    /// <summary>Quando tudo o que aparece ficou em dia pela última vez.</summary>
    public DateTime? UpdatedAt { get; private set; }
    /// <summary>A última atualização falhou, e o que está na tela é o de antes.</summary>
    public ApiException? Stale => IsLoading ? null : (WantsGames && Games != null ? GamesError : null) ?? (WantsEarned && Earned != null ? EarnedError : null);
    public int CurrentGame => _settings.Data.GameId;
    public DateTime Now => _now();

    /// <summary>Os em andamento: primeiro os que passaram da metade, do que falta menos para o que falta mais. Um jogo recém-começado com poucas conquistas não está perto do fim.</summary>
    public IEnumerable<GameProgress> Near => (Games ?? []).Where(g => g.Earned > 0 && g.Left > 0)
        .OrderBy(g => g.Earned * 2 >= g.Total ? 0 : 1).ThenBy(g => g.Left).ThenByDescending(g => (double)g.Earned / g.Total).ThenByDescending(g => g.Last);

    /// <summary>O mais recente primeiro.</summary>
    public IEnumerable<GameProgress> Mastered => (Games ?? []).Where(g => g.Mastered).OrderByDescending(g => g.AwardAt ?? g.Last);
    public int BeatenCount => (Games ?? []).Count(g => g.Beaten);

    /// <summary>O primeiro domingo do mapa de atividade.</summary>
    public DateOnly FirstDay
    {
        get
        {
            var today = DateOnly.FromDateTime(Now.ToLocalTime());
            return today.AddDays(-(int)today.DayOfWeek - 7 * (Weeks - 1));
        }
    }

    /// <summary>Quantas em cada dia, do primeiro até hoje.</summary>
    public IReadOnlyList<int> Days
    {
        get
        {
            var (first, today) = (FirstDay, DateOnly.FromDateTime(Now.ToLocalTime()));
            var days = new int[today.DayNumber - first.DayNumber + 1];
            foreach (var one in Earned ?? [])
                if (DateOnly.FromDateTime(one.At.ToLocalTime()).DayNumber - first.DayNumber is var i && i >= 0 && i < days.Length) days[i]++;
            return days;
        }
    }

    /// <summary>A mesma imagem para o mesmo endereço: refazer a tela não a faz piscar.</summary>
    public LazyImage Picture(string path)
    {
        if (_pictures.TryGetValue(path, out var image)) return image;
        _pictures[path] = image = new(_images);
        image.SetPath(path);
        return image;
    }

    // ---------- buscar ----------

    void Forget()
    {
        _turn++;
        (Games, Earned, GamesError, EarnedError, _gamesAt, _earnedAt, UpdatedAt) = (null, null, null, null, null, null, null);
        if (_open) _ = LoadAsync();
    }

    void Unlocked(IReadOnlyList<Achievement> unlocked)
    {
        (_gamesAt, _earnedAt) = (null, null);
        if (_open) _ = LoadAsync();
    }

    bool Old(DateTime? at) => at is not { } time || Now - time >= Fresh;

    /// <summary>Busca o que falta ou ficou velho. Force: a pessoa pediu para atualizar.</summary>
    public async Task LoadAsync(bool force = false)
    {
        if (force) (_gamesAt, _earnedAt) = (null, null);
        var (turn, work) = (_turn, new List<Task>());
        async Task Get<T>(Func<Task<T>> ask, Action<T> done, Action<ApiException?> fail)
        {
            fail(null);
            try
            {
                if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
                var result = await ask();
                if (turn == _turn) done(result);
            }
            catch (ApiException e) { if (turn == _turn) fail(e); }
            Changed?.Invoke(); // cada parte aparece assim que chega
        }
        if (WantsGames && Old(_gamesAt))
        {
            _gamesAt = Now; // já pediu: abrir e fechar depressa não pede de novo
            work.Add(Get(_watcher.Api.GamesProgressAsync, games => Games = games, e => { GamesError = e; if (e != null) _gamesAt = null; }));
        }
        if (WantsEarned && Old(_earnedAt))
        {
            _earnedAt = Now;
            var from = FirstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            work.Add(Get(() => _watcher.Api.EarnedSinceAsync(from, Now), earned => Earned = earned, e => { EarnedError = e; if (e != null) _earnedAt = null; }));
        }
        if (work.Count == 0) return;
        _loading++;
        Changed?.Invoke();
        try { await Task.WhenAll(work); }
        finally { _loading--; }
        if (turn == _turn && !(WantsGames && GamesError != null) && !(WantsEarned && EarnedError != null)) UpdatedAt = Now;
        Changed?.Invoke();
    }

    /// <summary>Uma opção mudou.</summary>
    public void Save()
    {
        _settings.Save();
        Changed?.Invoke();
        if (_open) _ = LoadAsync();
    }

    // ---------- agir ----------

    /// <summary>O que dizer sobre a última troca de usuário. Função: muda junto com o idioma.</summary>
    public Func<string> Message { get; private set; } = () => "";
    public bool IsSwitching { get; private set; }

    public void ClearMessage() => Message = () => "";
    public bool CanSwitchTo(string name) => name.Trim() is not "" and var user && !user.Equals(_settings.Data.Username, StringComparison.OrdinalIgnoreCase);

    /// <summary>Confere se o usuário existe e passa a acompanhá-lo, com a mesma chave. Falso se nada mudou.</summary>
    /// <param name="wanted">A pessoa ainda quer? Ela pode ter desistido antes da resposta.</param>
    public async Task<bool> SwitchAsync(string name, Func<bool>? wanted = null)
    {
        name = name.Trim();
        if (IsSwitching || !CanSwitchTo(name)) return false;
        (IsSwitching, Message) = (true, () => Lang.T("checking"));
        Changed?.Invoke();
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            using var api = _watcher.Api.For(name);
            var profile = await api.ProfileAsync();
            if (profile.User == "") throw new ApiException(ApiErrorKind.NotFound, "errNotFound");
            name = profile.User; // como o site escreve
            ClearMessage();
        }
        catch (ApiException error)
        {
            Message = error.Kind == ApiErrorKind.NotFound ? () => Lang.T("userNotFound", name) : () => error.Message;
            return false;
        }
        finally
        {
            IsSwitching = false;
            Changed?.Invoke();
        }
        if (wanted?.Invoke() == false) return false;
        _settings.Data.Username = name;
        _settings.Save();
        await _watcher.SwitchAsync(_watcher.Api.For(name));
        return true;
    }
}
