namespace CasualNoMore;

/// <summary>
/// Todos os jogos em que o usuário atual ganhou alguma coisa. É uma consulta a cada 500 jogos, que o perfil e a Coleção dividem: a resposta fica na memória por
/// alguns minutos, e nada vai para o disco.
/// </summary>
public sealed class GameLibrary : IDisposable
{
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);
    readonly Watcher _watcher;
    readonly Func<DateTime> _now;
    DateTime? _askedAt;
    Task _asking = Task.CompletedTask;
    int _turn; // a vez do último pedido: a resposta de um anterior não vale mais

    /// <param name="clock">Os testes passam outro relógio.</param>
    public GameLibrary(Watcher watcher, Func<DateTime>? clock = null)
    {
        (_watcher, _now) = (watcher, clock ?? (() => DateTime.UtcNow));
        watcher.Switched += Forget;
        watcher.Unlocked += Unlocked;
    }

    public void Dispose()
    {
        _watcher.Switched -= Forget;
        _watcher.Unlocked -= Unlocked;
    }

    public event Action? Changed;

    /// <summary>null enquanto não chega.</summary>
    public IReadOnlyList<GameProgress>? Games { get; private set; }
    /// <summary>O que deu errado na última vez. Os jogos de antes continuam valendo.</summary>
    public ApiException? Error { get; private set; }
    public bool IsLoading { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    void Forget()
    {
        _turn++;
        (Games, Error, UpdatedAt, IsLoading, _askedAt, _asking) = (null, null, null, false, null, Task.CompletedTask);
    }

    void Unlocked(IReadOnlyList<Achievement> unlocked) => _askedAt = null;

    /// <summary>Busca, se não veio ou ficou velho. Force: a pessoa pediu para atualizar.</summary>
    public Task LoadAsync(bool force = false)
    {
        if (force) _askedAt = null;
        if (_askedAt is { } at && _now() - at < Fresh) return _asking; // já pediu: abrir e fechar depressa não pede de novo
        _askedAt = _now();
        return _asking = AskAsync(++_turn);
    }

    async Task AskAsync(int turn)
    {
        (Error, IsLoading) = (null, true);
        Changed?.Invoke();
        IReadOnlyList<GameProgress>? games = null;
        ApiException? error = null;
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            games = await _watcher.Api.GamesProgressAsync();
        }
        catch (ApiException e) { error = e; }
        if (turn != _turn) return;
        (Error, IsLoading) = (error, false);
        if (games != null) (Games, UpdatedAt) = (games, _now()); else _askedAt = null; // na próxima vez, tenta de novo
        Changed?.Invoke();
    }
}
