namespace CasualNoMore;

/// <summary>
/// O que o Mural já buscou, guardado neste computador: abrir o app de novo só consulta quem ganhou alguma coisa. Vai sem os nomes, que vêm da lista de
/// quem a pessoa segue, e sem o usuário acompanhado, porque o app não guarda quem já foi acompanhado.
/// </summary>
public sealed class FeedStore(Settings settings)
{
    const string File = "feed";
    /// <summary>Até onde fica no computador. O mais antigo é buscado de novo se a pessoa descer até lá.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromDays(60);
    public sealed record Saved(Dictionary<string, FeedSpan>? Spans, List<FeedUnlock>? Unlocks);

    Dictionary<string, FeedSpan>? _spans;
    readonly Dictionary<string, FeedUnlock> _unlocks = [];
    bool _changed;

    public IReadOnlyDictionary<string, FeedSpan> Spans => Load();
    public IEnumerable<FeedUnlock> Unlocks { get { Load(); return _unlocks.Values; } }

    Dictionary<string, FeedSpan> Load()
    {
        if (_spans != null) return _spans;
        var saved = settings.Load<Saved>(File);
        // sem o período, as conquistas não dizem até onde a busca foi
        _spans = (saved?.Spans ?? []).Where(s => s.Value != null).ToDictionary();
        foreach (var one in saved?.Unlocks ?? []) if (one is { Person: not null } && _spans.ContainsKey(one.Person)) _unlocks[one.Key] = one;
        return _spans;
    }

    /// <summary>As conquistas e o período entram juntos. O período só cresce.</summary>
    public void Put(FeedRequest asked, IEnumerable<FeedUnlock> unlocks)
    {
        var spans = Load();
        foreach (var one in unlocks) { var mine = one with { Person = asked.Person }; _unlocks[mine.Key] = mine; }
        spans[asked.Person] = spans.GetValueOrDefault(asked.Person) is { } span
            ? new(asked.From < span.From ? asked.From : span.From, asked.Newest > span.To ? asked.Newest : span.To, asked.Points ?? span.Points)
            : new(asked.From, asked.Newest, asked.Points ?? "");
        _changed = true;
    }

    /// <summary>Quem a pessoa deixou de seguir sai do mural. Se voltar a seguir, começa do zero.</summary>
    public void KeepOnly(IReadOnlySet<string> people)
    {
        var gone = Load().Keys.Where(p => !people.Contains(p)).ToList();
        foreach (var person in gone) _spans!.Remove(person);
        foreach (var one in _unlocks.Values.Where(u => !people.Contains(u.Person)).ToList()) _unlocks.Remove(one.Key);
        _changed |= gone.Count > 0;
    }

    public void Save(DateTime now)
    {
        if (!_changed) return;
        _changed = false;
        var since = now - Keep;
        var spans = Load().Where(s => s.Key != "" && s.Value.To > since).ToDictionary(s => s.Key, s => s.Value.From < since ? s.Value with { From = since } : s.Value);
        settings.Store(File, new Saved(spans, _unlocks.Values.Where(u => u.At >= since && spans.ContainsKey(u.Person)).ToList()));
    }
}
