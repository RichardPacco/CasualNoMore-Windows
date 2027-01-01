using System.Net;
using System.Text.Json;

namespace CasualNoMore;

public enum ApiErrorKind { Auth, RateLimit, NotFound, Network, Server }

/// <summary>As mensagens nunca incluem a URL, que contém a chave.</summary>
public sealed class ApiException(ApiErrorKind kind, string text, TimeSpan retryAfter = default) : Exception
{
    /// <summary>No idioma atual, mesmo se ele mudar depois do erro.</summary>
    public override string Message => Lang.T(text);
    public ApiErrorKind Kind => kind;
    public TimeSpan RetryAfter => retryAfter;
}

public sealed class ApiClient : IDisposable
{
    public const string SiteUrl = "https://retroachievements.org";
    /// <summary>Como o app se identifica ao site.</summary>
    public static readonly string UserAgent = $"CasualNoMore-Windows/{typeof(ApiClient).Assembly.GetName().Version!.ToString(3)}";
    readonly HttpClient _http;
    readonly string _key;
    readonly HttpMessageHandler? _handler;

    public string Username { get; }

    public ApiClient(string username, string key, HttpMessageHandler? handler = null)
    {
        (Username, _key, _handler) = (username, key, handler);
        _http = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        }) { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>A mesma chave, para ver outro usuário: a chave diz quem pergunta, e não de quem são as conquistas.</summary>
    public ApiClient For(string username) => new(username, _key, _handler);

    public Task<Profile> ProfileAsync() => ReadAsync(Profile.Parse, "GetUserProfile", ("u", Username));

    /// <summary>O perfil, com a hora da última atividade informada pelo emulador.</summary>
    public Task<Profile> ActivityAsync() => ReadAsync(Profile.Parse, "GetUserSummary", ("u", Username), ("g", 0), ("a", 0));

    /// <summary>Quanto tempo o jogo e cada conquista costumam levar, e quem já os conseguiu.</summary>
    public Task<Progression> ProgressionAsync(int game) => ReadAsync(Progression.Parse, "GetGameProgression", ("i", game));

    /// <summary>Os arquivos que o set do jogo aceita.</summary>
    public Task<List<GameHash>> HashesAsync(int game) => ReadAsync(GameHash.ParseList, "GetGameHashes", ("i", game));

    /// <summary>A lista "Want to Play". A de outra pessoa só vem se os dois se seguirem; senão, o site recusa como se a chave fosse inválida.</summary>
    public Task<List<WantedGame>> WantToPlayAsync() => PagesAsync(WantedGame.Parse, "GetUserWantToPlayList", ("u", Username));

    /// <summary>Os comentários mais novos de uma conquista, sem buscar todos.</summary>
    public Task<List<Comment>> LatestCommentsAsync(int achievement) => ReadAsync(e => e.Get("Results")?.Items().Select(Comment.Parse).ToList()
        ?? throw new FormatException("Sem Results."), "GetComments", ("t", 2), ("i", achievement), ("c", 25), ("o", 0), ("sort", "-submitted"));

    public Task<Game> GameAsync(int id) =>
        ReadAsync(Game.Parse, "GetGameInfoAndUserProgress", ("u", Username), ("g", id));

    public Task<List<RecentUnlock>> RecentUnlocksAsync(int minutes) =>
        ReadAsync(RecentUnlock.ParseList, "GetUserRecentAchievements", ("u", Username), ("m", minutes));

    /// <summary>Todos os comentários de uma conquista, mais novos primeiro.</summary>
    public Task<List<Comment>> CommentsAsync(int achievement) => PagesAsync(Comment.Parse, "GetComments", ("t", 2), ("i", achievement), ("sort", "-submitted"));

    /// <summary>Todos os jogos em que o usuário ganhou alguma conquista, do mais recente para o mais antigo.</summary>
    public Task<List<GameProgress>> GamesProgressAsync() => PagesAsync(GameProgress.Parse, "GetUserCompletionProgress", ("u", Username));

    /// <summary>O que o usuário ganhou em hardcore nesse período, do mais novo para o mais antigo.</summary>
    public async Task<List<EarnedUnlock>> EarnedSinceAsync(DateTime from, DateTime to) =>
        (await EarnedAsync(Username, from, to, EarnedUnlock.Parse, u => u.Id)).OrderByDescending(u => u.At).ToList();

    /// <summary>Quem a conta da chave segue, com os pontos de cada um.</summary>
    public Task<List<Followed>> FollowingAsync() => PagesAsync(Followed.Parse, "GetUsersIFollow");

    /// <summary>O que alguém ganhou nesse período, em hardcore ou não.</summary>
    /// <param name="user">O nome ou o <see cref="Followed.Id"/>.</param>
    public Task<List<FeedUnlock>> UnlocksAsync(string user, DateTime from, DateTime to) => EarnedAsync(user, from, to, FeedUnlock.Parse, u => u.Key);

    async Task<List<T>> EarnedAsync<T, TKey>(string user, DateTime from, DateTime to, Func<JsonElement, T?> parse, Func<T, TKey> key) where T : class where TKey : notnull
    {
        // o site devolve no máximo 500 linhas, das mais antigas para as mais novas: se vier cheio, continua de onde parou
        const int page = 500, pages = 10;
        var all = new Dictionary<TKey, T>();
        for (var i = 0; i < pages; i++)
        {
            var (rows, last) = await ReadAsync(e => (e.Items().ToList(), e.Items().Select(r => r.Date("Date")).Max()),
                "GetAchievementsEarnedBetween", ("u", user), ("f", new DateTimeOffset(from).ToUnixTimeSeconds()), ("t", new DateTimeOffset(to).ToUnixTimeSeconds()));
            foreach (var row in rows) if (parse(row) is { } one) all[key(one)] = one;
            if (rows.Count < page || last is not { } next || next <= from) break;
            from = next;
        }
        return [.. all.Values];
    }

    public Task<List<GameEntry>> RecentGamesAsync() => ReadAsync(e => e.Items()
        .Select(g => new GameEntry(g.Int("GameID"), g.Text("Title"),
            g.Text("ImageIcon"), g.Int("NumPossibleAchievements"), g.Text("ConsoleName"), g.Int("NumAchievedHardcore"))).ToList(), "GetUserRecentlyPlayedGames", ("u", Username), ("c", 50));

    public Task<List<ConsoleEntry>> ConsolesAsync() => ReadAsync(e => e.Items()
        .Select(c => new ConsoleEntry(c.Int("ID"), c.Text("Name")))
        .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), "GetConsoleIDs", ("a", 1), ("g", 1));

    public Task<List<GameEntry>> GameListAsync(int console) => ReadAsync(e => e.Items()
        .Select(g => new GameEntry(g.Int("ID"), g.Text("Title"), g.Text("ImageIcon"), g.Int("NumAchievements")))
        .OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList(), "GetGameList", ("i", console), ("f", 1));

    /// <summary>Todas as páginas de uma lista.</summary>
    async Task<List<T>> PagesAsync<T>(Func<JsonElement, T> parse, string endpoint, params (string Name, object Value)[] query)
    {
        const int page = 500; // máximo aceito pelo site
        var all = new List<T>();
        while (true)
        {
            var (items, total) = await ReadAsync(e => (e.Get("Results")?.Items().Select(parse).ToList() ?? throw new FormatException("Sem Results."), e.Int("Total")),
                endpoint, [.. query, ("c", page), ("o", all.Count)]);
            all.AddRange(items);
            if (items.Count < page || all.Count >= total) return all;
        }
    }

    async Task<T> ReadAsync<T>(Func<JsonElement, T> parse, string endpoint, params (string Name, object Value)[] query)
    {
        var json = await GetAsync(endpoint, query);
        try { return parse(json); }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException)
        {
            throw new ApiException(ApiErrorKind.Server, "errResponse");
        }
    }

    async Task<JsonElement> GetAsync(string endpoint, (string Name, object Value)[] query)
    {
        var args = string.Join("&", query.Append(("y", _key))
            .Select(q => $"{q.Item1}={Uri.EscapeDataString(q.Item2.ToString()!)}"));
        try
        {
            using var response = await _http.GetAsync($"{SiteUrl}/API/API_{endpoint}.php?{args}");
            switch ((int)response.StatusCode)
            {
                case 401 or 403:
                    throw new ApiException(ApiErrorKind.Auth,
                        "errAuth");
                case 429:
                    throw new ApiException(ApiErrorKind.RateLimit, "errLimit",
                        response.Headers.RetryAfter?.Delta ?? default);
                case 404:
                    throw new ApiException(ApiErrorKind.NotFound, "errNotFound");
                case >= 300:
                    throw new ApiException(ApiErrorKind.Server,
                        "errServer");
            }
            using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
            return document.RootElement.Clone();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException)
        {
            throw new ApiException(ApiErrorKind.Network, "errNetwork");
        }
        catch (JsonException)
        {
            throw new ApiException(ApiErrorKind.Server, "errResponse");
        }
    }

    public void Dispose() => _http.Dispose();
}
