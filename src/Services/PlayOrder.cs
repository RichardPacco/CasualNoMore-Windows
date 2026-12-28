namespace CasualNoMore;

/// <summary>Em que ordem as conquistas que faltam vão para a tela Jogando, e quando uma perdível está perto de passar.</summary>
public static class PlayOrder
{
    public const string ByTime = "time", BySite = "site", ByEase = "ease";
    public static readonly string[] All = [ByTime, BySite, ByEase];

    /// <summary>
    /// As fixadas primeiro: foi a pessoa que escolheu. Pelo tempo, depois delas vem a que costuma sair mais perto de agora, daqui para a frente;
    /// as sem tempo conhecido vêm em seguida, e por último as que costumam sair antes.
    /// </summary>
    public static List<AchievementItem> Sort(IEnumerable<AchievementItem> waiting, string order, IReadOnlyDictionary<int, TypicalTime> times, TimeSpan played)
    {
        var all = waiting.ToList(); // na ordem do site
        double Seconds(AchievementItem i) => times.TryGetValue(i.Id, out var t) ? t.Seconds : double.NaN;
        // um pouco para trás ainda é "agora": a mediana não é um horário marcado
        bool Ahead(AchievementItem i) => Seconds(i) >= played.TotalSeconds * 0.9;
        var sorted = order switch
        {
            ByEase => all.OrderByDescending(i => i.Percent),
            ByTime when times.Count > 0 => all.OrderBy(i => double.IsNaN(Seconds(i)) ? 1 : Ahead(i) ? 0 : 2)
                .ThenBy(i => double.IsNaN(Seconds(i)) ? 0 : Ahead(i) ? Seconds(i) : -Seconds(i)),
            _ => all.OrderBy(_ => 0),
        };
        return sorted.OrderBy(i => i.IsPinned ? 0 : 1).ToList(); // estável: mantém a ordem dentro de cada grupo
    }

    /// <summary>A pessoa está perto do tempo em que ela costuma sair: um pouco antes, para dar tempo, e um pouco depois.</summary>
    public static bool IsNear(TypicalTime time, TimeSpan played)
    {
        var typical = time.Seconds;
        return played.TotalSeconds >= typical - Math.Max(20 * 60, typical * 0.08) && played.TotalSeconds <= typical + Math.Max(20 * 60, typical * 0.08);
    }
}
