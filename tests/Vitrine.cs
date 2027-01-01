using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CasualNoMore;

namespace CasualNoMore.Tests;

/// <summary>
/// As imagens do README: as telas de verdade, com jogos, pessoas e desenhos inventados aqui. Nada vem da internet nem dos dados de alguém.
/// Só roda com CNM_VITRINE, a pasta em que as imagens ficam:
///   $env:CNM_VITRINE = "$PWD\docs\img"; dotnet test --filter Telas_funcionam
/// </summary>
public partial class UiTests
{
    static void Showcase(string folder)
    {
        Directory.CreateDirectory(folder);
        (HelpTip.Invisible, Motion.Forced, ScreenGuard.Ask) = (true, false, _ => 0);
        Lang.Use("pt");
        // sempre quatro e vinte da tarde: as horas nas telas não dependem de quando isto roda
        Later = DateTime.Now.Date.AddHours(16).AddMinutes(20) - DateTime.Now;
        using var temp = new TempFolder();
        var site = new ShowSite(() => DateTime.UtcNow + Later);
        var settings = new Settings(temp.Path) { Data = { Sound = false, Username = ShowSite.User, Background = "black" } };
        (settings.Data.Play.Open, settings.Data.Play.AutoOpen) = (false, false);
        Theme.Use(settings.Data);
        var watcher = new Watcher(new ApiClient(ShowSite.User, FakeSite.Key, site), settings.Data);
        var window = Show(new MainWindow(watcher, settings, new ImageCache(Path.Combine(temp.Path, "img"), site), () => DateTime.UtcNow + Later, Player) { Beep = () => { }, Maximize = () => { }, NewTray = () => Tray, ShowNative = _ => { } });
        var (model, play) = ((MainViewModel)window.DataContext, window.Play);

        void Shoot(Window of, string name, int edge = 8)
        {
            Pause(450); // as imagens chegam uma a uma
            var whole = Capture(of);
            var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(new CroppedBitmap(whole, new(edge, 1, whole.PixelWidth - 2 * edge, whole.PixelHeight - 1 - edge))) } };
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }
        void Size(int w, int h) { (window.Width, window.Height) = (w, h); Pause(120); }
        void Press(DependencyObject root, string name)
        {
            var button = FindAll<ButtonBase>(root).First(b => b.Name == name && b.IsVisible);
            if (button is ToggleButton toggle) toggle.IsChecked = true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(80);
        }
        void Dress(string skin, string back) { (settings.Data.Skin, settings.Data.SiteBackground) = (skin, back); Theme.Sync(); Pause(150); }
        void Win(int id) { site.Win(id); _ = watcher.RefreshAsync(); Wait(() => model.Find(id) is { Unlocked: true }); Pause(60); }

        // ---------- Jogando: uma sessão em andamento ----------
        Size(1600, 960);
        Wait(() => model.Rows.Count > 0);
        PlayView.Pace = 0.01;
        window.ShowPlay(true);
        Wait(() => play.State == PlayState.Focus);
        foreach (var won in new[] { 0, 11, 0, 12, 0, 14 }) // joga por quase uma hora e ganha três
        {
            Later += TimeSpan.FromMinutes(9);
            site.Seen = DateTime.UtcNow + Later;
            _ = watcher.RefreshAsync();
            Pause(60);
            if (won > 0) Win(won);
            play.Tick();
        }
        Pause(400);
        Later += TimeSpan.FromMinutes(2);
        Wait(() => FindAll<TextBlock>(window).Any(t => t.IsVisible && t.Text.Contains("martelo de dia")));
        Shoot(window, "jogando");
        Size(800, 452);
        Shoot(window, "jogando-pequena");

        // ---------- Lista: acabou de ganhar uma ----------
        Size(1360, 860);
        window.ShowPlay(false);
        foreach (var id in new[] { 15, 19, 24 }) model.TogglePin(model.Find(id)!);
        Win(16);
        Wait(() => model.Banner != "");
        Shoot(window, "lista");

        // ---------- o set inteiro ----------
        PlayView.Pace = 0.25;
        window.ShowPlay(true);
        Size(1600, 900);
        model.FollowCurrent = false;
        _ = watcher.WatchAsync(2);
        Wait(() => model.GameTitle == "Cavaleiro de Areia");
        Win(236);
        Wait(() => ((UIElement)((PlayView)window.FindName("PlayArea")).FindName("Moment")).IsVisible);
        Shoot(window, "masterizado");
        PlayView.Pace = 0.01;
        window.ShowPlay(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.GameTitle == "A Torre de Âmbar");
        model.FollowCurrent = true;
        Size(1360, 860);
        Later += TimeSpan.FromMinutes(20); // o aviso sai, e a sessão acaba
        site.Seen = null;
        play.Tick();

        // ---------- Coleção ----------
        var shelf = (CollectionView)window.FindName("CollectionArea");
        Press(window, "TabCollection");
        Wait(() => window.Collection.IsReady);
        Pause(200);
        var rows = (ListBox)shelf.FindName("Rows");
        Click(FindAll<Grid>(rows).First(g => g.Name == "Whole" && ((CollectionView.Item)g.DataContext).Id == 2), Mouse.MouseUpEvent);
        Wait(() => rows.Items.OfType<CollectionView.Item>().First(i => i.Id == 2).Details is { Badges.Count: 36 });
        Shoot(window, "colecao");
        Dress(Skin.Site, "dark");
        Shoot(window, "tema-site");
        Dress(Skin.Site, "light");
        Shoot(window, "tema-site-claro");
        Dress(Skin.App, "windows");
        Escape(window);
        Press(shelf, "View_shelf");
        FindAll<Button>(shelf).First(b => b.DataContext is CollectionView.Item { Id: 2 } && b.IsVisible).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Shoot(window, "colecao-estante");
        Press(shelf, "View_timeline");
        Shoot(window, "colecao-tempo");

        // ---------- Quero jogar ----------
        Press(window, "TabWant");
        Wait(() => window.Want.Games != null);
        for (var i = 0; i < 40; i++) { Later += TimeSpan.FromSeconds(2); window.Want.Tick(); Pause(8); }
        Size(1360, 1024);
        ((ListBox)((WantView)window.FindName("WantArea")).FindName("Rows")).SelectedIndex = 2;
        for (var i = 0; i < 4; i++) { Later += TimeSpan.FromSeconds(1); window.Want.Tick(); Pause(30); }
        Pause(300);
        Shoot(window, "quero-jogar");
        Size(1360, 860);

        // ---------- Mural ----------
        Press(window, "TabFeed");
        for (var i = 0; i < 30; i++) { Later += TimeSpan.FromSeconds(2); window.Feed.Tick(); Pause(8); }
        Pause(300);
        Shoot(window, "mural");

        // ---------- perfil e configurações ----------
        Press(window, "UserArea");
        Wait(() => ((ItemsControl)((ProfileView)window.FindName("ProfileArea")).FindName("Near")).Items.Count > 2);
        Shoot(window, "perfil");
        var options = Show(new SettingsWindow(settings, new(settings, new FakePlayer())));
        Shoot(options, "configuracoes");
        options.Close();
        window.Close();
    }
}

/// <summary>Um RetroAchievements inventado, com as respostas e as imagens de que as telas precisam.</summary>
sealed class ShowSite(Func<DateTime> clock) : HttpMessageHandler
{
    public const string User = "Lumen";
    public DateTime? Seen { get; set; }
    readonly DateTime _start = clock();
    readonly Dictionary<int, DateTime> _won = [];
    public void Win(int id) => _won[id] = clock();

    static string At(DateTime? at) => at?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";

    // ---------- o jogo de agora ----------

    sealed record Feat(int Id, string Title, string Text, int Points, double All, double Hard, double Hours, string Type = "");
    static readonly Feat[] Tower =
    [
        new(1, "Primeiros passos", "Saia do vilarejo pela primeira vez", 3, 91, 84, 0.3, "progression"), new(2, "Lanterna acesa", "Encontre a lanterna na casa do moinho", 3, 86.4, 78, 0.7),
        new(3, "O portão do norte", "Abra o portão da estrada velha", 5, 81.2, 72.5, 1.2, "progression"), new(4, "Bom de conversa", "Fale com todos os moradores", 5, 64.8, 51.3, 1.6),
        new(5, "Maré baixa", "Atravesse a praia antes do anoitecer", 5, 60.1, 47.9, 2.1), new(6, "A dama do lago", "Vença a guardiã do primeiro selo", 10, 71.3, 60.2, 2.8, "progression"),
        new(7, "Colheita", "Junte dez frutas-sol", 5, 48.6, 35.7, 3.3), new(8, "Sem ser visto", "Passe pelo acampamento sem nenhum alarme", 10, 39.5, 28.1, 3.9),
        new(9, "Cartas antigas", "Leia as cinco cartas do faroleiro", 5, 44.2, 31, 4.4), new(10, "O segundo selo", "Vença o gigante de pedra", 10, 58.9, 46.8, 4.9, "progression"),
        new(11, "Corda bamba", "Cruze o desfiladeiro sem cair", 5, 42.7, 30.4, 5.3), new(12, "Amigo fiel", "Alimente o lobo três vezes", 5, 37.1, 26.9, 5.6),
        new(13, "Mãos de ferro", "Melhore a espada pela primeira vez", 5, 51.6, 39.2, 5.9), new(14, "Antes da ponte cair", "Pegue o amuleto da ponte antes de vencer o chefe", 10, 34.3, 20.8, 6.1, "missable"),
        new(15, "O martelo do ferreiro", "Devolva o martelo antes de atravessar a ponte", 10, 21.4, 12.6, 6.9, "missable"), new(16, "A chave do porão", "Ache a passagem atrás da estante", 10, 29.8, 18.3, 7.3),
        new(17, "Ninguém para trás", "Chegue ao capítulo 5 com todos os aliados vivos", 25, 8.3, 4.1, 7.9, "missable"), new(18, "Cartógrafo", "Revele o mapa inteiro", 10, 17.9, 9.6, 8.6),
        new(19, "O olho da torre", "Veja o nascer do sol do último andar", 10, 26.2, 15.5, 9.2), new(20, "Três sinos", "Toque os três sinos na ordem certa", 10, 19.4, 11.2, 9.8),
        new(21, "Velocista", "Termine o capítulo 3 em menos de dez minutos", 25, 6.7, 3.2, 10.5), new(22, "O último selo", "Vença o rei de âmbar", 25, 33.6, 22.4, 11.4, "progression"),
        new(23, "Colecionador", "Encontre todas as relíquias", 25, 3.8, 1.7, 13.2), new(24, "Fim da jornada", "Termine o jogo no modo difícil", 50, 2.1, 0.8, 14.5, "win_condition"),
    ];
    static readonly string[] Knight = "Areia nos olhos|O oásis|Duelo ao meio-dia|Sede|Miragem|A caravana|Espada curva|Tempestade|Ruínas|O escorpião|Meia-lua|Poço seco|Três luas|Cavalo de vento|O mercador|Vidro|Sem sombra|Pergaminho|Dunas|Rei das dunas|Fortaleza|Água|Estrelas|O guia|Silêncio|Ouro velho|Tapete|Falcão|Muralha|O eclipse|Serpente|Bússola|Última noite|Trono|Coroa de sal|Cavaleiro de areia".Split('|');

    IEnumerable<object> Set(int game)
    {
        if (game == 1) return Tower.Select((f, i) => Line(f.Id, f.Title, f.Text, f.Points, f.All, f.Hard, f.Type, f.Id is <= 10 or 13 ? _start.AddDays(-6 + f.Id * 0.55) : null));
        if (game == 2) return Knight.Select((name, i) => Line(201 + i, name, "Uma das 36 conquistas do deserto", i == 35 ? 25 : 5, 62 - i * 1.5, 41 - i * 1.1, "", i < 35 ? _start.AddDays(-9 + i * 0.16) : null));
        return [];
    }

    object Line(int id, string title, string text, int points, double all, double hard, string type, DateTime? had)
    {
        var at = At(_won.TryGetValue(id, out var now) ? now : had);
        return new { ID = id, Title = title, Description = text, Points = points, BadgeName = (1000 + id).ToString(), DisplayOrder = id, NumAwarded = (int)(all * 50), NumAwardedHardcore = (int)(hard * 50), type = type == "" ? null : type, DateEarned = at == "" ? null : at, DateEarnedHardcore = at == "" ? null : at };
    }

    // ---------- os outros jogos ----------

    /// <summary>Na ordem em que foram jogados, dos mais novos para os mais antigos.</summary>
    static readonly (string Name, string Console)[] Shelf =
    [
        ("A Torre de Âmbar", "PlayStation 2"), ("Cavaleiro de Areia", "SNES/Super Famicom"), ("Corrida do Deserto", "Nintendo 64"), ("Reino de Vidro [Subset - Relíquias]", "SNES/Super Famicom"), ("Estrela Perdida", "Mega Drive/Genesis"),
        ("Noite na Estação", "PlayStation"), ("Mestre das Runas", "Game Boy Advance"), ("Ilha do Farol", "Nintendo 64"), ("Piratas do Norte", "Dreamcast"), ("Reino de Vidro", "SNES/Super Famicom"),
        ("Vila dos Ventos", "GameCube"), ("Circo das Sombras", "PlayStation"), ("Trilha da Serra", "Game Boy Advance"), ("Capitão Maré", "PlayStation 2"), ("Motor Azul", "PlayStation"), ("Lanterna Mágica", "GameCube"), ("Dragão de Bolso", "SNES/Super Famicom"),
        ("Vale dos Ecos", "PlayStation"), ("Cidade Suspensa", "PlayStation 2"), ("Trovão Noturno", "Mega Drive/Genesis"), ("Kart do Pomar", "Nintendo 64"), ("Floresta de Néon", "SNES/Super Famicom"), ("Detetive Grilo", "PlayStation"), ("Ondas de Rádio", "Dreamcast"),
        ("Jardim Secreto", "Game Boy Advance"), ("Os Três Sinos", "SNES/Super Famicom"), ("Guardiões do Recife", "PlayStation 2"), ("Radar 77", "PlayStation"), ("Montanha Oca", "Nintendo 64"), ("Esquadrão Âmbar", "Mega Drive/Genesis"), ("Safári de Prata", "GameCube"),
        ("Domador de Nuvens", "PlayStation"), ("Ninja do Telhado", "SNES/Super Famicom"), ("Rally da Chuva", "PlayStation 2"), ("Zé Foguete", "Nintendo 64"), ("Mini Magos", "Game Boy Advance"), ("Mansão do Relógio", "PlayStation"), ("Raposa Veloz", "Mega Drive/Genesis"),
        ("Skate na Lua", "Dreamcast"), ("Samurai de Papel", "PlayStation 2"), ("Planeta Geleia", "SNES/Super Famicom"), ("Pátio dos Robôs", "PlayStation"), ("Caverna Musical", "Nintendo 64"), ("Pinguins em Fuga", "GameCube"), ("Moinho Encantado", "SNES/Super Famicom"),
        ("Fábrica de Brinquedos", "PlayStation"), ("Estação Polar", "PlayStation 2"), ("Torneio de Pipas", "Nintendo 64"), ("Oficina do Tonho", "Mega Drive/Genesis"), ("Bolso Cheio", "Game Boy Advance"), ("Orquestra Perdida", "GameCube"), ("Forja Antiga", "PlayStation"),
        ("Bola na Trave", "PlayStation 2"), ("Turma do Quintal", "PlayStation"), ("Porta de Prata", "Mega Drive/Genesis"), ("Farol Cego", "SNES/Super Famicom"),
    ];

    IEnumerable<object> Progress() => Shelf.Select((g, i) =>
    {
        var id = i + 1;
        var days = i < 2 ? i * 0.9 : 1.5 + Math.Pow(i - 1, 1.72) * 2.1;
        var at = At(clock().AddDays(-days));
        var total = id == 1 ? 24 : id == 2 ? 36 : 18 + i * 37 % 47;
        var (have, award) = id switch { 1 => (11 + _won.Keys.Count(k => k <= 24), null), 3 => (total - 3, "beaten-hardcore"), 4 => (4, null), 7 => (total - 6, null), 9 => (total - 8, "beaten-hardcore"), 19 => (total - 9, "beaten-hardcore"), 5 => (total - 3, "mastered"), _ => (total, "mastered") };
        return (object)new { GameID = id, Title = g.Name, ImageIcon = $"/Images/{id:000000}.png", ConsoleName = g.Console, MaxPossible = total, NumAwarded = have, NumAwardedHardcore = have, MostRecentAwardedDate = at, HighestAwardKind = award, HighestAwardDate = award == null ? null : at };
    });

    sealed record Wish(string Name, string Console, int Points, int Set, double Mastery, double Beat, int Players, int Missable, double Hard);
    static readonly Wish[] Wishes =
    [
        new("Légua", "Master System", 150, 15, 1.8, 1.1, 1260, 0, 2), new("Garimpo", "Game Boy", 180, 18, 2.2, 1.4, 2977, 0, 3), new("Farol do Sul", "Game Boy Advance", 275, 22, 3.4, 2.1, 4025, 0, 2), new("Noventa Segundos", "Arcade", 300, 20, 4.7, 0.6, 3301, 0, 9),
        new("Bigorna Azul", "Mega Drive/Genesis", 400, 28, 6.5, 3.2, 5230, 0, 4), new("Maré Alta", "Game Boy Color", 310, 27, 8.1, 4.6, 1214, 0, 3), new("Couraça", "SNES/Super Famicom", 450, 36, 9.2, 5.1, 6118, 0, 3), new("Hotel Vésper", "PlayStation 2", 470, 40, 12, 7.5, 2210, 5, 7),
        new("Deriva", "Dreamcast", 385, 31, 14, 8.4, 640, 1, 5), new("Jardim Vertical", "Nintendo 64", 420, 34, 16, 9.8, 3488, 0, 4), new("Fio de Prata", "SNES/Super Famicom", 600, 52, 19, 12, 4100, 3, 3), new("Ciclo da Maré", "Nintendo DS", 500, 45, 27, 22, 950, 2, 6), new("Atlas de Cinzas", "PlayStation 2", 755, 62, 48, 31, 1890, 12, 8),
    ];

    // ---------- as pessoas ----------

    static readonly (string Name, int Points)[] Friends = [("Exploradora", 31450), ("TorreAlta", 18200), ("Marujo", 9870), ("Pixel_Rosa", 7420), ("Zeca77", 5105), ("NoiteClara", 2980)];
    static readonly (int Who, double Hours, string Title, string Text, int Points, int Game)[] Wall =
    [
        (0, 0.3, "Sem olhar para trás", "Atravesse a ponte de corda sem parar", 5, 8), (0, 0.7, "Guardiã do farol", "Acenda as quatro lanternas da ilha", 25, 8), (3, 1.9, "Última volta", "Vença a copa sem bater em ninguém", 10, 21), (1, 4.2, "Relojoeira", "Conserte o relógio da mansão", 10, 37),
        (2, 22, "Vento a favor", "Chegue ao porto antes da tempestade", 5, 9), (2, 23, "Tesouro do Norte", "Encontre o baú enterrado", 25, 9), (4, 27, "Nota perfeita", "Termine uma fase sem errar o ritmo", 10, 43), (5, 46, "Três luas", "Veja as três luas no céu do deserto", 5, 2), (1, 49, "Mestre do papel", "Vença o último samurai", 50, 40),
    ];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.RequestUri.Host.StartsWith("media")) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(ShowArt.Of(path)) });
        var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
        int Number(string key) => int.Parse(query[key] ?? "0");
        object Page(IEnumerable<object> all) { var list = all.ToList(); var part = list.Skip(Number("o")).Take(Number("c")).ToList(); return new { Count = part.Count, Total = list.Count, Results = part }; }
        object body = path.Split("API_")[^1].Replace(".php", "") switch
        {
            "GetUserProfile" or "GetUserSummary" => new { User, UserPic = $"/UserPic/{User}.png", LastGameID = 1, RichPresenceMsg = "Capítulo 3, subindo a torre", RichPresenceMsgDate = Seen == null ? null : At(Seen), TotalPoints = 12480, TotalSoftcorePoints = 0, Rank = 4210, TotalRanked = 98300, MemberSince = "2019-03-05 12:00:00", Motto = "Termino tudo o que começo" },
            "GetGameInfoAndUserProgress" => new { ID = Number("g"), Title = Shelf[Number("g") - 1].Name, ConsoleName = Shelf[Number("g") - 1].Console.Split('/')[0], ImageIcon = $"/Images/{Number("g"):000000}.png", ImageIngame = "/Images/900001.png", NumDistinctPlayers = 5000, UserTotalPlaytime = Number("g") == 1 ? 22320 : 34920,
                Achievements = Set(Number("g")).ToDictionary(a => a.GetType().GetProperty("ID")!.GetValue(a)!.ToString()!) },
            "GetUserRecentAchievements" => _won.Select(w => new { AchievementID = w.Key, HardcoreMode = 1, Date = At(w.Value) }).ToList(),
            "GetComments" => Page(Number("i") == 15 ? [Said("Exploradora", 12, "O ferreiro só aceita o martelo de dia. À noite, a porta da forja fica trancada."), Said("TorreAlta", 60, "Dá para pegar na primeira visita à forja, atrás dos barris."), Said("Marujo", 109, "Se você cruzar a ponte antes, só começando o capítulo de novo.")] : []),
            "GetUserCompletionProgress" => Page(Progress()),
            "GetUsersIFollow" => Page(Friends.Select((f, i) => new { User = f.Name, ULID = "U" + i, f.Points, PointsSoftcore = 0, IsFollowingMe = true })),
            "GetUserWantToPlayList" => Page(Wishes.Select((w, i) => new { ID = 401 + i, Title = w.Name, ImageIcon = $"/Images/{401 + i:000000}.png", ConsoleID = 1, ConsoleName = w.Console, PointsTotal = w.Points, AchievementsPublished = w.Set })),
            "GetAchievementsEarnedBetween" => Between(query["u"] ?? "", long.Parse(query["f"]!), long.Parse(query["t"]!)),
            "GetGameHashes" => new { Results = Number("i") is > 400 and var wish ? new[] { ("USA, Europe", "nointro", 7), ("Japan", "nointro", 11) }.Select(f => new { MD5 = Md5(wish * f.Item3), Name = $"{Wishes[wish - 401].Name} ({f.Item1}).gba", Labels = new[] { f.Item2 }, PatchUrl = (string?)null }).ToList() : [] },
            "GetGameProgression" when Number("i") == 1 => new { ID = 1, NumDistinctPlayers = 5000, Achievements = Tower.Select(f => new { ID = f.Id, MedianTimeToUnlockHardcore = (int)(f.Hours * 3600), TimesUsedInHardcoreUnlockMedian = 240 }) },
            "GetGameProgression" when Number("i") > 400 => Facts(Wishes[Number("i") - 401]),
            "GetConsoleIDs" => new[] { new { ID = 21, Name = "PlayStation 2" } },
            _ => Array.Empty<int>(),
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body)) });
    }

    object Said(string user, int days, string text) => new { User = user, ULID = "x", Submitted = clock().AddDays(-days).ToString("yyyy-MM-ddTHH:mm:ssZ"), CommentText = text };

    static string Md5(int seed) { var random = new Random(seed); return string.Concat(Enumerable.Range(0, 32).Select(_ => "0123456789abcdef"[random.Next(16)])); }

    static object Facts(Wish w) => new
    {
        NumDistinctPlayers = w.Players, MedianTimeToMaster = (int)(w.Mastery * 3600), TimesUsedInMasteryMedian = 120, MedianTimeToBeatHardcore = (int)(w.Beat * 3600), TimesUsedInHardcoreBeatMedian = 180,
        Achievements = Enumerable.Range(0, w.Set).Select(k => new { ID = k + 1, Points = w.Points / w.Set, TrueRatio = (int)(w.Points / w.Set * (1 + w.Hard / 10 + k / (double)w.Set)), Type = k < w.Missable ? "missable" : null, NumAwarded = (int)Math.Max(6, w.Players / (1.3 + k * w.Hard / 6)), NumAwardedHardcore = 5 }),
    };

    object Between(string who, long from, long to)
    {
        bool In(DateTime at) => new DateTimeOffset(at, TimeSpan.Zero).ToUnixTimeSeconds() is var s && s >= from && s <= to;
        object Row(DateTime at, int id, string title, string text, int points, int game) => new { Date = At(at), HardcoreMode = 1, AchievementID = id, Title = title, Description = text, BadgeName = (1000 + id).ToString(), Points = points, GameID = game, GameTitle = Shelf[game - 1].Name, GameIcon = $"/Images/{game:000000}.png", ConsoleName = Shelf[game - 1].Console };
        if (who.StartsWith('U')) return Wall.Select((w, i) => (w, i)).Where(x => "U" + x.w.Who == who).Select(x => (At: clock().AddHours(-x.w.Hours), x.w, x.i)).Where(x => In(x.At)).OrderBy(x => x.At).Select(x => Row(x.At, 501 + x.i, x.w.Title, x.w.Text, x.w.Points, x.w.Game)).ToList();
        // as da própria pessoa: as de hoje e, para o mapa do perfil, catorze semanas com dias cheios e dias vazios
        var mine = _won.Where(w => w.Key <= 24).Select(w => (At: w.Value, Feat: Tower[w.Key - 1])).Select(w => (w.At, Row: Row(w.At, w.Feat.Id, w.Feat.Title, w.Feat.Text, w.Feat.Points, 1))).ToList();
        var random = new Random(7);
        for (var day = 1; day < 98; day++)
            for (var left = Math.Max(0, random.Next(-6, 14)); left > 0; left--)
                if (clock().AddDays(-day).AddMinutes(-left * 7) is var at) mine.Add((at, Row(at, 600 + day, Knight[(day + left) % 36], "", 5, 2)));
        return mine.Where(m => In(m.At)).OrderBy(m => m.At).Select(m => m.Row).ToList();
    }
}

/// <summary>Os desenhos da vitrine: ícones de jogos, de conquistas e retratos, todos feitos aqui.</summary>
static class ShowArt
{
    static readonly string[] Glyphs =
    [
        "M7,21 V8 H17 V21 M7,8 V4 H9 V6 H11 V4 H13 V6 H15 V4 H17 V8 M11,21 V16 H13 V21", "M12,3 L20,6 V12 C20,17 16.5,20 12,21 C7.5,20 4,17 4,12 V6 Z", "M12,3 L14.6,9 21,9.6 16.2,13.9 17.6,20.3 12,17 6.4,20.3 7.8,13.9 3,9.6 9.4,9 Z",
        "M3,14 C6,8 9,8 12,14 C15,20 18,20 21,14", "M12,3 L20,9 12,21 4,9 Z M4,9 H20 M12,3 L9,9 12,21 15,9 Z", "M4,18 H20 L21,7 16,11 12,5 8,11 3,7 Z", "M20,4 L11,13 M20,4 H16 M20,4 V8 M7,13 L11,17 M9,15 L4,20",
        "M12,21 C7,17 4,13.5 4,9.5 A4,4 0 0 1 12,8 A4,4 0 0 1 20,9.5 C20,13.5 17,17 12,21 Z", "M12,3 C15,8 18,10 18,14.5 A6,6 0 0 1 6,14.5 C6,12 8,11 9,8 C10,10 11,10.5 12,10 C13,8 12,5 12,3 Z", "M13,2 L5,14 H11 L10,22 19,9 H13 Z",
        "M4,18 L9,8 13,14 16,10 21,18 Z M15,5 A2,2 0 1 0 15,5.1", "M12,4 V20 M12,20 C7,20 4,17 4,13 M12,20 C17,20 20,17 20,13 M8,9 H16 M12,4 A1.6,1.6 0 1 0 12,3.9", "M20,14 A8,8 0 1 1 10,4 A7,7 0 0 0 20,14 Z", "M3,13 L5,8 H17 L21,13 V17 H3 Z M7,17 A2,2 0 1 0 7,17.1 M17,17 A2,2 0 1 0 17,17.1",
        "M9,18 V6 L19,4 V16 M9,18 A2.5,2.5 0 1 1 4,18 A2.5,2.5 0 1 1 9,18 M19,16 A2.5,2.5 0 1 1 14,16 A2.5,2.5 0 1 1 19,16", "M8,14 A4,4 0 1 1 11.5,8 L20,8 V12 H17 V15 H14 V12 H11.5 A4,4 0 0 1 8,14 Z", "M5,20 C5,10 10,5 20,4 C20,14 15,19 5,20 Z M5,20 L14,10", "M6,3 H18 M6,21 H18 M7,3 C7,8 17,8 17,12 C17,16 7,16 7,21 M17,3 C17,8 7,8 7,12 C7,16 17,16 17,21",
        "M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 M15.5,8.5 L13.4,13.4 8.5,15.5 10.6,10.6 Z", "M3,12 C6,7 9,5 12,5 C15,5 18,7 21,12 C18,17 15,19 12,19 C9,19 6,17 3,12 M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12", "M5,9 H19 V20 H5 Z M5,13 H19 M12,9 V20 M12,9 C8,9 7,4 9.5,4 C11.5,4 12,7 12,9 C12,7 12.5,4 14.5,4 C17,4 16,9 12,9", "M3,16 C5,19 19,19 21,16 L18,16 12,4 12,16 6,16 Z",
        "M14,4 L20,10 17,13 11,7 Z M12.5,9.5 L4,18 6.5,20.5 15,12", "M6,21 V4 H18 L15,8 18,12 H6", "M8,11 A3,3 0 1 0 8,5 A3,3 0 1 0 8,11 M17,12 A2.5,2.5 0 1 0 17,7 M2,20 C2,16 4.5,14 8,14 C11.5,14 14,16 14,20 M16,15 C19,15 21,16.5 21,20", "M3,6 L9,4 15,6 21,4 V18 L15,20 9,18 3,20 Z M9,4 V18 M15,6 V20", "M6,16 C7,14 7,12 7,10 A5,5 0 0 1 17,10 C17,12 17,14 18,16 Z M10.5,19 A1.8,1.8 0 0 0 13.5,19 M12,3 V5",
    ];
    /// <summary>Qual desenho combina com cada conquista da torre e com os primeiros jogos; os outros seguem uma conta qualquer.</summary>
    static readonly int[] OfTower = [23, 8, 1, 24, 3, 7, 16, 19, 25, 5, 10, 7, 6, 4, 22, 15, 24, 25, 0, 26, 9, 5, 2, 20], OfGames = [0, 1, 13, 4, 2, 12, 9, 10, 21, 6, 16, 19, 10, 11, 13, 8, 8, 10, 0, 9, 13, 16, 19, 14, 16, 26, 3, 18, 10, 2, 7];
    static int GlyphOf(int badge) => badge is > 1000 and <= 1024 ? OfTower[badge - 1001] : badge * 3 + badge / 7;
    static readonly (string Top, string Low)[] Skies =
    [
        ("#F6A65A", "#B0413E"), ("#5B8DEF", "#243B7A"), ("#43B88C", "#14532D"), ("#9F6BE8", "#3B1F6B"), ("#F472B6", "#831843"), ("#38BDF8", "#0E4A6E"), ("#FACC15", "#92400E"), ("#FB7185", "#4C1D3D"), ("#2DD4BF", "#134E4A"), ("#A3E635", "#365314"), ("#94A3B8", "#1E293B"), ("#FB923C", "#7C2D12"), ("#818CF8", "#1E1B4B"),
    ];

    public static byte[] Of(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (path.StartsWith("/UserPic/")) return Draw(96, d => Face(d, name.Sum(c => c)));
        var locked = name.EndsWith("_lock");
        var number = int.Parse(name.Replace("_lock", ""));
        if (number == 900001) return Draw(320, d => Scene(d, 320, 0, 0));
        return path.StartsWith("/Images/") ? Draw(96, d => { Scene(d, 96, number * 5 + 1, number == 1 ? 6 : number * 7 + 3); Mark(d, number <= OfGames.Length ? OfGames[number - 1] : number * 5, 96, 0.6, Brushes.White); }) : Draw(64, d => Badge(d, number, locked));
    }

    static Color Tint(string top, double dark = 1) { var c = (Color)ColorConverter.ConvertFromString(top); return Color.FromRgb((byte)(c.R * dark), (byte)(c.G * dark), (byte)(c.B * dark)); }

    /// <summary>Um céu, um sol e duas serras.</summary>
    static void Scene(DrawingContext d, double side, int seed, int sky)
    {
        var (top, low) = Skies[sky % Skies.Length];
        d.DrawRectangle(new LinearGradientBrush(Tint(top), Tint(low), 90), null, new(0, 0, side, side));
        d.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null, new(side * (0.25 + seed % 5 * 0.13), side * 0.3), side * 0.17, side * 0.17);
        foreach (var (height, dark, step) in new[] { (0.62, 0.75, 1.9), (0.78, 0.5, 2.7) })
        {
            var hill = new StreamGeometry();
            using (var pen = hill.Open())
            {
                pen.BeginFigure(new(0, side), true, true);
                for (var x = 0; x <= 16; x++) pen.LineTo(new(side * x / 16, side * (height + 0.07 * Math.Sin(seed + x * step / 3) + 0.05 * Math.Sin(seed * 2 + x * step / 1.4))), true, true);
                pen.LineTo(new(side, side), true, true);
            }
            d.DrawGeometry(new SolidColorBrush(Tint(low, dark)), null, hill);
        }
    }

    static void Mark(DrawingContext d, int which, double side, double part, Brush ink)
    {
        var shape = Geometry.Parse(Glyphs[which % Glyphs.Length]);
        var scale = side * part / 24;
        foreach (var (shift, brush) in new[] { (side * 0.022, (Brush)new SolidColorBrush(Color.FromArgb(110, 0, 0, 0))), (0.0, ink) })
        {
            d.PushTransform(new MatrixTransform(scale, 0, 0, scale, side * (1 - part) / 2 + shift, side * (1 - part) / 2 + shift));
            d.DrawGeometry(null, new Pen(brush, 1.9) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, shape);
            d.Pop();
        }
    }

    static void Badge(DrawingContext d, int number, bool locked)
    {
        var (top, low) = locked ? ("#8A8A8A", "#3A3A3A") : Skies[(number * 5 + number / 13) % Skies.Length];
        d.DrawRectangle(new RadialGradientBrush(Tint(top), Tint(low)) { RadiusX = 0.75, RadiusY = 0.75 }, null, new(0, 0, 64, 64));
        Mark(d, GlyphOf(number), 64, 0.62, locked ? new SolidColorBrush(Color.FromRgb(205, 205, 205)) : Brushes.White);
    }

    static void Face(DrawingContext d, int seed)
    {
        string[] skins = ["#F3C9A0", "#E0A878", "#C68A5C", "#8D5A3A"], hairs = ["#3A2A20", "#7A4A20", "#1E1A2A", "#B5482E", "#D9B36A"];
        var (top, low) = Skies[seed % Skies.Length];
        Brush Fill(string color) => new SolidColorBrush(Tint(color));
        d.DrawRectangle(new LinearGradientBrush(Tint(top), Tint(low), 90), null, new(0, 0, 96, 96));
        d.DrawEllipse(Fill(Skies[(seed * 3 + 4) % Skies.Length].Top), null, new(48, 104), 36, 40);
        d.DrawEllipse(Fill(hairs[seed % 5]), null, new(48, 38), 23, 24);
        d.DrawEllipse(Fill(skins[seed / 3 % 4]), null, new(48, 44), 18, 20);
        d.DrawGeometry(Fill(hairs[seed % 5]), null, Geometry.Parse(seed % 2 == 0 ? "M28,40 C30,18 66,18 68,40 C60,30 40,30 28,40 Z" : "M27,44 C26,14 70,14 69,44 C62,34 54,28 46,30 C38,31 31,36 27,44 Z"));
        foreach (var x in new[] { 41, 55 }) d.DrawEllipse(Brushes.Black, null, new(x, 46), 2.1, 2.6);
        d.DrawGeometry(null, new Pen(Brushes.Black, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse("M42,54 C45,58 51,58 54,54"));
    }

    static byte[] Draw(int side, Action<DrawingContext> paint)
    {
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen()) { d.PushClip(new RectangleGeometry(new(0, 0, side, side))); paint(d); }
        var image = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        using var file = new MemoryStream();
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } }.Save(file);
        return file.ToArray();
    }
}
