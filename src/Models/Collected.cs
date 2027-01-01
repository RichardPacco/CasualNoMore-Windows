namespace CasualNoMore;

/// <summary>Em que pé está um jogo, só em hardcore.</summary>
public enum Standing { Playing, Beaten, Mastered }

/// <summary>Um jogo na Coleção.</summary>
public sealed record Collected(GameProgress Game)
{
    readonly WantedGame _words = new(Game.Id, Game.Title, Game.Icon, Game.Console, 0, Game.Total); // o título sem as marcas do site, como em Quero jogar

    public int Id => Game.Id;
    public string Name => _words.Name;
    public IReadOnlyList<string> Tags => _words.Tags;
    public bool IsSubset => _words.IsSubset;
    public string Console => _words.ShortConsole;
    public Standing Standing { get; } = Game.Mastered ? Standing.Mastered : Game.Beaten ? Standing.Beaten : Standing.Playing;
    /// <summary>Quando saiu a última conquista. O site pode não dizer: vale a data do título.</summary>
    public DateTime? Last => Game.Last ?? Game.AwardAt;
    /// <summary>Quando foi zerado ou masterizado; em andamento, a última conquista.</summary>
    public DateTime? At => Standing == Standing.Playing ? Last : Game.AwardAt ?? Game.Last;
    public int? Year => At?.ToLocalTime().Year;

    /// <summary>Quem só jogou em softcore não tem nada para mostrar aqui. Um set que o site desfez fica, porque o título continua valendo.</summary>
    public static bool Counts(GameProgress game) => game.Earned > 0 || game.Mastered || game.Beaten;
}
