using System.Text.Json;

namespace CasualNoMore;

/// <summary>Com quanto tempo de jogo uma conquista costuma sair em hardcore: a mediana de quem já a ganhou, calculada pelo site.</summary>
/// <param name="Samples">Quantos desbloqueios entraram na conta.</param>
public sealed record TypicalTime(int Id, int Seconds, int Samples)
{
    /// <summary>Com menos que isso, a mediana diz mais sobre quem jogou do que sobre o jogo.</summary>
    public const int FewSamples = 5;

    public static List<TypicalTime> ParseList(JsonElement e) => (e.Get("Achievements")?.Items() ?? throw new FormatException("Sem Achievements."))
        .Select(a => new TypicalTime(a.Int("ID"), a.Int("MedianTimeToUnlockHardcore"), a.Int("TimesUsedInHardcoreUnlockMedian")))
        .Where(t => t.Seconds > 0 && t.Samples >= FewSamples).ToList();
}
