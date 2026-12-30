namespace CasualNoMore;

/// <summary>De quando até quando as conquistas de alguém já foram buscadas.</summary>
/// <param name="Points">A <see cref="Followed.Sign"/> de quando foi buscada.</param>
public sealed record FeedSpan(DateTime From, DateTime To, string Points);

/// <param name="Newest">O que fica como o fim do período: <paramref name="To"/> vai além de agora.</param>
/// <param name="Points">null = continua a que estava.</param>
public sealed record FeedRequest(string Person, DateTime From, DateTime To, DateTime Newest, string? Points);

/// <summary>Uma linha do Mural: um dia, uma pessoa ou uma conquista.</summary>
/// <param name="Last">A última conquista de uma sequência: sem divisória embaixo.</param>
public sealed record FeedLine(string Key, DateTime At, string Person = "", FeedUnlock? Unlock = null, bool IsDay = false, bool Last = false);

/// <summary>
/// O que buscar para o Mural. O site não tem um mural de quem a pessoa segue: é uma consulta por pessoa e período. De cada uma se guarda o período já
/// buscado; atualizar pede o que veio depois, e descer até o fim, o que veio antes. As regras são as do app mobile.
/// </summary>
public static class FeedPlan
{
    /// <summary>Quanto cada busca volta no tempo. O preço é por consulta, e não por dia.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromDays(30);
    /// <summary>Uma conquista feita sem internet chega depois, com a data de quando saiu.</summary>
    public static readonly TimeSpan Overlap = TimeSpan.FromDays(1);
    /// <summary>O relógio do computador pode estar atrasado.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromDays(1);
    /// <summary>Quem entra no mural volta no máximo isto de uma vez.</summary>
    public static readonly TimeSpan CatchUp = 4 * Window;
    /// <summary>Antes disso, não havia RetroAchievements.</summary>
    public static readonly DateTime Start = new(2012, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;
    static DateTime Sooner(DateTime a, DateTime b) => a < b ? a : b;

    /// <summary>Desde quando o mural está completo para todos: antes disso faltaria alguém. null se ninguém foi buscado.</summary>
    public static DateTime? Floor(IReadOnlyDictionary<string, FeedSpan> spans, IEnumerable<string> people) =>
        people.Select(p => spans.GetValueOrDefault(p)?.From).Max();

    /// <summary>
    /// As consultas para ficar em dia: só quem teve os pontos mudados. Quem é novo, ou ficou para trás dos outros, vem desde o começo do mural, para não
    /// abrir um buraco nele.
    /// </summary>
    /// <param name="people">Points null = não se sabe se mudou: busca sempre.</param>
    /// <param name="always">Quem buscar mesmo sem pontos novos.</param>
    public static List<FeedRequest> Refresh(IReadOnlyDictionary<string, FeedSpan> spans, IReadOnlyList<(string Id, string? Points)> people, DateTime now, string? always = null)
    {
        var all = new List<FeedRequest>();
        foreach (var (id, points) in people)
        {
            var others = Floor(spans, people.Select(p => p.Id).Where(p => p != id)) ?? now - Window;
            var target = Sooner(Later(others, now - CatchUp), now - Overlap);
            if (spans.GetValueOrDefault(id) is not { } span || span.From > target) all.Add(new(id, target, now + Ahead, now, points));
            else if (points == null || id == always || span.Points != points) all.Add(new(id, Later(span.From, span.To - Overlap), now + Ahead, now, points));
        }
        return all;
    }

    /// <summary>As consultas para descer mais um período. Quem já o tem, ou nunca foi buscado, fica de fora.</summary>
    public static List<FeedRequest> Older(IReadOnlyDictionary<string, FeedSpan> spans, IEnumerable<string> people)
    {
        var all = people.ToList();
        if (Floor(spans, all) is not { } floor) return [];
        var target = Later(Start, floor - Window);
        return all.Where(p => spans.GetValueOrDefault(p)?.From > target).Select(p => new FeedRequest(p, target, spans[p].From, spans[p].To, null)).ToList();
    }

    /// <summary>Não há mais nada para trás.</summary>
    public static bool IsOver(IReadOnlyDictionary<string, FeedSpan> spans, IEnumerable<string> people) => Floor(spans, people) <= Start;

    /// <summary>Do mais novo para o mais antigo. O dia aparece quando ele muda, e a pessoa, quando muda ela ou o dia.</summary>
    public static List<FeedLine> Lines(IEnumerable<FeedUnlock> unlocks)
    {
        var lines = new List<FeedLine>();
        (DateTime? Day, string? Person) last = (null, null);
        void Close() { if (lines is [.., { Unlock: not null } before]) lines[^1] = before with { Last = true }; }
        foreach (var one in unlocks.OrderByDescending(u => u.At).ThenByDescending(u => u.Id).ThenByDescending(u => u.Hardcore))
        {
            var day = one.At.ToLocalTime().Date;
            if (day != last.Day)
            {
                Close();
                lines.Add(new($"d{day:yyyyMMdd}", day, IsDay: true));
                last = (day, null);
            }
            if (one.Person != last.Person)
            {
                Close();
                lines.Add(new("p" + one.Key, one.At, one.Person));
                last.Person = one.Person;
            }
            lines.Add(new(one.Key, one.At, one.Person, one));
        }
        Close();
        return lines;
    }
}
