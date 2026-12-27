using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class StreamLayoutTests
{
    /// <summary>Todas as combinações de opções.</summary>
    static IEnumerable<StreamOptions> All() =>
        from wide in new[] { true, false } from cam in new[] { 0, 1, 2 }
        from chat in new[] { true, false } from wall in new[] { false, true } from recent in new[] { false, true } from slots in Enumerable.Range(1, 15)
        select new StreamOptions
        {
            Wide = wide, Webcam = cam > 0, WebcamWide = cam != 2, Chat = chat, Wall = wall, Recent = recent,
            ShowNext = (slots & 1) > 0, ShowMissable = (slots & 2) > 0, ShowHunting = (slots & 4) > 0, ShowLast = (slots & 8) > 0,
        };

    static bool Hit(StreamBox a, StreamBox b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    [Fact]
    public void Toda_combinacao_cabe_sem_sobrepor_e_com_as_proporcoes_certas()
    {
        var count = 0;
        foreach (var o in All())
        {
            count++;
            var boxes = StreamLayout.Build(o);
            const int screenW = 1920, screenH = 1080, gap = 24;
            var where = System.Text.Json.JsonSerializer.Serialize(o) + string.Join(" ", boxes);
            void Check(bool ok, string what) => Assert.True(ok, $"{what}: {where}");

            Check(boxes.All(b => b.X >= gap && b.Y >= gap && b.X + b.W <= screenW - gap && b.Y + b.H <= screenH - gap), "fora da tela");
            Check(boxes.All(a => boxes.All(b => a == b || !Hit(a, b))), "sobreposto");
            StreamBox? Of(string kind) => boxes.SingleOrDefault(b => b.Kind == kind);
            var (game, cam, chat, card) = (Of("game")!, Of("webcam"), Of("chat"), Of("targets")!);
            Check(Of("progress")!.H >= 139, "progresso baixo");
            Check((cam != null) == o.Webcam && (chat != null) == o.Chat, "áreas pedidas");
            Check(Math.Abs(game.H * (o.Wide ? 16 / 9.0 : 4 / 3.0) - game.W) < 0.001 && game.X == gap, "jogo");
            if (cam != null)
            {
                Check(Math.Abs((double)cam.W / cam.H - (o.WebcamWide ? 16 / 9.0 : 4 / 3.0)) < 0.01, "proporção da webcam");
                Check(cam.H >= 220, "webcam pequena");
                Check(cam.Y == gap, "posição da webcam");
            }
            if (chat != null) Check(chat.H >= ((o.Wall || o.Recent == true) && !o.Wide ? 160 : 290), "chat baixo"); // no 4:3, a grade divide o espaço com ele
            Check((Of("wall") != null) == o.Wall && (Of("wall")?.H ?? 999) >= 105, "grade");
            Check((Of("recent") != null) == o.Recent && (Of("recent")?.H ?? 999) >= 105, "desbloqueadas");
            Check(card.H >= 171, "card baixo"); // ícone, rótulo, nome e duas linhas de descrição

            var alert = StreamLayout.Alert(o);
            Check(boxes.Where(b => b.IsHole).All(b => !Hit(alert, b)), "aviso cobre jogo, webcam ou chat");
            Check(alert.H >= 180 && alert.Y + alert.H <= screenH - gap && alert.X >= gap && alert.X + alert.W <= screenW - gap, "aviso");
        }
        Assert.Equal(2 * 3 * 2 * 2 * 2 * 15, count);
    }

    static StreamBox Of(StreamOptions o, string kind) => StreamLayout.Build(o).Single(b => b.Kind == kind);
    static readonly Edges[] Handles = [Edges.None, Edges.Left, Edges.Top, Edges.Right, Edges.Bottom,
        Edges.Left | Edges.Top, Edges.Right | Edges.Top, Edges.Left | Edges.Bottom, Edges.Right | Edges.Bottom];

    [Fact]
    public void Qualquer_arraste_fica_na_tela_com_a_proporcao_certa_e_sem_mexer_no_resto()
    {
        var random = new Random(7);
        foreach (var o in All().Where(o => o.Slots() == 1 && o.ShowNext))
            for (var i = 0; i < 200; i++)
            {
                var before = StreamLayout.Build(o);
                var start = before[random.Next(before.Count)];
                var edges = Handles[random.Next(Handles.Length)];
                var box = StreamLayout.Drag(o, start, edges, random.Next(-2600, 2600), random.Next(-1500, 1500), random.Next(2) == 0);
                var where = $"{o.LayoutKey} {start} {edges} -> {box}";
                const int width = 1920, height = 1080;
                Assert.True(box.X >= 0 && box.Y >= 0 && box.X + box.W <= width && box.Y + box.H <= height, "fora da tela: " + where);
                Assert.True(box.W >= 159 && box.H >= 89, "pequeno demais: " + where);
                if (box.Kind == "game") Assert.True(box.W * (o.Wide ? 9 : 3) == box.H * (o.Wide ? 16 : 4), "jogo distorcido: " + where);
                if (box.Kind == "webcam") Assert.True(Math.Abs(box.H - box.W / (o.WebcamWide ? 16 / 9.0 : 4 / 3.0)) <= 0.51, "webcam distorcida: " + where);
                // a borda oposta fica parada
                if (edges.HasFlag(Edges.Left)) Assert.True(Math.Abs(box.X + box.W - start.X - start.W) <= 1, where);
                if (edges.HasFlag(Edges.Right)) Assert.True(box.X == start.X, where);
                if (edges.HasFlag(Edges.Top)) Assert.True(Math.Abs(box.Y + box.H - start.Y - start.H) <= 1, where);
                if (edges.HasFlag(Edges.Bottom)) Assert.True(box.Y == start.Y, where);
                if (edges == Edges.None) Assert.True((box.W, box.H) == (start.W, start.H), where);

                StreamLayout.Keep(o, box);
                var after = StreamLayout.Build(o);
                foreach (var b in after)
                    Assert.True(b with { Scale = 1 } == (b.Kind == box.Kind ? box : before.Single(x => x.Kind == b.Kind) with { Scale = 1 }), $"{b} depois de {where}");

                // o aviso só cobre um espaço que algum card já cobria
                var alert = StreamLayout.Alert(o);
                var cards = after.Where(b => !b.IsHole).ToList();
                Assert.True(after.Where(b => b.IsHole).All(b => !Hit(alert, b)) || cards.Any(c => (c.X, c.Y, c.W, c.H) == (alert.X, alert.Y, alert.W, alert.H)), "aviso: " + where);
            }
    }

    [Fact]
    public void Bordas_grudam_nas_margens_e_nas_outras_areas()
    {
        var o = new StreamOptions();
        var (progress, targets, chat) = (Of(o, "progress"), Of(o, "targets"), Of(o, "chat"));
        // chegou perto do chat: para na mesma distância das outras
        StreamLayout.Keep(o, StreamLayout.Drag(o, targets, Edges.Right, -200, 0));
        Assert.Equal(targets.W - 200, Of(o, "targets").W);
        Assert.Equal(targets with { Scale = 1 }, StreamLayout.Drag(o, Of(o, "targets"), Edges.Right, 190, 0));
        Assert.Equal(targets.W - 10, StreamLayout.Drag(o, Of(o, "targets"), Edges.Right, 190, 0, snap: false).W);
        // margem da tela e alinhamento com o alto de outra área
        Assert.Equal(1080 - 24, StreamLayout.Drag(o, progress, Edges.Bottom, 0, 12) is var p ? p.Y + p.H : 0);
        Assert.Equal(chat.Y, StreamLayout.Drag(o, progress, Edges.None, 0, chat.Y - progress.Y + 9).Y);
    }

    [Fact]
    public void Mudancas_valem_so_para_a_combinacao()
    {
        var o = new StreamOptions();
        var standard = StreamLayout.Build(o);
        Assert.False(StreamLayout.IsCustom(o));
        StreamLayout.Keep(o, new("progress", 300, 600, 600, 414));
        Assert.True(StreamLayout.IsCustom(o));
        Assert.Equal(1.579, Of(o, "progress").Scale, 3); // 600/380: a menor das duas medidas
        Assert.Equal(new StreamBox("progress", 300, 600, 600, 414), Of(o, "progress") with { Scale = 1 });
        o.Chat = false; // outra combinação: posições originais
        Assert.False(StreamLayout.IsCustom(o));
        o.Chat = true;
        Assert.Equal(300, Of(o, "progress").X);
        StreamLayout.Reset(o);
        Assert.Equal(standard, StreamLayout.Build(o));
        Assert.Empty(o.Custom);
    }

    [Theory]
    [InlineData("{}", false, "round", 16)]
    [InlineData("{\"Chat\":false}", true, "round", 16)] // antes aparecia sozinho neste layout: continua
    [InlineData("{\"Chat\":false,\"Recent\":false,\"Corners\":\"square\"}", false, "square", 0)]
    [InlineData("{\"Recent\":true,\"Corners\":\"rounder\"}", true, "rounder", 40)]
    [InlineData("{\"Corners\":\"x\"}", false, "round", 16)]
    [InlineData("{\"Corners\":null}", false, "round", 16)]
    public void Desbloqueadas_e_cantos_salvos(string saved, bool recent, string corners, int radius)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), $"{{\"Stream\":{saved}}}");
        var o = new Settings(folder.Path).Data.Stream;
        Assert.Equal((recent, corners, radius), (o.Recent, o.Corners, o.Radius));
        Assert.Equal(recent, StreamLayout.Build(o).Any(b => b.Kind == "recent"));
    }

    [Fact]
    public void Posicoes_salvas_antes_da_opcao_de_desbloqueadas_continuam()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), "{\"Stream\":{\"Webcam\":false,\"Chat\":false,\"Wall\":true,\"Custom\":{\"16:9 sem webcam sem chat direita grade\":{\"targets\":[1472,849,424,207]}}}}");
        var o = new Settings(folder.Path).Data.Stream;
        Assert.Equal(new StreamBox("targets", 1472, 849, 424, 207), Of(o, "targets") with { Scale = 1 });
        Assert.Contains(StreamLayout.Build(o), b => b.Kind == "recent");
        o.Recent = false; // outra combinação, com as próprias posições
        Assert.False(StreamLayout.IsCustom(o));
    }

    [Fact]
    public void Posicoes_de_quando_havia_lado_e_resolucao_continuam_valendo()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), """
            {"Stream":{"WebcamWide":false,"WebcamAtBottom":false,"ColumnOnRight":true,"Resolution":1440,"Wall":true,
             "Custom":{"16:9 webcam 4:3 em cima chat direita grade":{"chat":[1472,849,424,207]}}}}
            """);
        Assert.Equal(new StreamBox("chat", 1472, 849, 424, 207), Of(new Settings(folder.Path).Data.Stream, "chat") with { Scale = 1 });
    }

    [Theory]
    [InlineData("""{"Stream":{"Custom":null}}""")]
    [InlineData("""{"Stream":{"Custom":{"KEY":null}}}""")]
    [InlineData("""{"Stream":{"Custom":{"KEY":{"game":[1,2],"targets":null,"chat":[],"outra":[1,2,3,4]}}}}""")]
    [InlineData("""{"Stream":{"Custom":{"KEY":{"game":[-9e300,9e300,0,0],"targets":[5000,5000,9e9,-1]}}}}""")]
    public void Arquivo_editado_a_mao_nao_quebra_a_moldura(string saved)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), saved.Replace("KEY", new StreamOptions().LayoutKey));
        var o = new Settings(folder.Path).Data.Stream;
        Assert.Equal(5, StreamLayout.Build(o).Count);
        Assert.All(StreamLayout.Build(o).Append(StreamLayout.Alert(o)), b => Assert.True(b.X >= 0 && b.Y >= 0 && b.W >= 160 && b.H >= 90 && b.X + b.W <= 1920 && b.Y + b.H <= 1080, b.ToString()));
        StreamLayout.Keep(o, Of(o, "chat"));
    }
}

public sealed class StreamServerTests : IDisposable
{
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    readonly StreamServer _server = new(
        path => Task.FromResult(path == "/Badge/1.png" ? [1, 2, 3] : (byte[]?)null), name => name == "a.ttf" ? [4] : null);
    readonly int _port = FreePort();
    string Url => StreamServer.Address(_port);

    public void Dispose() { _server.Dispose(); _http.Dispose(); }

    internal static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    async Task<StreamReader> EventsAsync() => new(await _http.GetStreamAsync(Url + "events"));

    static async Task<string> NextAsync(StreamReader reader)
    {
        var text = new StringBuilder();
        while (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) is { Length: > 0 } line) text.Append(line).Append('|');
        return text.ToString();
    }

    [Fact]
    public async Task Entrega_a_pagina_com_o_estado_as_imagens_e_as_fontes()
    {
        Assert.True(_server.Start(_port));
        _server.Publish("""{"a":1}""");
        var page = await _http.GetStringAsync(Url);
        Assert.Contains("""let state = {"a":1}, alerting""", page);
        Assert.Equal([1, 2, 3], await _http.GetByteArrayAsync(Url + "img/Badge/1.png"));
        Assert.Equal([4], await _http.GetByteArrayAsync(Url + "font/a.ttf"));
        foreach (var path in new[] { "outra", "img/Badge/2.png", "font/b.ttf", "img/..%2f..%2fdesktop.json" })
            Assert.Contains((await _http.GetAsync(Url + path)).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden }); // 403: o Windows barra antes
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _http.PostAsync(Url, null)).StatusCode);
    }

    [Fact]
    public async Task Manda_as_novidades_na_hora_e_so_quando_mudam()
    {
        _server.Start(_port);
        _server.Publish("1");
        using var one = await EventsAsync();
        Assert.Equal("event: state|data: 1|", await NextAsync(one));
        using var two = await EventsAsync();
        Assert.Equal("event: state|data: 1|", await NextAsync(two));
        _server.Publish("1"); // igual: não manda
        _server.Alert("9");
        _server.Publish("2");
        foreach (var client in new[] { one, two })
        {
            Assert.Equal("event: unlock|data: 9|", await NextAsync(client));
            Assert.Equal("event: state|data: 2|", await NextAsync(client));
        }
        Assert.Equal(2, _server.Clients);
    }

    [Fact]
    public async Task So_atende_por_localhost()
    {
        _server.Start(_port);
        // outro site apontando o próprio domínio para este computador
        using var request = new HttpRequestMessage(HttpMethod.Get, Url) { Headers = { Host = "site-malicioso.com" } };
        Assert.False((await _http.SendAsync(request)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Desligar_libera_a_porta_e_porta_ocupada_avisa()
    {
        Assert.True(_server.Start(_port));
        using var other = new StreamServer(_ => Task.FromResult<byte[]?>(null), _ => null);
        Assert.False(other.Start(_port));
        Assert.False(other.IsRunning);
        using var events = await EventsAsync();
        await NextAsync(events);
        _server.Stop();
        await Assert.ThrowsAnyAsync<Exception>(() => _http.GetStringAsync(Url));
        Assert.True(other.Start(_port));
    }
}

[Collection("Idioma")]
public sealed class StreamControllerTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new();
    readonly Settings _settings;
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly StreamController _stream;

    public StreamControllerTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path);
        _settings.Data.Stream.Port = StreamServerTests.FreePort();
        _watcher = new Watcher(new ApiClient("usuario-secreto", FakeSite.Key, _site), _settings.Data);
        var images = new ImageCache(Path.Combine(_folder.Path, "img"), _site);
        _model = new MainViewModel(_watcher, _settings, images);
        _stream = new StreamController(_watcher, _model, _settings, images);
    }

    public void Dispose()
    {
        _stream.Dispose();
        _model.Detach();
        _folder.Dispose();
    }

    JsonElement State() => JsonDocument.Parse(_stream.State()).RootElement;
    static string[] Titles(JsonElement list) => list.EnumerateArray().Select(a => a.GetProperty("title").GetString()!).ToArray();

    [Fact]
    public async Task Estado_tem_o_jogo_e_nunca_a_chave_nem_o_nome_da_conta()
    {
        Assert.Equal(JsonValueKind.Null, State().GetProperty("game").ValueKind);
        await _watcher.TickAsync();
        var state = State();
        Assert.Equal("1 de 4 conquistas", state.GetProperty("game").GetProperty("text").GetString());
        var text = _stream.State();
        Assert.DoesNotContain("usuario-secreto", text);
        Assert.DoesNotContain("Jogador", text);
        Assert.DoesNotContain("chave", text);
    }

    string Slots() => string.Join(" ", _stream.Targets().Select(t => $"{t.Kind}:{t.Achievement.Id}"));

    [Fact]
    public async Task Card_tem_a_proxima_a_perdivel_e_a_escolhida_sem_repetir()
    {
        Assert.Equal("", Slots());
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 10:00:00"), FakeSite.Item(2, "missable"), FakeSite.Item(3), FakeSite.Item(4), FakeSite.Item(5, "missable"), FakeSite.Item(6)];
        await _watcher.TickAsync();
        Assert.Equal("next:3 missable:2", Slots());
        _model.ToggleHunt(_model.Rows.Single(i => i.Id == 6));
        Assert.Equal("next:3 missable:2 hunting:6", Slots());
        _model.ToggleHunt(_model.Rows.Single(i => i.Id == 3)); // troca: só uma por vez; a próxima passa para a seguinte
        Assert.Equal("next:4 missable:2 hunting:3", Slots());
        _model.ToggleHunt(_model.Missable[0]);
        Assert.Equal("next:3 missable:5 hunting:2", Slots());
        Assert.Equal(2, new Settings(_folder.Path).Data.Hunting[1]);
        _model.TogglePin(_model.Rows[0]); // fixar não muda o card
        Assert.Equal("next:3 missable:5 hunting:2", Slots());

        var state = State().GetProperty("targets").EnumerateArray().ToList();
        Assert.Equal(["Próxima", "Perdível", "Caçando agora"], state.Select(t => t.GetProperty("about").GetProperty("heading").GetString()));
        Assert.Equal("Conquista 2", state[2].GetProperty("about").GetProperty("title").GetString());

        _site.Games[1][1]["DateEarnedHardcore"] = "2024-05-01 10:00:00"; // conseguiu a que caçava
        await _watcher.RefreshAsync();
        Assert.Equal("next:3 missable:5", Slots());
        _model.ToggleHunt(_model.Rows[0]);
        _model.ToggleHunt(_model.Rows[0]); // clicar de novo desmarca
        Assert.Equal("next:3 missable:5", Slots());
        await _watcher.WatchAsync(2);
        Assert.Equal("next:20", Slots()); // jogo sem perdíveis
    }

    [Fact]
    public async Task Mostra_so_o_que_foi_escolhido()
    {
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 10:00:00"), FakeSite.Item(2, hardcore: "2024-03-01 10:00:00"), FakeSite.Item(3), FakeSite.Item(4, "missable"), FakeSite.Item(5)];
        await _watcher.TickAsync();
        _model.ToggleHunt(_model.Rows[0]);
        void Show(bool next, bool missable, bool hunting, bool last)
        {
            var o = _stream.Options;
            (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) = (next, missable, hunting, last);
            _stream.OptionsChanged();
        }
        Show(true, true, true, true);
        Assert.Equal("next:5 missable:4 hunting:3 last:2", Slots());
        Show(false, false, false, true);
        Assert.Equal("last:2", Slots());
        Assert.Equal("/img/Badge/00136.png", State().GetProperty("targets")[0].GetProperty("about").GetProperty("badge").GetString()); // ícone colorido
        Show(true, false, false, false);
        Assert.Equal("next:3", Slots()); // sem o espaço da caçada, ela volta a ser a próxima
        Show(false, true, false, false);
        Assert.Equal("missable:4", Slots());
        Show(false, false, true, false);
        Assert.Equal("hunting:3", Slots());
        _model.ToggleHunt(_model.Rows[0]);
        Assert.Equal("", Slots());
        Assert.Equal("Nenhuma no momento", State().GetProperty("texts").GetProperty("empty").GetString());
        Assert.False(new Settings(_folder.Path).Data.Stream.ShowNext);
    }

    [Fact]
    public async Task Mira_so_aparece_nos_cartoes_com_o_modo_ligado()
    {
        await _watcher.TickAsync();
        Assert.DoesNotContain(_model.Rows, i => i.CanHunt);
        _stream.SetEnabled(true);
        Assert.All(_model.Rows, i => Assert.True(i.CanHunt));
        _model.ToggleHunt(_model.Rows[1]);
        Assert.Equal([_model.Rows[1].Id], _model.Rows.Where(i => i.IsHunting).Select(i => i.Id));
        _model.ShowUnlocked = true;
        Assert.DoesNotContain(_model.Rows, i => i.CanHunt);
        _model.ShowUnlocked = false;
        _stream.Options.ShowHunting = false; // sem o espaço na moldura, a mira não serve
        _stream.OptionsChanged();
        Assert.DoesNotContain(_model.Rows, i => i.CanHunt);
        _stream.Options.ShowHunting = true;
        _stream.SetEnabled(false);
        Assert.DoesNotContain(_model.Rows, i => i.CanHunt);
    }

    [Fact]
    public async Task Desbloqueio_entra_na_live_e_sai_do_card()
    {
        await _watcher.TickAsync();
        _stream.SetEnabled(true);
        Assert.True(_stream.IsRunning);
        Assert.Empty(State().GetProperty("recent").EnumerateArray()); // o que já tinha não é "desta live"
        _site.Games[1][1]["DateEarnedHardcore"] = "2024-05-01 10:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal(["Conquista 2"], Titles(State().GetProperty("recent")));
        Assert.DoesNotContain(_stream.Targets(), t => t.Achievement.Id == 2);
        _site.Games[1][2]["DateEarned"] = "2024-05-01 10:00:00"; // só softcore: não conta
        await _watcher.RefreshAsync();
        Assert.Single(State().GetProperty("recent").EnumerateArray());
        _stream.SetEnabled(false);
        Assert.Empty(State().GetProperty("recent").EnumerateArray());
        Assert.False(new Settings(_folder.Path).Data.Stream.Enabled);
    }

    [Fact]
    public async Task Texto_do_site_nao_vira_html()
    {
        _site.Games[1] = [FakeSite.Item(1, title: "</script><img src=x onerror=alert(1)>")];
        await _watcher.TickAsync();
        Assert.DoesNotContain("<", _stream.State());
    }

    [Fact]
    public async Task Teste_recomeca_e_varias_vem_em_sequencia()
    {
        await _watcher.TickAsync();
        _stream.SetEnabled(true);
        using var http = new HttpClient();
        using var reader = new StreamReader(await http.GetStreamAsync(_stream.Address + "events"));
        async Task<JsonElement> Alert()
        {
            for (; ; )
            {
                var kind = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5));
                if (kind != "event: unlock") continue;
                return JsonDocument.Parse((await reader.ReadLineAsync())!["data: ".Length..]).RootElement;
            }
        }
        (string?, bool, bool) About(JsonElement a) => (a.GetProperty("title").GetString(), a.GetProperty("test").GetBoolean(), a.GetProperty("reset").GetBoolean());
        _stream.TestAlert();
        Assert.Equal(("Conquista 1", true, true), About(await Alert()));
        _stream.TestAlert(3);
        Assert.Equal([("Conquista 1", true, true), ("Conquista 2", true, false), ("Conquista 3", true, false)], [About(await Alert()), About(await Alert()), About(await Alert())]);
        _stream.TestAlert(6); // mais do que o jogo tem: completa com o exemplo
        for (var i = 0; i < 4; i++) await Alert();
        Assert.Equal(("Conquista de exemplo", true, false), About(await Alert()));
        await Alert();
        // duas de verdade na mesma consulta: nunca apagam nem são apagadas
        foreach (var item in _site.Games[1].Skip(1).Take(2)) item["DateEarnedHardcore"] = "2024-05-01 10:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal([("Conquista 2", false, false), ("Conquista 3", false, false)], new[] { About(await Alert()), About(await Alert()) }.OrderBy(a => a.Item1));
    }

    [Fact]
    public async Task Masterizacao_vem_depois_do_aviso_e_deixa_o_resumo()
    {
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 12:00:00", points: 10, awarded: 30), FakeSite.Item(2, hardcore: "2024-01-13 12:00:00", awarded: 2, awardedHardcore: 1), FakeSite.Item(3, awarded: 50)];
        await _watcher.TickAsync();
        Assert.Equal(JsonValueKind.Null, State().GetProperty("mastery").ValueKind);
        (_stream.Options.FullMastery, _stream.Options.MasteryOnGame) = (true, true);
        _stream.SetEnabled(true);
        using var http = new HttpClient();
        using var reader = new StreamReader(await http.GetStreamAsync(_stream.Address + "events"));
        async Task<JsonElement> Alert()
        {
            for (; ; )
                if (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)) == "event: unlock")
                    return JsonDocument.Parse((await reader.ReadLineAsync())!["data: ".Length..]).RootElement;
        }
        _site.Games[1][2]["DateEarnedHardcore"] = "2024-01-05 12:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal("Conquista 3", (await Alert()).GetProperty("title").GetString());
        var golden = await Alert();
        Assert.Equal((true, true, false, "Jogo de exemplo 1", "3 conquistas", 3), (golden.GetProperty("mastery").GetBoolean(), golden.GetProperty("full").GetBoolean(), golden.GetProperty("reset").GetBoolean(),
            golden.GetProperty("title").GetString(), golden.GetProperty("text").GetString(), golden.GetProperty("badges").GetArrayLength()));

        Assert.True(golden.GetProperty("onGame").GetBoolean() && new Settings(_folder.Path).Data.Stream.MasteryOnGame);
        var facts = State().GetProperty("mastery").GetProperty("facts").EnumerateArray().Select(f => f.GetProperty("value").GetString()).ToList();
        Assert.Equal(["Conquista 2", "12 dias", "20"], facts); // a mais rara, da primeira à última, pontos
        var notes = State().GetProperty("mastery").GetProperty("facts").EnumerateArray().Select(f => f.GetProperty("note").GetString()).ToList();
        Assert.Equal(["2,0% de desbloqueio", "31 h 22 min de jogo"], [notes[0], notes[2]]);
        Assert.Equal("3 conquistas", State().GetProperty("mastery").GetProperty("text").GetString());
        var rarest = State().GetProperty("mastery").GetProperty("facts")[0];
        Assert.Equal("/img/Badge/00136.png", rarest.GetProperty("badge").GetString()); // com o ícone colorido
        Assert.Empty(_stream.Targets());
        Assert.Equal(5, State().GetProperty("crown").GetProperty("shapes").GetArrayLength());
        _stream.Options.Crown = "coin";
        Assert.Equal(3, State().GetProperty("crown").GetProperty("shapes").GetArrayLength());

        _stream.Options.FullMastery = false;
        _stream.TestMastery();
        golden = await Alert();
        Assert.Equal((true, true, 0), (golden.GetProperty("test").GetBoolean(), golden.GetProperty("reset").GetBoolean(), golden.GetProperty("badges").GetArrayLength()));
        Assert.DoesNotContain("usuario-secreto", golden.GetRawText());
        _stream.OptionsChanged();
        Assert.False(new Settings(_folder.Path).Data.Stream.FullMastery);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(45, "")]
    [InlineData(1500, "25 min de jogo")]
    [InlineData(3600, "1 h 0 min de jogo")]
    [InlineData(4_500_000, "1.250 h 0 min de jogo")]
    public async Task Tempo_de_jogo_do_site(int seconds, string text)
    {
        _site.Playtime = seconds;
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 11:00:00")];
        await _watcher.TickAsync();
        Assert.Equal(text, Mastery.From(_watcher.Game)!.PlayedText);
    }

    [Theory]
    [InlineData("{}", "classic")]
    [InlineData("{\"Crown\":null}", "classic")]
    [InlineData("{\"Crown\":\"real\"}", "classic")]
    [InlineData("{\"Crown\":\"pixel\"}", "pixel")]
    public void Coroa_salva(string saved, string crown)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), $"{{\"Stream\":{saved}}}");
        Assert.Equal(crown, new Settings(folder.Path).Data.Stream.Crown);
    }

    [Theory]
    [InlineData("2024-01-01 12:00:00", "Um só dia")]
    [InlineData("2024-01-02 12:00:00", "1 dia")]
    [InlineData("2024-02-01 12:00:00", "31 dias")]
    public async Task Conta_os_dias_ate_masterizar(string last, string text)
    {
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 11:00:00"), FakeSite.Item(2, hardcore: last)];
        await _watcher.TickAsync();
        Assert.Equal(text, Mastery.From(_watcher.Game)!.DaysText);
    }

    [Fact]
    public void Nao_consulta_o_site()
    {
        _stream.SetEnabled(true);
        _stream.TestAlert();
        _stream.TestMastery(); // sem jogo: usa um exemplo
        _stream.OptionsChanged();
        Assert.Empty(_site.Calls);
    }

    [Theory]
    [InlineData("""{"Stream":{"Port":4747,"Turn":8,"Opacity":-5}}""", 1337, 5, 0)] // porta antiga e valores fora da lista
    [InlineData("""{"Stream":{"Port":2000,"Turn":10,"Opacity":140}}""", 2000, 10, 100)]
    [InlineData("{}", 1337, 5, 100)]
    public void Porta_tempo_e_opacidade_validos(string saved, int port, int turn, int opacity)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), saved);
        var o = new Settings(folder.Path).Data.Stream;
        Assert.Equal((port, turn, opacity), (o.Port, o.Turn, o.Opacity));
    }

    [Fact]
    public void Tempo_e_opacidade_chegam_a_pagina()
    {
        (_stream.Options.Turn, _stream.Options.Opacity) = (3, 40);
        Assert.Equal((3, 40), (State().GetProperty("turn").GetInt32(), State().GetProperty("opacity").GetInt32()));
    }

    [Fact]
    public async Task Estilo_e_grade_chegam_a_pagina_e_ficam_salvos()
    {
        await _watcher.TickAsync();
        Assert.Empty(State().GetProperty("wall").EnumerateArray()); // desligada: não pede os ícones
        var style = _stream.Options.StyleOf("targets");
        style.Format = "plate";
        style.SetScheme("neon");
        style.SetBackground(CardStyles.Glass);
        _stream.Options.Wall = true;
        _stream.OptionsChanged();
        var state = State();
        var sent = state.GetProperty("styles").GetProperty("targets");
        Assert.Equal(("plate", 55, true, false, "#FF7ADB"), (sent.GetProperty("format").GetString(), sent.GetProperty("opacity").GetInt32(), sent.GetProperty("outline").GetBoolean(),
            sent.GetProperty("themed").GetBoolean(), sent.GetProperty("colors").GetProperty("ink").GetString()));
        Assert.Equal(100, state.GetProperty("styles").GetProperty("progress").GetProperty("opacity").GetInt32()); // cada card com o seu
        var wall = state.GetProperty("wall").EnumerateArray().ToList();
        Assert.Equal((4, 1), (wall.Count, wall.Count(a => a.GetProperty("on").GetBoolean())));
        Assert.Contains(state.GetProperty("boxes").EnumerateArray(), b => b.GetProperty("kind").GetString() == "wall");
        var saved = new Settings(_folder.Path).Data.Stream;
        Assert.Equal(("plate", "neon", 55, true), (saved.StyleOf("targets").Format, saved.StyleOf("targets").Scheme, saved.StyleOf("targets").Opacity, saved.Wall));
    }

    [Fact]
    public void Opcoes_ficam_salvas()
    {
        (_stream.Options.Wide, _stream.Options.Chat, _stream.Options.Wall) = (false, false, true);
        _stream.OptionsChanged();
        var saved = new Settings(_folder.Path).Data.Stream;
        Assert.Equal((false, true, false, true), (saved.Wide, saved.Webcam, saved.Chat, saved.Wall));
    }

    [Fact]
    public void Modelos_cabem_na_tela_e_nao_se_sobrepoem()
    {
        foreach (var id in StreamModels.All)
        {
            var o = new StreamOptions { Turn = 10, Crown = "coin", ShowLast = true, MasteryOnGame = true };
            o.Custom[o.LayoutKey] = new() { ["game"] = [100, 100, 640, 360] };
            (o.SpaceOf("webcam").Border, o.SpaceOf("chat").BorderColor) = (false, "#123456");
            var original = System.Text.Json.JsonSerializer.Serialize(o);
            var copy = StreamModels.Copy(o);
            StreamModels.Apply(id, copy);
            Assert.Equal(original, System.Text.Json.JsonSerializer.Serialize(o)); // a cópia não mexe na original
            Assert.Equal((10, "coin", true, true), (copy.Turn, copy.Crown, copy.ShowLast, copy.MasteryOnGame)); // escolhas pessoais ficam
            Assert.Equal((false, "#123456"), (copy.SpaceOf("webcam").Border, copy.SpaceOf("chat").BorderColor));
            var all = StreamLayout.Build(copy);
            Assert.All(all, b => Assert.True(b.X >= 0 && b.Y >= 0 && b.X + b.W <= StreamLayout.Width && b.Y + b.H <= StreamLayout.Height, $"{id} {b}"));
            var game = all.Single(b => b.Kind == "game");
            Assert.Equal(copy.Wide ? 16 / 9.0 : 4 / 3.0, (double)game.W / game.H, 3);
            foreach (var a in all)
                foreach (var b in all.Where(b => b.Kind != a.Kind && !(id == "full" && (a == game || b == game)))) // na tela cheia, tudo fica por cima do jogo
                    Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{id}: {a.Kind} por cima de {b.Kind}");
        }
    }

    [Fact]
    public void Moldura_de_antes_do_modelo_sobrevive_a_fechar_o_app()
    {
        using var folder = new TempFolder();
        var settings = new Settings(folder.Path);
        settings.Data.StreamBefore = new() { Wide = false, Turn = 7, Corners = "torto", Custom = new() { ["x"] = new() { ["game"] = [1, 2, 3, 4] } } };
        settings.Save();
        var saved = new Settings(folder.Path).Data.StreamBefore!;
        Assert.Equal((false, StreamOptions.DefaultTurn, StreamOptions.DefaultCorners), (saved.Wide, saved.Turn, saved.Corners)); // valores inválidos são corrigidos
        Assert.Equal([1, 2, 3, 4], saved.Custom["x"]["game"]);
        Assert.Null(new SettingsData().StreamBefore);
    }
}
