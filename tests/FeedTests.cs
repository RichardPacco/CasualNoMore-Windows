using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class FeedTests : IDisposable
{
    static readonly DateTime Start = new(2026, 12, 23, 15, 0, 0, DateTimeKind.Utc);
    static readonly TimeSpan Day = TimeSpan.FromDays(1), Hour = TimeSpan.FromHours(1);
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new() { Friend = "Fulana" };
    readonly Settings _settings;
    readonly Watcher _watcher;
    FeedViewModel _feed;
    DateTime _now = Start;

    public FeedTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path) { Data = { Username = "jogador" } };
        _site.Follows.AddRange([new("B", "Bruna", 10, 0), new("C", "Caio", 20, 5)]);
        _site.WonBy["jogador"] = [new(Start - 3 * Hour, 1)];
        _site.WonBy["B"] = [new(Start - Hour, 2), new(Start - 2 * Hour, 3, Hardcore: false), new(Start - 5 * Day, 4)];
        _site.WonBy["C"] = [new(Start - 40 * Day, 5)];
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        _feed = Create(_settings);
    }

    FeedViewModel Create(Settings settings) => new(_watcher, settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site), () => _now);

    public void Dispose()
    {
        _feed.Dispose();
        _folder.Dispose();
    }

    int Lists => _site.Calls.Count(c => c == "GetUsersIFollow");
    string Asked => string.Join(" ", _site.Periods.Select(p => p.User));
    string Ids => string.Join(" ", _feed.Lines.Where(l => l.Unlock != null).Select(l => l.Unlock!.Id));
    void Pass(double seconds) { for (var i = 0; i < Math.Round(seconds * 5); i++) { _now = _now.AddSeconds(0.2); _feed.Tick(); } }
    void Open(double seconds = 5) { _feed.IsOpen = true; Pass(seconds); }
    void Reopen() { _feed.IsOpen = false; _site.Periods.Clear(); _now += 3 * TimeSpan.FromMinutes(1); Open(); }
    void Points(string id, int points) { var i = _site.Follows.FindIndex(f => f.Id == id); _site.Follows[i] = _site.Follows[i] with { Points = points }; }

    static Dictionary<string, FeedSpan> Spans(params (string Id, DateTime From, DateTime To, string Points)[] all) => all.ToDictionary(s => s.Id, s => new FeedSpan(s.From, s.To, s.Points));
    static FeedUnlock Unlock(string person, int id, DateTime at, bool hardcore = true) => new(person, id, hardcore, at, "", "", "", 0, 1, "", "", "");

    // ---------- as regras ----------

    [Fact]
    public void Atualizar_busca_so_quem_mudou_os_pontos()
    {
        var floor = Start - 20 * Day;
        var spans = Spans(("", floor, Start - 2 * Hour, ""), ("B", floor, Start - 5 * Hour, "10/0"), ("C", floor, Start - 5 * Hour, "4/0"));
        var (to, day) = (Start + FeedPlan.Ahead, FeedPlan.Overlap);
        Assert.Equal(
        [
            new("", Start - 2 * Hour - day, to, Start, null), // sem saber os pontos: sempre
            new("C", Start - 5 * Hour - day, to, Start, "5/0"),
            new("D", floor, to, Start, "1/0"), // nova: desde o começo do mural, sem buraco
        ], FeedPlan.Refresh(spans, [("", null), ("B", "10/0"), ("C", "5/0"), ("D", "1/0")], Start));
        // ninguém buscado ainda
        Assert.Equal([new("B", Start - FeedPlan.Window, to, Start, "1/0")], FeedPlan.Refresh(Spans(), [("B", "1/0")], Start));
        // um mural que já vai longe: quem entra volta até um limite
        Assert.Equal(Start - FeedPlan.CatchUp, FeedPlan.Refresh(Spans(("B", Start - 400 * Day, Start, "1/0")), [("B", "1/0"), ("D", "1/0")], Start).Single().From);
        // voltou a aparecer com um período menor que o dos outros: completa, mesmo sem pontos novos
        Assert.Equal(new("C", floor, to, Start, "1/0"), FeedPlan.Refresh(Spans(("B", floor, Start, "1/0"), ("C", Start - 5 * Day, Start - 3 * Day, "1/0")), [("B", "1/0"), ("C", "1/0")], Start).Single());
    }

    [Fact]
    public void Descer_busca_o_periodo_anterior_de_quem_ainda_nao_o_tem()
    {
        var floor = Start - FeedPlan.Window;
        var spans = Spans(("", Start - 2 * FeedPlan.Window, Start, ""), ("B", floor, Start, ""));
        Assert.Equal([new("B", floor - FeedPlan.Window, floor, Start, null)], FeedPlan.Older(spans, ["", "B", "nunca buscada"]));
        Assert.Empty(FeedPlan.Older(Spans(), ["B"]));
        // o começo do site
        var old = Spans(("B", FeedPlan.Start + Hour, Start, ""));
        Assert.Equal((FeedPlan.Start, false), (FeedPlan.Older(old, ["B"]).Single().From, FeedPlan.IsOver(old, ["B"])));
        Assert.True(FeedPlan.IsOver(Spans(("B", FeedPlan.Start, Start, "")), ["B"]));
    }

    [Fact]
    public void Linhas_por_dia_e_por_pessoa()
    {
        var noon = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var lines = FeedPlan.Lines([Unlock("A", 5, noon - Day), Unlock("A", 1, noon), Unlock("B", 3, noon - 2 * Hour), Unlock("A", 2, noon - Hour), Unlock("A", 4, noon - 3 * Hour)]);
        Assert.Equal("dia A 1 2. B 3. A 4. dia A 5.", string.Join(" ", lines.Select(l => l.IsDay ? "dia" : l.Unlock is { } u ? u.Id + (l.Last ? "." : "") : l.Person)));
        Assert.Equal(lines.Count, lines.Select(l => l.Key).Distinct().Count());
    }

    // ---------- o mural ----------

    [Fact]
    public void Fechado_nao_consulta_e_aberto_junta_todos()
    {
        Pass(5);
        Assert.Empty(_site.Calls);
        _feed.IsOpen = true;
        _feed.Tick();
        Assert.Equal((1, "jogador"), (Lists, Asked));
        Pass(0.8);
        Assert.Equal("jogador", Asked); // uma pessoa por segundo
        Pass(5);
        Assert.Equal((1, "jogador B C", "2 3 1 4", false), (Lists, Asked, Ids, _feed.IsRunning)); // a de 40 dias atrás ainda não
        Assert.Equal(("jogador", "Bruna", "Caio"), (_feed.People[0].Name, _feed.People[1].Name, _feed.People[2].Name));
        Assert.Equal((1, 3, 0), (_feed.CountOf(_feed.People[0]), _feed.CountOf(_feed.People[1]), _feed.CountOf(_feed.People[2])));
        _feed.IsOpen = false;
        Pass(600);
        Assert.Equal((1, 3), (Lists, _site.Periods.Count));
    }

    [Fact]
    public void Voltar_consulta_so_quem_ganhou_alguma_coisa()
    {
        Open();
        _site.WonBy["C"].Add(new(_now, 6));
        Points("C", 30);
        Reopen();
        Assert.Equal(("jogador C", 6), (Asked, _feed.Lines.First(l => l.Unlock != null).Unlock!.Id)); // sem o perfil, não se sabe se o usuário acompanhado ganhou
        // o app já sabe os pontos dele
        _watcher.TickAsync().Wait();
        Reopen();
        Assert.Equal("jogador", Asked);
        Reopen();
        Assert.Equal("", Asked);
        // sair e voltar logo não pede nem a lista
        var lists = Lists;
        _feed.IsOpen = false;
        Open();
        Assert.Equal(lists, Lists);
    }

    [Fact]
    public void Atualizar_a_pedido_traz_o_que_o_usuario_acabou_de_ganhar()
    {
        _watcher.TickAsync().Wait();
        Open();
        _site.Periods.Clear();
        _site.WonBy["jogador"].Add(new(_now, 8));
        _ = _feed.LoadAsync(true); // sozinho: os pontos que o app tem dele ainda são os de antes
        Pass(3);
        Assert.Equal("", Asked);
        _ = _feed.RefreshAsync();
        Assert.True(_feed.IsRefreshing);
        Pass(3);
        Assert.Equal(("jogador", 8, false), (Asked, _feed.Lines.First(l => l.Unlock != null).Unlock!.Id, _feed.IsRefreshing));
    }

    [Fact]
    public void Aberto_atualiza_sozinho_e_da_para_desligar()
    {
        Open();
        Pass(FeedViewModel.Every.TotalSeconds);
        Assert.Equal(2, Lists);
        _settings.Data.Feed.Auto = false;
        Pass(2 * FeedViewModel.Every.TotalSeconds);
        Assert.Equal(2, Lists);
        _ = _feed.LoadAsync(true); // o botão Atualizar
        Assert.Equal(3, Lists);
    }

    [Fact]
    public void Fica_guardado_sem_nomes_e_sem_o_usuario_acompanhado()
    {
        Open();
        _feed.LoadOlder();
        Pass(5);
        Assert.Equal("2 3 1 4 5", Ids);
        _feed.Dispose();
        var file = File.ReadAllText(Path.Combine(_folder.Path, "desktop_feed.json"));
        Assert.DoesNotContain("Bruna", file);
        Assert.DoesNotContain("jogador", file, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Conquista 1\"", file);
        _site.Periods.Clear();
        _feed = Create(new Settings(_folder.Path));
        _feed.IsOpen = true;
        Assert.Equal("2 3 4 5", Ids); // antes de qualquer pessoa ser consultada
        Pass(5);
        Assert.Equal(("jogador", "2 3 1 4 5"), (Asked, Ids));
    }

    [Fact]
    public void Um_arquivo_estragado_nao_derruba_o_mural()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "desktop_feed.json"), "{\"Spans\":{\"B\":null},\"Unlocks\":[null,{\"Id\":9}]}");
        Open();
        Assert.Equal("2 3 1 4", Ids);
    }

    [Fact]
    public void Quem_esta_escondido_nao_gasta_consulta()
    {
        _settings.Data.Feed.Hidden.Add("B");
        Open();
        Assert.Equal(("jogador C", "1"), (Asked, Ids));
        _feed.Show([_feed.People[1]], true);
        Pass(2);
        Assert.Equal(("jogador C B", "2 3 1 4"), (Asked, Ids));
        _feed.Show([_feed.People[1]], false);
        _feed.Show([_feed.People[1]], true);
        Pass(2);
        Assert.Equal(("jogador C B", "2 3 1 4"), (Asked, Ids)); // já estava em dia
        _feed.Show(_feed.People, false);
        Assert.Empty(_feed.Lines);
        Assert.Equal(3, new Settings(_folder.Path).Data.Feed.Hidden.Count);
    }

    [Fact]
    public void Esconder_no_meio_da_busca_tira_a_pessoa_da_fila()
    {
        _feed.IsOpen = true;
        _feed.Tick();
        _feed.Show([_feed.People[1]], false);
        Pass(4);
        Assert.Equal(("jogador C", false), (Asked, _feed.IsRunning));
    }

    [Fact]
    public void Deixar_de_seguir_tira_do_mural_e_voltar_comeca_do_zero()
    {
        Open();
        _feed.Show([_feed.People[1]], false);
        var bruna = _site.Follows[0];
        _site.Follows.RemoveAt(0);
        Reopen();
        Assert.Equal(("1", 2, 0), (Ids, _feed.People.Count, _settings.Data.Feed.Hidden.Count));
        _site.Follows.Add(bruna);
        Reopen();
        Assert.Contains("B", Asked.Split(' '));
        Assert.Equal("2 3 1 4", Ids);
    }

    [Fact]
    public void Trocar_de_usuario_tira_o_de_antes()
    {
        Open();
        _site.WonBy["Fulana"] = [new(Start - 4 * Hour, 7)];
        _ = _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        Pass(5);
        Assert.Equal(("Fulana", "2 3 7 4"), (_feed.People[0].Name, Ids));
        // alguém que a conta já segue: uma vez só
        _site.Follows.Add(new("F", "Fulana", 77, 0));
        _site.WonBy["F"] = _site.WonBy["Fulana"];
        Reopen();
        Assert.Equal((3, "2 3 7 4"), (_feed.People.Count, Ids));
        Assert.DoesNotContain(_feed.People, p => p.IsMe);
    }

    [Fact]
    public void Descer_pula_os_periodos_vazios_e_para_para_perguntar()
    {
        Open();
        _feed.LoadOlder();
        Pass(5);
        Assert.Equal("2 3 1 4 5", Ids);
        _site.Periods.Clear();
        _feed.LoadOlder(); // nada mais: três períodos, três pessoas, e para
        Pass(20);
        Assert.Equal((9, false, false), (_site.Periods.Count, _feed.IsRunning, _feed.IsOver));
        Assert.True(_feed.Since < Start - 5 * FeedPlan.Window + Day);
    }

    [Fact]
    public void Softcore_da_para_desligar()
    {
        Open();
        _settings.Data.Feed.Softcore = false;
        _feed.Save();
        Assert.Equal("2 1 4", Ids);
    }

    [Fact]
    public void Um_periodo_cheio_vem_inteiro()
    {
        _site.WonBy["B"] = Enumerable.Range(1, 1200).Select(i => new FakeSite.Win(Start - TimeSpan.FromMinutes(i), i)).ToList();
        Open();
        Assert.Equal(1200, _feed.CountOf(_feed.People[1]));
    }

    // ---------- erros ----------

    [Fact]
    public void Uma_pessoa_com_erro_nao_impede_as_outras()
    {
        _site.Broken.Add("B");
        Open();
        Assert.Equal(("1", "Bruna", null), (Ids, string.Join(" ", _feed.Skipped), _feed.Stopped));
        _site.Broken.Clear();
        _site.Periods.Clear();
        _feed.Retry();
        Pass(3);
        Assert.Contains("B", Asked);
        Assert.Equal(("2 3 1 4", 0), (Ids, _feed.Skipped.Count));
        // para trás, pular alguém deixaria um buraco: para e deixa tentar de novo
        _site.Broken.Add("C");
        _feed.LoadOlder();
        Pass(5);
        Assert.Equal((ApiErrorKind.Server, true, "2 3 1 4"), (_feed.Stopped!.Kind, _feed.IsOlder, Ids));
        _site.Broken.Clear();
        _feed.Retry();
        Pass(5);
        Assert.Equal((null, "2 3 1 4 5"), (_feed.Stopped, Ids));
    }

    [Fact]
    public void O_site_pede_para_esperar_e_a_busca_continua_sozinha()
    {
        _feed.IsOpen = true;
        _feed.Tick();
        _site.Status = HttpStatusCode.TooManyRequests; // 77 segundos
        Pass(2);
        var calls = _site.Calls.Count;
        Assert.InRange(_feed.Wait.TotalSeconds, 70, 77);
        _site.Status = HttpStatusCode.OK;
        Pass(60);
        Assert.Equal((calls, true), (_site.Calls.Count, _feed.IsRunning));
        Pass(25);
        Assert.Equal(("2 3 1 4", false), (Ids, _feed.IsRunning));
    }

    [Fact]
    public void Sem_internet_avisa_e_tenta_de_novo()
    {
        _site.Offline = true;
        Open();
        Assert.Equal((ApiErrorKind.Network, null), (_feed.Error!.Kind, _feed.Following));
        _site.Offline = false;
        _feed.Retry();
        Pass(5);
        Assert.Equal((null, "2 3 1 4"), (_feed.Error, Ids));
        _site.Offline = true;
        Pass(FeedViewModel.Every.TotalSeconds);
        Assert.Equal((ApiErrorKind.Network, "2 3 1 4"), (_feed.Error!.Kind, Ids)); // o que já veio fica
    }
}
