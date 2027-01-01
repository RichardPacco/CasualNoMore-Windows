namespace CasualNoMore;

/// <summary>Os hashes de cada jogo que a pessoa abriu, guardados neste computador até ela atualizar o jogo: cada um custa uma consulta ao site.</summary>
public sealed class HashStore(Settings settings)
{
    const string File = "hashes";
    /// <param name="Old">O jogo foi atualizado depois deles: valem até chegarem os novos.</param>
    public sealed record Entry(List<GameHash> Files, bool Old);
    Dictionary<int, Entry>? _all;

    Dictionary<int, Entry> All => _all ??= settings.Load<Dictionary<int, Entry>>(File) ?? [];

    /// <summary>null se ainda não vieram.</summary>
    public IReadOnlyList<GameHash>? Of(int game) => All.GetValueOrDefault(game)?.Files;
    /// <summary>Ainda não vieram, ou o jogo foi atualizado depois.</summary>
    public bool Needs(int game) => All.GetValueOrDefault(game) is not { Files: not null, Old: false };

    public void Put(int game, List<GameHash> files)
    {
        All[game] = new(files, false);
        settings.Store(File, All);
    }

    /// <summary>Estes jogos foram atualizados: os hashes de cada um são pedidos de novo quando a pessoa o abrir.</summary>
    public void Outdate(IEnumerable<int> games)
    {
        var old = games.Where(id => !Needs(id)).ToList();
        if (old.Count == 0) return;
        foreach (var id in old) All[id] = All[id] with { Old = true };
        settings.Store(File, All);
    }
}
