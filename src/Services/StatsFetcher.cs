namespace CasualNoMore;

/// <summary>
/// Busca os números de vários jogos, um por vez e devagar: o limite de consultas do site é um só, e o aviso de desbloqueio vem primeiro.
/// Por isso também espera enquanto a pessoa joga. Continua com a aba fechada, e o que já chegou não se perde.
/// </summary>
public sealed class StatsFetcher(Func<ApiClient> api, GameStatsStore store, Func<bool> playing, Func<TimeSpan> siteWait, Func<DateTime> clock)
{
    public static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);
    /// <summary>Erros seguidos que encerram a busca: o site está com problemas.</summary>
    const int MaxFailures = 5;
    /// <summary>Quantas vezes seguidas o site pode pedir para esperar.</summary>
    const int MaxWaits = 4;
    List<int> _queue = [];
    DateTime _next;
    int _run, _failures, _waits;
    bool _asking, _anyway, _limited;

    public bool IsRunning { get; private set; }
    /// <summary>Por que a busca parou antes do fim; null se terminou ou se a pessoa parou.</summary>
    public ApiException? Error { get; private set; }
    public int Done { get; private set; }
    public int Total => _queue.Count;
    /// <summary>Esperando a pessoa parar de jogar.</summary>
    public bool IsHeld => IsRunning && !_anyway && playing();
    /// <summary>Quanto falta da espera que o site pediu.</summary>
    public TimeSpan Wait
    {
        get
        {
            if (!IsRunning) return TimeSpan.Zero;
            var (mine, site) = (_limited ? _next - clock() : TimeSpan.Zero, siteWait());
            return mine > site ? mine : site;
        }
    }

    /// <summary>Um jogo chegou.</summary>
    public event Action? Arrived;
    /// <summary>A busca parou: terminou, a pessoa parou ou deu erro.</summary>
    public event Action? Ended;

    /// <summary>Primeiro os que não têm dados, depois do mais antigo para o mais novo: uma atualização interrompida continua de onde parou.</summary>
    /// <param name="anyway">Foi pedida durante o jogo: não espera ele acabar.</param>
    public void Start(IEnumerable<int> games, bool anyway = false)
    {
        _queue = games.OrderBy(id => store.Of(id)?.At ?? DateTime.MinValue).ToList();
        (Done, _anyway) = (0, anyway);
        Resume();
    }

    /// <summary>Continua a que parou por um erro.</summary>
    public void Resume()
    {
        _run++;
        (IsRunning, Error, _asking, _limited, _failures, _waits, _next) = (Done < Total, null, false, false, 0, 0, clock());
    }

    /// <summary>Não espera mais a pessoa parar de jogar.</summary>
    public void Insist() => _anyway = true;

    public void Stop() => End(null);

    /// <summary>A lista agora é outra: nem o aviso da busca anterior vale.</summary>
    public void Forget()
    {
        Stop();
        (_queue, Done, Error) = ([], 0, null);
    }

    void End(ApiException? error)
    {
        if (!IsRunning) return;
        _run++;
        (IsRunning, Error) = (false, error);
        store.Save();
        Ended?.Invoke();
    }

    /// <summary>Chamado várias vezes por segundo; só consulta quando chega a hora.</summary>
    public void Tick()
    {
        if (IsRunning && !_asking && clock() >= _next && siteWait() <= TimeSpan.Zero && !IsHeld) _ = NextAsync();
    }

    async Task NextAsync()
    {
        var run = _run;
        (_asking, _limited, _next) = (true, false, clock() + Pace);
        try
        {
            await AskAsync(_queue[Done]);
            if (run != _run) return;
            (_failures, _waits) = (0, 0);
        }
        catch (ApiException) when (run != _run) { return; }
        catch (ApiException e) when (e.Kind == ApiErrorKind.RateLimit && ++_waits <= MaxWaits)
        {
            // o mesmo jogo, de novo, depois da espera
            var wait = TimeSpan.FromSeconds(15 * Math.Pow(2, _waits));
            (_asking, _limited, _next) = (false, true, clock() + (e.RetryAfter > wait ? e.RetryAfter : wait));
            return;
        }
        catch (ApiException e)
        {
            if (e.Kind != ApiErrorKind.Server || ++_failures >= MaxFailures) { End(e); return; }
            // um jogo só com problema: fica sem dados, e a busca segue
        }
        _asking = false;
        Done++;
        if (Done == Total) End(null); else Arrived?.Invoke();
    }

    /// <summary>Um jogo só, na hora.</summary>
    public async Task AskAsync(int game)
    {
        try { store.Put(game, (await api().ProgressionAsync(game)).Stats, clock()); }
        catch (ApiException e) when (e.Kind == ApiErrorKind.NotFound) { store.Put(game, new(default), clock()); } // o site não o tem mais: não adianta perguntar sempre
    }
}
