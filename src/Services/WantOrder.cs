namespace CasualNoMore;

/// <summary>Um jogo da lista com os números dele, se já chegaram.</summary>
public sealed record WantEntry(WantedGame Game, GameStats? Stats)
{
    /// <summary>Pontos do set por hora, até a mastery.</summary>
    public double? Rate => Game.Points > 0 && Stats?.Mastery is { } seconds ? Game.Points / (seconds / 3600.0) : null;
    /// <summary>RetroPoints divididos pelos pontos: quanto maior, mais difícil.</summary>
    public double? Ratio => Game.Points > 0 && Stats?.RetroPoints is { } retro ? (double)retro / Game.Points : null;
    /// <summary>Com menos que isso, a mediana diz mais sobre quem jogou do que sobre o jogo.</summary>
    public bool FewMastery => Stats is { Mastery: not null, MasterySamples: < TypicalTime.FewSamples };
    public bool FewBeat => Stats is { Beat: not null, BeatSamples: < TypicalTime.FewSamples };
}

/// <summary>As ordens da lista Quero jogar. São também as colunas da tabela, nesta sequência.</summary>
public static class WantOrder
{
    public const string Name = "name", Mastery = "mastery", Beat = "beat", Points = "points", Rate = "rate", Retro = "retro", Missable = "missable", Rarest = "rarest",
        Players = "players", Achievements = "achievements", Ratio = "ratio", Console = "console";
    public static readonly string[] All = [Name, Mastery, Beat, Points, Rate, Retro, Missable, Rarest, Players, Achievements, Ratio, Console];

    /// <summary>Se começa do maior para o menor: em cada uma, primeiro vem o que costuma interessar mais.</summary>
    public static bool StartsDown(string order) => order is Points or Rate or Retro or Rarest or Players or Achievements;

    /// <summary>Os jogos sem o dado ficam no fim nos dois sentidos. Empate: pelo nome.</summary>
    public static List<WantEntry> Sort(IEnumerable<WantEntry> entries, string order, bool down)
    {
        var words = StringComparer.Create(Lang.Culture, ignoreCase: true);
        if (order is Name or Console)
        {
            string Word(WantEntry e) => order == Name ? e.Game.Name : e.Game.ShortConsole;
            return (down ? entries.OrderByDescending(Word, words) : entries.OrderBy(Word, words)).ThenBy(e => e.Game.Name, words).ThenBy(e => e.Game.Id).ToList();
        }
        double? Value(WantEntry e) => order switch
        {
            Mastery => e.Stats?.Mastery, Beat => e.Stats?.Beat, Rate => e.Rate, Retro => e.Stats?.RetroPoints, Missable => e.Stats?.Missable, Rarest => e.Stats?.Rarest,
            Players => e.Stats?.Players, Ratio => e.Ratio, Achievements => e.Game.Achievements, _ => e.Game.Points,
        };
        return entries.Select(e => (Entry: e, Value: Value(e))).OrderBy(e => e.Value == null).ThenBy(e => down ? -e.Value : e.Value)
            .ThenBy(e => e.Entry.Game.Name, words).ThenBy(e => e.Entry.Game.Id).Select(e => e.Entry).ToList();
    }
}
