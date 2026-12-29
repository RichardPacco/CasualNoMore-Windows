namespace CasualNoMore;

/// <summary>Os números de cada jogo, guardados neste computador: cada um custa uma consulta ao site.</summary>
public sealed class GameStatsStore(Settings settings)
{
    const string File = "stats";
    const int SaveEvery = 10;
    Dictionary<int, GameStats>? _all;
    int _unsaved;

    Dictionary<int, GameStats> All => _all ??= settings.Load<Dictionary<int, GameStats>>(File) ?? [];

    public GameStats? Of(int game) => All.GetValueOrDefault(game);

    /// <summary>Numa busca longa, grava de tempos em tempos; quem termina chama Save.</summary>
    public void Put(int game, GameStats stats, DateTime at)
    {
        All[game] = stats with { At = at };
        if (++_unsaved >= SaveEvery) Save();
    }

    public void Save()
    {
        if (_unsaved == 0) return;
        _unsaved = 0;
        settings.Store(File, All);
    }
}
