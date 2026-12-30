using System.Text.Json;

namespace CasualNoMore;

/// <summary>Alguém que a conta da chave segue no site.</summary>
/// <param name="Id">O identificador do site, que não muda com o nome.</param>
public sealed record Followed(string Id, string User, int Points, int Softcore)
{
    public static Followed Parse(JsonElement e) => new(e.Text("ULID"), e.Text("User"), e.Int("Points"), e.Int("PointsSoftcore"));

    /// <summary>
    /// Se não mudou desde a última busca, a pessoa não ganhou nada e não precisa de consulta. Separados: passar uma conquista de softcore para hardcore não
    /// muda a soma.
    /// </summary>
    public static string Sign(int points, int softcore) => $"{points}/{softcore}";
}

/// <summary>Uma conquista no Mural.</summary>
/// <param name="Person">O <see cref="Followed.Id"/> de quem a ganhou; vazio = o usuário acompanhado.</param>
public sealed record FeedUnlock(string Person, int Id, bool Hardcore, DateTime At, string Title, string Description, string Badge, int Points, int GameId, string Game, string GameIcon, string Console)
{
    /// <summary>null se a linha não disser qual é a conquista ou quando saiu.</summary>
    public static FeedUnlock? Parse(JsonElement e) => e.Int("AchievementID") is > 0 and var id && e.Date("Date") is { } at
        ? new("", id, e.Int("HardcoreMode") == 1, at, e.Text("Title"), e.Text("Description"), e.Text("BadgeName"), e.Int("Points"), e.Int("GameID"), e.Text("GameTitle"), e.Text("GameIcon"), e.Text("ConsoleName")) : null;

    /// <summary>A mesma conquista pode sair em softcore e, depois, em hardcore.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Key => $"{Person}|{Id}|{(Hardcore ? 1 : 0)}";
}
