using System.Text.Json;

namespace CasualNoMore;

/// <summary>
/// O que o site sabe de um jogo, entre todos os jogadores. Sem o dado, null: é diferente de zero nas ordens e nos filtros.
/// </summary>
/// <param name="At">Quando chegou.</param>
/// <param name="Mastery">Segundos até masterizar, na mediana de quem masterizou; <paramref name="Beat"/>, até zerar em hardcore.</param>
/// <param name="MasterySamples">Quantos entraram na mediana.</param>
/// <param name="Rarest">Quantos por cento dos jogadores têm a conquista mais rara.</param>
public sealed record GameStats(DateTime At, int? Mastery = null, int MasterySamples = 0, int? Beat = null, int BeatSamples = 0,
    int? Players = null, int? RetroPoints = null, int? Missable = null, double? Rarest = null)
{
    public static GameStats Parse(JsonElement e)
    {
        var all = (e.Get("Achievements") ?? throw new FormatException("Sem Achievements.")).Items().ToList();
        static int? Some(int n) => n > 0 ? n : null;
        int? Median(string seconds, string samples) => e.Int(samples) > 0 ? Some(e.Int(seconds)) : null;
        var players = Some(e.Int("NumDistinctPlayers"));
        return new(default, Median("MedianTimeToMaster", "TimesUsedInMasteryMedian"), e.Int("TimesUsedInMasteryMedian"),
            Median("MedianTimeToBeatHardcore", "TimesUsedInHardcoreBeatMedian"), e.Int("TimesUsedInHardcoreBeatMedian"), players,
            Some(all.Sum(a => a.Int("TrueRatio"))), all.Count > 0 ? all.Count(a => a.Text("Type").Equals("missable", StringComparison.OrdinalIgnoreCase)) : null,
            players is { } many && all.Count > 0 ? Math.Min(100, 100.0 * all.Min(a => a.Int("NumAwarded")) / many) : null);
    }
}

/// <summary>A resposta do site sobre um jogo serve a duas telas: Quero jogar usa os números, e Jogando, os tempos de cada conquista.</summary>
public sealed record Progression(GameStats Stats, List<TypicalTime> Times)
{
    public static Progression Parse(JsonElement e) => new(GameStats.Parse(e), TypicalTime.ParseList(e));
}
