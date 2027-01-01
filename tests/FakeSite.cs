using System.Net;
using System.Text.Json;
using System.Web;
using CasualNoMore;

namespace CasualNoMore.Tests;

/// <summary>Imita a Web API em memória; nada vai à internet.</summary>
sealed class FakeSite : HttpMessageHandler
{
    public const string Key = "chave+de/teste&1";
    public List<string> Calls { get; } = [];
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public bool Offline { get; set; }
    public Action<string>? OnCall { get; set; }
    public int LastGame { get; set; } = 1;
    /// <summary>A atividade informada pelo emulador, e quando; sem data, o site não diz.</summary>
    public string Presence { get; set; } = "Capítulo 2, explorando a torre";
    public DateTime? Seen { get; set; }
    public int Playtime { get; set; }
    public string Art { get; set; } = "";
    /// <summary>O nome dos jogos, se um teste quiser outro.</summary>
    public string Title { get; set; } = "";
    /// <summary>Outro usuário que o site conhece, com o que ele já ganhou em qualquer jogo.</summary>
    public string Friend { get; set; } = "";
    public HashSet<int> FriendEarned { get; } = [];
    public List<string> UsersAsked { get; } = [];
    public int? Rank { get; set; } = 4210;
    /// <summary>Os jogos do perfil, com Progressed.</summary>
    public List<object> Progress { get; set; } = [];
    /// <summary>O que o usuário ganhou, em qualquer jogo.</summary>
    public List<(string Date, int Id, bool Hardcore)> Won { get; } = [];
    /// <summary>Uma consulta que dá erro, com as outras funcionando.</summary>
    public string Failing { get; set; } = "";

    /// <summary>A lista Want to Play, com Want. A de Friend é particular, como no site quando os dois não se seguem.</summary>
    public List<object> Wanted { get; set; } = [];
    public static object Want(int id, string title, int points, int achievements, string console = "PlayStation 2") => new
    {
        ID = id, Title = title, ImageIcon = "/Images/085573.png", ConsoleID = 21, ConsoleName = console, PointsTotal = points, AchievementsPublished = achievements,
    };
    /// <summary>Os números de cada jogo; sem eles, o site não conhece o jogo.</summary>
    public Dictionary<int, object> Numbers { get; } = [];
    /// <param name="mastery">Horas até a mastery, e quantos jogadores entraram na conta.</param>
    /// <param name="achievements">RetroPoints, quantos jogadores têm e se é perdível.</param>
    public static object Number((double Hours, int Samples) mastery, (double Hours, int Samples) beat, int players, params (int Retro, int Awarded, bool Missable)[] achievements) => new
    {
        NumDistinctPlayers = players, MedianTimeToMaster = mastery.Hours > 0 ? (int?)(mastery.Hours * 3600) : null, TimesUsedInMasteryMedian = mastery.Samples,
        MedianTimeToBeatHardcore = beat.Hours > 0 ? (int?)(beat.Hours * 3600) : null, TimesUsedInHardcoreBeatMedian = beat.Samples,
        Achievements = achievements.Select((a, i) => new { ID = i + 1, Points = 10, TrueRatio = a.Retro, Type = a.Missable ? "missable" : null, NumAwarded = a.Awarded, NumAwardedHardcore = a.Awarded / 2 }).ToList(),
    };
    /// <summary>Os arquivos que o set de cada jogo aceita, com Hash, e de quais jogos eles foram pedidos.</summary>
    public Dictionary<int, List<object>> Hashes { get; } = [];
    public List<int> HashesAsked { get; } = [];
    /// <summary>Segura a resposta dos hashes até ser liberada.</summary>
    public TaskCompletionSource? HashGate { get; set; }
    public static object Hash(string name, string md5, params string[] labels) => new { MD5 = md5, Name = name, Labels = labels, PatchUrl = (string?)null };
    /// <summary>Quem a conta da chave segue.</summary>
    public List<Followed> Follows { get; } = [];
    public sealed record Win(DateTime At, int Id, bool Hardcore = true, string Title = "", string Description = "", int Points = 10, int Game = 1, string GameTitle = "Jogo de exemplo", string Console = "PlayStation 2");
    /// <summary>O que cada um deles ganhou, pelo Id.</summary>
    public Dictionary<string, List<Win>> WonBy { get; } = [];
    /// <summary>De quem as conquistas foram pedidas, e de quando até quando.</summary>
    public List<(string User, DateTime From, DateTime To)> Periods { get; } = [];
    /// <summary>Quem dá erro ao ser consultado.</summary>
    public HashSet<string> Broken { get; } = [];

    /// <summary>De quais jogos os números foram pedidos, em ordem.</summary>
    public List<int> Asked { get; } = [];

    public static object Progressed(int id, string title, int earned, int total, string? award = null, string? awardDate = null, string console = "PlayStation 2", string last = "2026-12-01T02:52:34+00:00") => new
    {
        GameID = id, Title = title, ImageIcon = "/Images/085573.png", ConsoleName = console, MaxPossible = total, NumAwarded = Math.Max(1, earned), NumAwardedHardcore = earned,
        MostRecentAwardedDate = last, HighestAwardKind = award, HighestAwardDate = awardDate,
    };
    /// <summary>Segura a resposta dos tempos típicos.</summary>
    public TaskCompletionSource? Gate { get; set; }
    /// <summary>Conquista, segundos até ela sair e quantos entraram na conta.</summary>
    public List<(int Id, int Seconds, int Samples)> Times { get; set; } = [];
    public List<object> Recent { get; } = [];
    public Dictionary<int, List<object>> Comments { get; } = [];
    public List<string> CommentQueries { get; } = [];
    public Dictionary<int, TaskCompletionSource> Gates { get; } = [];
    public Dictionary<int, List<Dictionary<string, object?>>> Games { get; } = new()
    {
        [1] = [Item(1, hardcore: "2024-01-01 10:00:00"), Item(2), Item(3, type: "missable"), Item(4, softcore: "2024-01-02 10:00:00")],
        [2] = [Item(20)],
        [3] = [],
    };

    public static Dictionary<string, object?> Item(int id, string? type = null, string? hardcore = null, string? softcore = null,
        string? title = null, string? description = null, int points = 5, int awarded = 40, int awardedHardcore = 20) => new()
    {
        ["ID"] = id, ["Title"] = title ?? $"Conquista {id}", ["Description"] = description ?? $"Tarefa {id}", ["Points"] = points,
        ["BadgeName"] = "00136", ["DisplayOrder"] = id, ["NumAwarded"] = awarded, ["NumAwardedHardcore"] = awardedHardcore,
        ["type"] = type, ["DateEarned"] = softcore ?? hardcore, ["DateEarnedHardcore"] = hardcore,
    };

    public static object Comment(string user, string text, string date = "2024-07-31T11:22:23.000000Z") =>
        new { User = user, ULID = "x", Submitted = date, CommentText = text };

    public void Unlock(int id, bool hardcore = true) => Recent.Add(new
    {
        AchievementID = id, HardcoreMode = hardcore ? 1 : 0, Date = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
    });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // Sem trocar de thread: o Watcher é de uma thread só, como no app. Para atrasar uma resposta, use Gates.
        if (Offline) throw new HttpRequestException("falha em " + request.RequestUri);
        var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
        var name = request.RequestUri.AbsolutePath.Split("API_")[^1].Replace(".php", "");
        lock (Calls) Calls.Add(name);
        OnCall?.Invoke(name);
        if (query["y"] != Key) return new(HttpStatusCode.Unauthorized);
        if (name == Failing) return new(HttpStatusCode.ServiceUnavailable);
        if (Status != HttpStatusCode.OK)
        {
            var error = new HttpResponseMessage(Status);
            if (Status == HttpStatusCode.TooManyRequests) error.Headers.RetryAfter = new(TimeSpan.FromSeconds(77));
            return error;
        }
        var asked = query["u"] ?? "";
        if (asked != "") lock (UsersAsked) UsersAsked.Add(asked);
        var friend = Friend != "" && asked.Equals(Friend, StringComparison.OrdinalIgnoreCase);
        var follow = Follows.Find(f => f.Id == asked);
        if (Broken.Contains(asked)) return new(HttpStatusCode.ServiceUnavailable);
        if (asked != "" && !friend && follow == null && !asked.Equals("jogador", StringComparison.OrdinalIgnoreCase)) return new(HttpStatusCode.NotFound);
        object body;
        switch (name)
        {
            case "GetUserProfile" or "GetUserSummary":
                body = new { User = friend ? Friend : "Jogador", UserPic = "", LastGameID = LastGame, RichPresenceMsg = Presence, RichPresenceMsgDate = name == "GetUserSummary" ? Seen?.ToString("yyyy-MM-dd HH:mm:ss") : null, TotalPoints = friend ? "77" : "1240", TotalSoftcorePoints = 0,
                    Rank, TotalRanked = 98300, MemberSince = "2019-03-05 12:00:00", Motto = friend ? "" : "Termino tudo o que começo" };
                break;
            case "GetGameInfoAndUserProgress":
                var id = int.Parse(query["g"]!);
                if (Gates.TryGetValue(id, out var gate)) await gate.Task;
                var set = !friend ? Games[id] : Games[id].Select(a => new Dictionary<string, object?>(a) { ["DateEarned"] = null, ["DateEarnedHardcore"] = FriendEarned.Contains((int)a["ID"]!) ? "2025-01-01 10:00:00" : null }).ToList();
                object items = set.Count == 0 ? Array.Empty<int>() : set.ToDictionary(a => a["ID"]!.ToString()!);
                body = new { ID = id, Title = Title != "" ? Title : $"Jogo de exemplo {id}", ConsoleName = "PlayStation 2", ImageIcon = "", ImageIngame = Art, NumDistinctPlayers = 100, UserTotalPlaytime = Playtime, Achievements = items };
                break;
            case "GetUserRecentAchievements": body = friend ? [] : Recent; break;
            case "GetComments":
                CommentQueries.Add(request.RequestUri.Query.Split("&y=")[0]);
                var all = Comments.GetValueOrDefault(int.Parse(query["i"]!)) ?? [];
                var slice = all.Skip(int.Parse(query["o"]!)).Take(int.Parse(query["c"]!)).ToList();
                body = new { Count = slice.Count, Total = all.Count, Results = slice };
                break;
            case "GetUserCompletionProgress":
                var part = Progress.Skip(int.Parse(query["o"]!)).Take(int.Parse(query["c"]!)).ToList();
                body = new { Count = part.Count, Total = Progress.Count, Results = part };
                break;
            case "GetUsersIFollow":
                var known = Follows.Skip(int.Parse(query["o"]!)).Take(int.Parse(query["c"]!)).Select(f => new { f.User, ULID = f.Id, f.Points, PointsSoftcore = f.Softcore, IsFollowingMe = false }).ToList();
                body = new { Count = known.Count, Total = Follows.Count, Results = known };
                break;
            case "GetUserWantToPlayList":
                if (friend) return new(HttpStatusCode.Unauthorized);
                var some = Wanted.Skip(int.Parse(query["o"]!)).Take(int.Parse(query["c"]!)).ToList();
                body = new { Count = some.Count, Total = Wanted.Count, Results = some };
                break;
            case "GetAchievementsEarnedBetween":
                // como o site: no máximo 500, das mais antigas para as mais novas
                DateTime Limit(string key) => DateTimeOffset.FromUnixTimeSeconds(long.Parse(query[key]!)).UtcDateTime;
                Periods.Add((asked, Limit("f"), Limit("t")));
                if (WonBy.TryGetValue(asked, out var wins))
                {
                    body = wins.Where(w => w.At >= Limit("f") && w.At <= Limit("t")).OrderBy(w => w.At).Take(500).Select(w => new { Date = w.At.ToString("yyyy-MM-dd HH:mm:ss"), HardcoreMode = w.Hardcore ? 1 : 0, AchievementID = w.Id,
                        Title = w.Title != "" ? w.Title : $"Conquista {w.Id}", w.Description, BadgeName = "00136", w.Points, GameID = w.Game, w.GameTitle, GameIcon = "/Images/085573.png", ConsoleName = w.Console });
                    break;
                }
                string When(string key) => DateTimeOffset.FromUnixTimeSeconds(long.Parse(query[key]!)).ToString("yyyy-MM-dd HH:mm:ss");
                body = Won.Where(w => string.CompareOrdinal(w.Date, When("f")) >= 0 && string.CompareOrdinal(w.Date, When("t")) <= 0).OrderBy(w => w.Date, StringComparer.Ordinal).Take(500)
                    .Select(w => new { w.Date, HardcoreMode = w.Hardcore ? 1 : 0, AchievementID = w.Id, Title = $"Conquista {w.Id}", BadgeName = "00136", Points = 10, GameTitle = "Jogo de exemplo", GameID = 1 });
                break;
            case "GetGameHashes":
                HashesAsked.Add(int.Parse(query["i"]!));
                if (HashGate != null) await HashGate.Task;
                body = new { Results = Hashes.GetValueOrDefault(int.Parse(query["i"]!)) ?? [] };
                break;
            case "GetGameProgression":
                if (Gate != null) await Gate.Task;
                var about = int.Parse(query["i"]!);
                Asked.Add(about);
                if (Numbers.TryGetValue(about, out var numbers)) { body = numbers; break; }
                if (Numbers.Count > 0) return new(HttpStatusCode.NotFound);
                body = new { ID = int.Parse(query["i"]!), Achievements = Times.Select(t => new { ID = t.Id, MedianTimeToUnlockHardcore = t.Seconds, TimesUsedInHardcoreUnlockMedian = t.Samples }) };
                break;
            case "GetUserRecentlyPlayedGames":
                body = new[] { new { GameID = 2, Title = "Jogo 2", ConsoleName = "GameCube", ImageIcon = "", NumAchieved = 3, NumPossibleAchievements = 10 } };
                break;
            case "GetConsoleIDs": body = new[] { new { ID = 21, Name = "PlayStation 2" }, new { ID = 16, Name = "GameCube" } }; break;
            case "GetGameList": body = new[] { new { ID = 3, Title = "Outro", NumAchievements = 0 }, new { ID = 1, Title = "Aventura", NumAchievements = 4 } }; break;
            default: return new(HttpStatusCode.NotFound);
        }
        return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body)) };
    }
}

sealed class FakeTime : TimeProvider
{
    long _now = 1;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => _now;
    public void Advance(double seconds) => _now += TimeSpan.FromSeconds(seconds).Ticks;
}

sealed class FakeTray : ITray
{
    public event Action? Opened, Exited;
    public List<string> Log { get; } = [];
    /// <summary>Um Windows que recusa o ícone.</summary>
    public bool Broken { get; set; }
    public bool Show(string tip) { if (!Broken) Log.Add("mostra " + tip); return !Broken; }
    public void Hide() => Log.Add("tira");
    public void Say(string text) => Log.Add(text);
    public void Dispose() => Log.Add("fim");
    public void Click() => Opened?.Invoke();
    public void Exit() => Exited?.Invoke();
}

sealed class FakePlayer : ISoundPlayer
{
    public event Action<bool>? Ended;
    public List<string> Log { get; set; } = [];
    public string? File { get; private set; }
    /// <summary>Um Windows sem o tocador.</summary>
    public bool Broken { get; set; }
    public void Play(string file, int volume) { if (Broken) throw new System.Windows.Media.InvalidWmpVersionException(); File = file; Log.Add($"toca {Path.GetExtension(file)} {volume}"); }
    public void SetVolume(int volume) => Log.Add($"volume {volume}");
    public void Stop() { File = null; Log.Add("para"); }
    public void End(bool whole = true) { File = null; Ended?.Invoke(whole); }

    /// <summary>Um WAV de verdade, com um tom baixo.</summary>
    public static byte[] Wave(double seconds)
    {
        const int Rate = 8000;
        var samples = Enumerable.Range(0, (int)(seconds * Rate)).Select(i => (byte)(128 + 4 * Math.Sin(i * 0.2))).ToArray();
        using var file = new MemoryStream();
        using var to = new BinaryWriter(file, System.Text.Encoding.ASCII);
        void Text(string text) => to.Write(System.Text.Encoding.ASCII.GetBytes(text));
        Text("RIFF"); to.Write(36 + samples.Length); Text("WAVEfmt "); to.Write(16); to.Write((short)1); to.Write((short)1); to.Write(Rate); to.Write(Rate); to.Write((short)1); to.Write((short)8);
        Text("data"); to.Write(samples.Length); to.Write(samples);
        to.Flush();
        return file.ToArray();
    }
}

sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("casualnomore").FullName;
    public void Dispose() { try { Directory.Delete(Path, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* ainda em uso por um programa que está fechando */ } }
}
