namespace CasualNoMore;

/// <summary>As ordens, os grupos e os marcos da Coleção.</summary>
public static class CollectionOrder
{
    public const string Last = "last", Progress = "progress", Left = "left", Name = "name", Console = "console", Size = "size";
    public static readonly string[] All = [Last, Progress, Left, Name, Console, Size];

    /// <summary>Se começa do maior para o menor, ou do mais novo para o mais antigo.</summary>
    public static bool StartsDown(string order) => order is Last or Progress or Size;

    static StringComparer Words => StringComparer.Create(Lang.Culture, ignoreCase: true);

    /// <summary>Empate: a conquista mais nova e, depois, o nome.</summary>
    public static List<Collected> Sort(IEnumerable<Collected> games, string order, bool down)
    {
        IOrderedEnumerable<Collected> By<T>(Func<Collected, T> key, IComparer<T>? words = null) => down ? games.OrderByDescending(key, words) : games.OrderBy(key, words);
        var sorted = order switch
        {
            Name => By(g => g.Name, Words),
            Console => By(g => g.Console, Words),
            Progress => By(g => g.Game.Total > 0 ? (double)g.Game.Earned / g.Game.Total : 1),
            // os completos não têm o que faltar: ficam no fim nos dois sentidos
            Left => games.OrderBy(g => g.Game.Left == 0).ThenBy(g => down ? -g.Game.Left : g.Game.Left),
            Size => By(g => g.Game.Total),
            // sem data, no fim nos dois sentidos
            _ => games.OrderBy(g => g.Last == null).ThenBy(g => (down ? -1 : 1) * (g.Last?.Ticks ?? 0)),
        };
        return sorted.ThenByDescending(g => g.Last).ThenBy(g => g.Name, Words).ThenBy(g => g.Id).ToList();
    }

    public const string UnlockedFirst = "unlocked", AsOnSite = "site", Newest = "newest";
    public static readonly string[] Sets = [Newest, AsOnSite, UnlockedFirst];

    /// <summary>
    /// As conquistas de um jogo: da última que a pessoa ganhou à primeira, com as que faltam no fim; a ordem do site; ou as que ela tem e depois as que faltam,
    /// todas na ordem do site. As que saíram juntas seguem a ordem do site.
    /// </summary>
    public static List<Achievement> SortSet(IEnumerable<Achievement> set, string order) => set.OrderBy(a => order == AsOnSite || a.Unlocked ? 0 : 1)
        .ThenByDescending(a => order == Newest ? a.EarnedHardcore : null).ThenBy(a => a.Order).ThenBy(a => a.Id).ToList();

    public const string ByConsole = "console", ByYear = "year", Together = "none";
    public static readonly string[] Groups = [ByConsole, ByYear, Together];

    /// <summary>As prateleiras da Estante. Por console, primeiro o que tem mais jogos; por ano, o mais novo. Dentro de cada uma, a ordem que veio.</summary>
    public static List<(string Title, List<Collected> Games)> Shelves(IReadOnlyList<Collected> games, string group) => group switch
    {
        _ when games.Count == 0 => [],
        ByConsole => games.GroupBy(g => g.Console).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, Words).Select(g => (g.Key, g.ToList())).ToList(),
        ByYear => games.GroupBy(g => g.Year).OrderByDescending(g => g.Key ?? 0).Select(g => (g.Key?.ToString() ?? "", g.ToList())).ToList(),
        _ => [("", games.ToList())],
    };

    /// <summary>Um mês da Linha do tempo. Sem mês, são os em andamento ou, no fim, os que o site não data.</summary>
    public sealed record Month(DateTime? Start, bool IsPlaying, List<Collected> Games);

    /// <summary>Os em andamento, juntos, e os terminados em cada mês. Do mais novo para o mais antigo ou, invertida, do primeiro até agora.</summary>
    public static List<Month> Months(IEnumerable<Collected> games, bool oldest)
    {
        var all = games.ToLookup(g => g.Standing == Standing.Playing);
        List<Collected> Order(IEnumerable<Collected> some) => (oldest ? some.OrderBy(g => g.At) : some.OrderByDescending(g => g.At)).ThenBy(g => g.Name, Words).ToList();
        var playing = Order(all[true]);
        var months = all[false].Where(g => g.At != null).GroupBy(g => g.At!.Value.ToLocalTime() is var at ? new DateTime(at.Year, at.Month, 1) : default)
            .Select(m => new Month(m.Key, false, Order(m)));
        List<Month> line = [.. oldest ? months.OrderBy(m => m.Start) : months.OrderByDescending(m => m.Start)];
        if (playing.Count > 0) line.Insert(oldest ? line.Count : 0, new(null, true, playing));
        var undated = Order(all[false].Where(g => g.At == null));
        if (undated.Count > 0) line.Add(new(null, false, undated));
        return line;
    }

    /// <summary>1º, 10º, 25º, 50º, de 50 em 50 até o 500º e, depois, de 100 em 100.</summary>
    static IEnumerable<int> Landmarks()
    {
        foreach (var first in new[] { 1, 10, 25 }) yield return first;
        for (var next = 50; ; next += next < 500 ? 50 : 100) yield return next;
    }

    /// <summary>Quais jogos foram um marco, do mais novo para o mais antigo.</summary>
    public static List<(int Number, Collected Game)> Marks(IEnumerable<Collected> games)
    {
        var mastered = games.Where(g => g.Standing == Standing.Mastered && g.At != null).OrderBy(g => g.At).ThenBy(g => g.Id).ToList();
        return Landmarks().TakeWhile(n => n <= mastered.Count).Select(n => (n, mastered[n - 1])).Reverse().ToList();
    }

    /// <summary>Quantos foram masterizados em cada ano, do mais novo ao primeiro. Um ano sem nenhum também conta.</summary>
    public static List<(int Year, int Count)> Years(IEnumerable<Collected> games)
    {
        var years = games.Where(g => g is { Standing: Standing.Mastered, Year: not null }).GroupBy(g => g.Year!.Value).ToDictionary(g => g.Key, g => g.Count());
        if (years.Count == 0) return [];
        var (first, last) = (years.Keys.Min(), years.Keys.Max());
        return Enumerable.Range(first, last - first + 1).Reverse().Select(y => (y, years.GetValueOrDefault(y))).ToList();
    }
}
