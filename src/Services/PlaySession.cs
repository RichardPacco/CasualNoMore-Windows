namespace CasualNoMore;

/// <summary>
/// Se a pessoa está jogando agora e há quanto tempo. O app não vê o emulador: conclui pelos sinais que chegam do site
/// (a atividade informada pelo emulador, o tempo de jogo que cresceu ou uma conquista nova).
/// </summary>
public sealed class PlaySession(Func<DateTime>? clock = null)
{
    /// <summary>Sem sinal por esse tempo, parou. Os emuladores avisam o site a cada 2 minutos, e o app pergunta de tempos em tempos.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromMinutes(12);
    /// <summary>Uma pausa menor que esta continua a mesma sessão.</summary>
    public static readonly TimeSpan Break = TimeSpan.FromMinutes(45);
    readonly Func<DateTime> _now = clock ?? (() => DateTime.UtcNow);

    public DateTime Now => _now();
    public DateTime? Start { get; private set; }
    /// <summary>O último sinal de que a pessoa estava jogando.</summary>
    public DateTime? Last { get; private set; }
    public List<Achievement> Unlocks { get; } = [];
    public int Points => Unlocks.Sum(a => a.Points);

    public bool IsPlaying => Last is { } last && Now - last < Quiet;
    /// <summary>Jogou com o app aberto e parou.</summary>
    public bool IsOver => Last != null && !IsPlaying;
    public TimeSpan Idle => Last is { } last ? Now - last : TimeSpan.Zero;
    public TimeSpan Length => Start is { } start ? (IsPlaying ? Now : Last!.Value) - start : TimeSpan.Zero;

    /// <summary>Um sinal de atividade. Os antigos, de antes de o app abrir, não contam.</summary>
    public void Signal(DateTime at)
    {
        if (at > Now) at = Now; // o relógio daqui pode estar atrasado em relação ao do site
        if (Now - at >= Quiet || at <= Last) return;
        if (Last == null || at - Last > Break)
        {
            Start = at;
            Unlocks.Clear();
        }
        Last = at;
    }

    public void Add(IEnumerable<Achievement> unlocked)
    {
        Signal(Now);
        Unlocks.AddRange(unlocked.Where(a => a.Unlocked && Unlocks.All(u => u.Id != a.Id)));
    }
}

/// <summary>O tempo de jogo da pessoa, que o site só informa de vez em quando: entre uma resposta e outra, o app conta sozinho.</summary>
public sealed class PlayClock(Func<DateTime>? clock = null)
{
    readonly Func<DateTime> _now = clock ?? (() => DateTime.UtcNow);
    int _game;
    DateTime? _at;

    public TimeSpan Played { get; private set; }

    /// <summary>O que o site diz. Nunca volta atrás: a resposta pode ser de antes do que o app já contou.</summary>
    public void Set(int game, TimeSpan site)
    {
        Played = game != _game || site > Played ? site : Played;
        _game = game;
    }

    /// <summary>Chamado de tempos em tempos.</summary>
    public void Tick(bool playing)
    {
        var now = _now();
        // um intervalo grande é o computador que dormiu
        if (playing && _at is { } at && now > at && now - at < TimeSpan.FromMinutes(2)) Played += now - at;
        _at = now;
    }
}
