namespace CasualNoMore;

/// <summary>Decide o que consultar e quando, e detecta desbloqueios. Usar sempre na mesma thread.</summary>
public sealed class Watcher(ApiClient api, SettingsData settings, TimeProvider? time = null)
{
    const int LookbackMinutes = 20;
    static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(5);
    readonly TimeProvider _time = time ?? TimeProvider.System;
    readonly HashSet<string> _busy = [];
    List<RecentUnlock> _recent = [];
    long? _profileAt, _fullAt, _recentAt, _errorAt;
    TimeSpan _wait;
    int _errors, _turn; // a vez do usuário atual: o que foi pedido para outro não vale mais
    ApiException? _lastError;
    bool _stopped, _frequent = true;

    public ApiClient Api => api;
    public Game? Game { get; private set; }
    public Profile? Profile { get; private set; }

    public event Action? Changed;
    /// <summary>Trocou de usuário: nada do anterior vale. Vem antes de Changed.</summary>
    public event Action? Switched;
    public event Action<IReadOnlyList<Achievement>>? Unlocked;
    /// <summary>A última conquista que faltava acabou de sair. Vem logo depois do aviso dela.</summary>
    public event Action<Mastery>? Mastered;
    public event Action? Updated;
    public event Action<ApiException, int>? Failed;
    public event Action? AuthFailed;

    public void Stop() => _stopped = true;

    /// <summary>
    /// A tela Jogando está aberta: confere os desbloqueios a cada poucos segundos. Nas outras telas, eles só chegam com a lista completa ou quando a pessoa
    /// pede: quem não está jogando não precisa de tantas consultas.
    /// </summary>
    public bool Frequent
    {
        get => _frequent;
        set
        {
            if (_frequent == value) return;
            _frequent = value;
            // os recentes só voltam alguns minutos: depois de muito tempo longe, a lista completa
            if (value && Due(_fullAt, TimeSpan.FromMinutes(LookbackMinutes))) _fullAt = null;
        }
    }

    /// <summary>Chamado várias vezes por segundo; só consulta o que já venceu.</summary>
    public Task TickAsync() => TickAsync(false);

    async Task TickAsync(bool everything)
    {
        if (_stopped || !Due(_errorAt, _wait)) return;
        var work = new List<Task>();
        if (Due(_profileAt, TimeSpan.FromSeconds(settings.ProfileSeconds)))
            work.Add(RunAsync("profile", LoadProfileAsync));
        if (settings.GameId != 0)
        {
            var id = settings.GameId;
            var full = Game == null || Due(_fullAt, TimeSpan.FromSeconds(settings.FullSeconds));
            if (full) work.Add(RunAsync($"game{id}", () => LoadGameAsync(id)));
            // a lista completa já traz os desbloqueios; os dois juntos só quando o usuário pede
            if (everything || _frequent && !full && Due(_recentAt, TimeSpan.FromSeconds(settings.UnlockSeconds)))
                work.Add(RunAsync("recent", LoadRecentAsync));
        }
        await Task.WhenAll(work);
    }

    /// <summary>
    /// O site pediu para esperar? Então avisa quanto falta e não consulta. Outros erros (internet) não
    /// impedem uma atualização pedida pelo usuário.
    /// </summary>
    public bool MustWait()
    {
        var left = LimitLeft;
        if (left <= TimeSpan.Zero) return false;
        Failed?.Invoke(_lastError!, (int)Math.Ceiling(left.TotalSeconds));
        return true;
    }

    /// <summary>Quanto falta da espera que o site pediu, ou zero.</summary>
    public TimeSpan LimitLeft => _lastError?.Kind == ApiErrorKind.RateLimit && _errorAt is { } at && _wait - _time.GetElapsedTime(at) is { Ticks: > 0 } left ? left : TimeSpan.Zero;

    /// <summary>Consulta tudo agora: perfil, lista completa do jogo e desbloqueios recentes.</summary>
    public Task RefreshAsync()
    {
        if (MustWait()) return Task.CompletedTask;
        _errorAt = null;
        _profileAt = _fullAt = _recentAt = null;
        return TickAsync(true);
    }

    /// <summary>Passa a acompanhar outro usuário. Se o site tiver pedido para esperar, a espera continua valendo.</summary>
    public Task SwitchAsync(ApiClient other)
    {
        api = other;
        _turn++;
        (Game, Profile, _recent) = (null, null, []);
        _profileAt = _fullAt = _recentAt = null;
        Switched?.Invoke();
        Changed?.Invoke();
        return TickAsync();
    }

    public Task WatchAsync(int gameId)
    {
        if (gameId == settings.GameId && Game != null) return Task.CompletedTask;
        settings.GameId = gameId;
        Game = null;
        Changed?.Invoke();
        return TickAsync();
    }

    public Task FollowAsync() =>
        settings.FollowCurrent && Profile is { LastGameId: > 0 } p && p.LastGameId != settings.GameId
            ? WatchAsync(p.LastGameId) : Task.CompletedTask;

    /// <summary>
    /// Quanto falta para a próxima verificação de desbloqueios (sem jogo, do perfil). Retry: está esperando depois
    /// de um erro. Zero: consultando agora.
    /// </summary>
    public (TimeSpan Left, bool Retry) Next()
    {
        TimeSpan Left(long? since, TimeSpan interval) =>
            since is { } s && interval - _time.GetElapsedTime(s) is { Ticks: > 0 } left ? left : TimeSpan.Zero;

        if (Left(_errorAt, _wait) is { Ticks: > 0 } wait) return (wait, true);
        if (settings.GameId == 0) return (Left(_profileAt, TimeSpan.FromSeconds(settings.ProfileSeconds)), false);
        var recent = Left(_recentAt, TimeSpan.FromSeconds(settings.UnlockSeconds));
        var full = Left(_fullAt, TimeSpan.FromSeconds(settings.FullSeconds)); // também traz os desbloqueios
        if (!_frequent) return (full, false);
        return (recent < full ? recent : full, false);
    }

    bool Due(long? since, TimeSpan interval) => since is not { } s || _time.GetElapsedTime(s) >= interval;

    async Task RunAsync(string name, Func<Task> work)
    {
        var turn = _turn;
        if (!_busy.Add(name = $"{turn} {name}")) return;
        try
        {
            await work();
            if (_stopped || turn != _turn) return;
            _errors = 0;
            Updated?.Invoke();
        }
        catch (ApiException e) when (turn != _turn && e.Kind != ApiErrorKind.RateLimit) { }
        catch (ApiException e) { OnError(e); }
        finally { _busy.Remove(name); }
    }

    void OnError(ApiException e)
    {
        if (_stopped) return;
        if (e.Kind == ApiErrorKind.Auth)
        {
            Stop();
            AuthFailed?.Invoke();
            return;
        }
        // Consultas simultâneas que falham juntas contam como um erro só.
        if (Due(_errorAt, _wait)) _errors++;
        _lastError = e;
        var backoff = TimeSpan.FromSeconds(Math.Min(15 * Math.Pow(2, _errors), MaxBackoff.TotalSeconds));
        _wait = e.RetryAfter > backoff ? e.RetryAfter : backoff;
        _errorAt = _time.GetTimestamp();
        Failed?.Invoke(e, (int)Math.Round(_wait.TotalSeconds));
    }

    async Task LoadProfileAsync()
    {
        var turn = _turn;
        var profile = await api.ActivityAsync();
        if (_stopped || turn != _turn) return;
        Profile = profile;
        _profileAt = _time.GetTimestamp();
        Changed?.Invoke();
        await FollowAsync();
    }

    async Task LoadGameAsync(int id)
    {
        var turn = _turn;
        var game = await api.GameAsync(id);
        if (_stopped || turn != _turn || id != settings.GameId) return; // o usuário já trocou de jogo
        game.ApplyRecent(_recent);
        var before = Game?.States();
        Game = game;
        _fullAt = _recentAt = _time.GetTimestamp();
        Changed?.Invoke();
        Announce(game, before);
    }

    async Task LoadRecentAsync()
    {
        // Conta desde o pedido, não desde a resposta: senão 1 segundo viraria 1 segundo + a demora do site.
        var (asked, turn) = (_time.GetTimestamp(), _turn);
        var recent = await api.RecentUnlocksAsync(LookbackMinutes);
        if (_stopped || turn != _turn) return;
        _recent = recent;
        _recentAt = asked;
        if (Game is not { } game) return;
        var before = game.States();
        game.ApplyRecent(recent);
        if (game.Achievements.Values.All(a => before[a.Id] == a.State)) return;
        Changed?.Invoke();
        Announce(game, before);
    }

    void Announce(Game game, Dictionary<int, UnlockState>? before)
    {
        if (before == null) return;
        var fresh = game.Achievements.Values
            .Where(a => before.TryGetValue(a.Id, out var old) && a.State > old).ToList();
        if (fresh.Count > 0) Unlocked?.Invoke(fresh);
        if (fresh.Any(a => a.Unlocked) && Mastery.From(game) is { } mastery) Mastered?.Invoke(mastery);
    }
}
