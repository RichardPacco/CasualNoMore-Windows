using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>Leva o que a janela principal já sabe para a moldura do OBS. Não faz nenhuma consulta ao site.</summary>
public sealed class StreamController : Observable, IDisposable
{
    const int MaxRecent = 4;
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly Settings _settings;
    readonly List<(Achievement Achievement, DateTime At)> _recent = [];
    bool _failed;

    public StreamServer Server { get; }
    public StreamOptions Options => _settings.Data.Stream;
    public bool IsRunning => Server.IsRunning;
    /// <summary>A porta estava ocupada (por exemplo, outra janela do app aberta).</summary>
    public bool Failed => _failed;
    public string Address => StreamServer.Address(Options.Port);

    public StreamController(Watcher watcher, MainViewModel model, Settings settings, ImageCache images)
    {
        (_watcher, _model, _settings) = (watcher, model, settings);
        var ui = Dispatcher.CurrentDispatcher;
        // O cache de imagens é da thread da interface; o servidor atende em outras.
        Server = new(path => ui.InvokeAsync(() => images.BytesAsync(path)).Task.Unwrap(), Font);
        model.Refreshed += Publish;
        watcher.Unlocked += OnUnlocked;
        watcher.Mastered += OnMastered;
        Theme.Changed += Publish;
        if (Options.Enabled) Start();
    }

    public void Dispose()
    {
        _model.Refreshed -= Publish;
        _watcher.Unlocked -= OnUnlocked;
        _watcher.Mastered -= OnMastered;
        Theme.Changed -= Publish;
        Server.Dispose();
    }

    public void SetEnabled(bool on)
    {
        Options.Enabled = on;
        _settings.Save();
        if (on) Start(); else Stop();
    }

    /// <summary>Aplica e salva as opções da moldura.</summary>
    public void OptionsChanged()
    {
        _settings.Save();
        _model.EnableHunt(IsRunning && Options.ShowHunting); // também publica
        Publish();
    }

    /// <summary>
    /// Mostra avisos de exemplo, para posicionar tudo no OBS antes da live. Vários saem em sequência, como quando se ganha mais de uma conquista ao mesmo tempo.
    /// O primeiro leva <c>reset</c>: a página recomeça o teste em vez de pôr outro na fila.
    /// </summary>
    public void TestAlert(int count = 1)
    {
        var game = _watcher.Game;
        var samples = game?.Achievements.Values.OrderBy(a => a.Order).ThenBy(a => a.Id).Take(count).ToList() ?? [];
        while (samples.Count < count)
            samples.Add(new Achievement { Id = 0, Title = Lang.T("streamSample"), Description = Lang.T("streamSampleText"), Points = 10, Badge = "00000" });
        for (var i = 0; i < count; i++)
            Server.Alert(Serialize(Describe(samples[i], game?.Players ?? 0, Lang.T("streamTest"), unlocked: true, test: true, reset: i == 0)));
    }

    /// <summary>Mostra a comemoração como se o jogo atual tivesse acabado de ser masterizado.</summary>
    public void TestMastery() => Server.Alert(Serialize(Celebration(_watcher.Game, test: true)));

    void OnMastered(Mastery mastery)
    {
        if (IsRunning) Server.Alert(Serialize(Celebration(_watcher.Game, test: false)));
    }

    static string Count(int total) => total == 1 ? Lang.T("masteryOne") : Lang.T("masteryCount", total);

    object Celebration(Game? game, bool test)
    {
        var all = game?.Achievements.Values.OrderBy(a => a.Order).ThenBy(a => a.Id).ToList() ?? [];
        var total = all.Count > 0 ? all.Count : 40;
        return new
        {
            Mastery = true, Test = test, Reset = test, Full = Options.FullMastery, OnGame = Options.MasteryOnGame,
            Heading = Lang.T("masteryHeading"), Shout = Lang.T("masteryShout"), Title = all.Count > 0 ? game!.Title : Lang.T("masterySample"),
            Text = Count(total), Points = Lang.T("points", all.Count > 0 ? game!.PointsTotal : 400),
            Icon = string.IsNullOrEmpty(game?.Icon) ? "" : "/img" + game.Icon,
            Badges = !Options.FullMastery ? [] : all.Count > 0 ? all.Select(a => Image(a, true)) : Enumerable.Repeat("/img/Badge/00000.png", total),
        };
    }

    void Start()
    {
        _failed = !Server.Start(Options.Port);
        _model.EnableHunt(IsRunning && Options.ShowHunting);
        Publish();
        Raise("");
    }

    void Stop()
    {
        Server.Stop();
        _recent.Clear(); // "nesta live" recomeça quando ligar de novo
        _failed = false;
        _model.EnableHunt(false);
        Raise("");
    }

    void OnUnlocked(IReadOnlyList<Achievement> achievements)
    {
        if (!IsRunning) return;
        foreach (var a in achievements)
        {
            _recent.RemoveAll(r => r.Achievement.Id == a.Id);
            if (a.Unlocked) _recent.Insert(0, (a, DateTime.UtcNow)); // só hardcore conta
            Server.Alert(Serialize(Describe(a, _watcher.Game?.Players ?? 0, Lang.T(a.Unlocked ? "streamUnlocked" : "streamSoftcore"), unlocked: true)));
        }
        Publish();
    }

    void Publish()
    {
        if (IsRunning) Server.Publish(State());
    }

    internal string State()
    {
        var game = _watcher.Game;
        var all = game?.Achievements.Values.ToList() ?? [];
        var colors = Theme.Colors;
        var mastery = Mastery.From(game);
        return Serialize(new
        {
            Lang = Lang.Culture.Name,
            Options.Turn, Options.Radius, Options.Opacity,
            Boxes = StreamLayout.Build(Options), Styles = CardStyles.Formats.Keys.ToDictionary(k => k, k => Style(Options.StyleOf(k), colors)),
            Alert = StreamLayout.Alert(Options),
            Colors = new[] { "Ground", "Panel", "Card", "Line", "Ink", "Soft", "Dim", "Accent", "Gold", "GoldSoft", "Danger", "RarityUncommon", "Hover" }
                .ToDictionary(n => n.ToLowerInvariant(), n => colors[n]),
            Texts = new
            {
                Recent = Lang.T("streamRecent"),
                None = Lang.T("streamNone"), NoGame = Lang.T("noGame"), Empty = Lang.T(all.Count > 0 && all.All(a => a.Unlocked) ? "streamAllDone" : "streamEmpty"), Now = Lang.T("streamNow"), Count = Lang.T("streamCount"),
            },
            Game = game == null ? null : new
            {
                game.Title, Done = game.NumUnlocked, Total = all.Count,
                Unit = Lang.T("streamUnit"), Text = Lang.T("streamProgress", game.NumUnlocked, all.Count), Percent = _model.PercentText,
            },
            Crown = new { Shapes = Crowns.All[Options.Crown], Crowns.Edge, Width = Crowns.EdgeWidth },
            // depois de masterizar: a coroa no progresso e o resumo no lugar das conquistas
            Mastery = mastery == null ? null : new
            {
                Badge = Lang.T("masteryBadge"), Text = Count(mastery.Total),
                Facts = new[]
                {
                    new { Label = Lang.T("masteryFactRarest"), Value = mastery.Rarest.Title, Note = mastery.Percent > 0 ? Lang.T("streamRarity", AchievementItem.Format(mastery.Percent)) : "",
                        Badge = Image(mastery.Rarest, true), Color = colors["Rarity" + AchievementItem.TierOf(mastery.Percent)] },
                    new { Label = Lang.T("masteryFactDays"), Value = mastery.DaysText, Note = mastery.PeriodText, Badge = "", Color = "" },
                    new { Label = Lang.T("masteryFactPoints"), Value = mastery.Points.ToString("N0", Lang.Culture), Note = mastery.PlayedText, Badge = "", Color = "" },
                },
            },
            Targets = Targets().Select(t => new { t.Kind, About = Describe(t.Achievement, game!.Players, Lang.T("slot_" + t.Kind), unlocked: t.Kind == "last") }),
            Wall = !Options.Wall ? [] : all.OrderBy(a => a.Order).ThenBy(a => a.Id).Select(a => new { On = a.Unlocked, Badge = Image(a, a.Unlocked) }),
            Recent = _recent.Where(r => all.Any(a => a.Id == r.Achievement.Id)).Take(MaxRecent)
                .Select(r => new { r.Achievement.Title, Badge = Image(r.Achievement, true), At = Milliseconds(r.At) }),
        });
    }

    /// <summary>
    /// Os espaços escolhidos: a bloqueada mais ao topo da lista, a perdível mais ao topo, a que o jogador marcou e a última obtida.
    /// Nenhuma aparece duas vezes: a marcada tem preferência, e os outros espaços passam para a seguinte.
    /// </summary>
    internal List<(string Kind, Achievement Achievement)> Targets()
    {
        if (_watcher.Game is not { } game) return [];
        var locked = game.Achievements.Values.Where(a => !a.Unlocked).OrderBy(a => a.Order).ThenBy(a => a.Id).ToList();
        var o = Options;
        var hunting = o.ShowHunting ? locked.Find(a => a.Id == _settings.Data.Hunting.GetValueOrDefault(game.Id)) : null;
        var next = !o.ShowNext ? null : locked.Find(a => a != hunting && a.Type != AchievementType.Missable);
        var missable = !o.ShowMissable ? null : locked.Find(a => a != hunting && a.Type == AchievementType.Missable);
        var last = !o.ShowLast ? null : game.Achievements.Values.Where(a => a.Unlocked).MaxBy(a => a.EarnedHardcore);
        var slots = new (string Kind, Achievement? Achievement)[] { ("next", next), ("missable", missable), ("hunting", hunting), ("last", last) };
        return slots.Where(t => t.Achievement != null).Select(t => (t.Kind, t.Achievement!)).ToList();
    }

    static object Style(CardStyle style, IReadOnlyDictionary<string, string> theme)
    {
        var c = CardStyles.Colors(style, theme);
        return new
        {
            style.Format, style.Opacity, style.Outline, style.Border, c.Themed,
            Colors = new { Panel = c.Back, Ink = c.Name, Soft = c.Text, c.Accent, c.Line, c.Edge },
        };
    }

    static object Describe(Achievement a, int players, string heading, bool unlocked, bool test = false, bool reset = false)
    {
        var percent = AchievementItem.Percent(Math.Max(a.NumAwarded, a.NumAwardedHardcore), players);
        return new
        {
            Test = test, Reset = reset, Heading = heading, a.Title, a.Description, Points = Lang.T("points", a.Points), Score = a.Points,
            Rarity = players > 0 ? Lang.T("streamRarity", AchievementItem.Format(percent)) : "",
            Percent = players > 0 ? AchievementItem.Format(percent) : "",
            Color = Theme.Colors["Rarity" + AchievementItem.TierOf(percent)],
            Badge = Image(a, unlocked),
        };
    }

    static string Image(Achievement a, bool unlocked) => $"/img/Badge/{a.Badge}{(unlocked ? "" : "_lock")}.png";
    static long Milliseconds(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeMilliseconds();
    static string Serialize(object value) => JsonSerializer.Serialize(value, Json);

    static readonly string[] Fonts = ["Inter_400Regular.ttf", "Inter_500Medium.ttf", "Inter_600SemiBold.ttf", "SpaceGrotesk_700Bold.ttf", "Jersey20_400Regular.ttf"];

    static byte[]? Font(string name)
    {
        if (!Fonts.Contains(name)) return null;
        using var stream = Application.GetResourceStream(new Uri($"/CasualNoMore;component/Assets/Fonts/{name}", UriKind.Relative)).Stream;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
