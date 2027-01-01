using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class CollectionTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new() { Friend = "Fulana" };
    readonly Settings _settings;
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly GameLibrary _library;
    readonly ProfileViewModel _profile;
    readonly CollectionViewModel _games;
    DateTime _now = new(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc);

    public CollectionTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path) { Data = { Username = "jogador" } };
        _site.Progress =
        [
            FakeSite.Progressed(11, "Recém-começado", 1, 4, last: "2026-12-26T12:00:00+00:00"), FakeSite.Progressed(12, "Âmbar", 27, 30, "beaten-hardcore", "2026-11-10T12:00:00+00:00", "Nintendo 64", "2026-12-20T12:00:00+00:00"),
            FakeSite.Progressed(13, "~Hack~ Completo", 40, 40, "mastered", "2024-11-03T12:00:00+00:00", last: "2024-11-03T12:00:00+00:00"), FakeSite.Progressed(14, "Cresceu", 40, 44, "mastered", "2026-11-20T12:00:00+00:00", last: "2026-11-20T12:00:00+00:00"),
            FakeSite.Progressed(15, "Só softcore", 0, 20, "completed"), FakeSite.Progressed(16, "Base [Subset - Bônus]", 2, 8, console: "SNES/Super Famicom", last: "2026-12-24T12:00:00+00:00"),
        ];
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        var images = new ImageCache(Path.Combine(_folder.Path, "img"), _site);
        _model = new MainViewModel(_watcher, _settings, images);
        _library = new GameLibrary(_watcher, () => _now);
        _profile = new ProfileViewModel(_watcher, _model, _library, _settings, images, () => _now);
        _games = new CollectionViewModel(_watcher, _library, _settings, images, () => _now);
    }

    public void Dispose()
    {
        _games.Dispose();
        _profile.Dispose();
        _library.Dispose();
        _model.Detach();
        _folder.Dispose();
    }

    int Lists => _site.Calls.Count(c => c == "GetUserCompletionProgress");
    int Sets => _site.Calls.Count(c => c == "GetGameInfoAndUserProgress");
    string Names() => string.Join("|", _games.Shown.Select(g => g.Name));
    static Collected Made(int id, DateTime? at, string award = "mastered", int earned = 10, int total = 10, string console = "Wii") => new(new(id, "Jogo " + id, "", console, total, earned, at, award, at));
    static DateTime Noon(int year, int month, int day) => new(year, month, day, 15, 0, 0, DateTimeKind.Utc); // o mesmo dia nos fusos das Américas e da Europa

    [Fact]
    public void So_hardcore_conta_e_cada_jogo_sabe_em_que_pe_esta()
    {
        _games.IsOpen = true;
        Assert.Equal([11, 16, 12, 14, 13], _games.Shown.Select(g => g.Id)); // sem o que só tem softcore, da conquista mais nova para a mais antiga
        Collected Of(int id) => _games.Shown.Single(g => g.Id == id);
        Assert.Equal((Standing.Playing, Standing.Beaten, Standing.Mastered, Standing.Mastered), (Of(11).Standing, Of(12).Standing, Of(13).Standing, Of(14).Standing)); // o título continua se o set cresce
        Assert.Equal(("Completo", "Hack", "Base", "Subset: Bônus", "SNES", true), (Of(13).Name, Of(13).Tags.Single(), Of(16).Name, Of(16).Tags.Single(), Of(16).Console, Of(16).IsSubset));
        Assert.Equal((10, 20), (Of(12).At!.Value.Day, Of(12).Last!.Value.Day)); // zerado num dia, e a última conquista em outro
        // um set que o site desfez não tem conquistas, mas o título fica
        Assert.True(Collected.Counts(new(1, "Desfeito", "", "Wii", 0, 0, null, "mastered", _now)) && !Collected.Counts(new(1, "Nada", "", "Wii", 10, 0, null, "beaten-softcore", _now)));
    }

    [Fact]
    public void Cada_ordem_comeca_pelo_lado_que_interessa_e_inverte()
    {
        _games.IsOpen = true;
        string After(string order) { _games.SortBy(order); return Names(); }
        Assert.Equal("Âmbar|Base|Completo|Cresceu|Recém-começado", After("name"));
        Assert.Equal("Recém-começado|Cresceu|Completo|Base|Âmbar", After("name"));
        Assert.Equal("Completo|Cresceu|Âmbar|Recém-começado|Base", After("progress")); // empate em 25%: a conquista mais nova
        Assert.Equal("Recém-começado|Âmbar|Cresceu|Base|Completo", After("left"));
        Assert.Equal("Base|Cresceu|Recém-começado|Âmbar|Completo", After("left")); // o completo fica no fim nos dois sentidos
        Assert.Equal("Cresceu|Completo|Âmbar|Base|Recém-começado", After("size"));
        Assert.Equal("Âmbar|Recém-começado|Cresceu|Completo|Base", After("console"));
        Assert.Equal("Recém-começado|Base|Âmbar|Cresceu|Completo", After("last"));
        Assert.True(new Settings(_folder.Path).Data.Collection is { Order: "last", Down: true });
        // sem data, no fim nos dois sentidos
        Collected[] some = [Made(1, null), Made(2, Noon(2020, 1, 1)), Made(3, Noon(2021, 1, 1))];
        Assert.Equal([3, 2, 1], CollectionOrder.Sort(some, "last", true).Select(g => g.Id));
        Assert.Equal([2, 3, 1], CollectionOrder.Sort(some, "last", false).Select(g => g.Id));
    }

    [Fact]
    public void Filtros_se_juntam_e_as_contagens_dizem_o_que_cada_um_mostraria()
    {
        _games.IsOpen = true;
        Assert.Equal((5, 2, 1, 2), (_games.CountOf(null), _games.CountOf(Standing.Playing), _games.CountOf(Standing.Beaten), _games.CountOf(Standing.Mastered)));
        _games.Standing = Standing.Playing;
        Assert.Equal("Recém-começado|Base", Names());
        _games.Console = "SNES";
        Assert.Equal(("Base", 1, 0), (Names(), _games.CountOf(null), _games.CountOf(Standing.Mastered)));
        _games.Find = "BONUS"; // sem acento, e na parte do título que virou etiqueta
        Assert.Equal("Base", Names());
        _games.Find = "nada";
        Assert.Empty(_games.Shown);
        var turn = _games.Turn;
        _games.ClearFilters();
        Assert.Equal((5, turn + 1), (_games.Shown.Count, _games.Turn));
        Assert.Equal([("Nintendo 64", 1), ("PlayStation 2", 3), ("SNES", 1)], _games.Consoles);
        _settings.Data.Collection.Subsets = false;
        _games.Console = "SNES";
        _games.Save(); // o console escolhido ficou sem nenhum jogo: o filtro sai sozinho
        Assert.Equal(("", 4, 1), (_games.Console, _games.Shown.Count, Lists));
    }

    [Fact]
    public void Prateleiras_por_console_por_ano_ou_sem_separar()
    {
        Collected[] some = [Made(1, Noon(2026, 5, 1), console: "Wii"), Made(2, Noon(2024, 5, 1), console: "SNES/Super Famicom"), Made(3, Noon(2026, 2, 1), console: "SNES/Super Famicom"), Made(4, null, console: "Arcade")];
        string Of(string group) => string.Join(" ", CollectionOrder.Shelves(some, group).Select(s => $"{s.Title}:{string.Join(",", s.Games.Select(g => g.Id))}"));
        Assert.Equal("SNES:2,3 Arcade:4 Wii:1", Of("console")); // primeiro a que tem mais; dentro, a ordem que veio
        Assert.Equal("2026:1,3 2024:2 :4", Of("year"));
        Assert.Equal(":1,2,3,4", Of("none"));
        Assert.Empty(CollectionOrder.Shelves([], "none"));
    }

    [Fact]
    public void Linha_do_tempo_mes_a_mes_com_os_em_andamento_na_ponta_de_agora()
    {
        Collected[] some = [Made(1, Noon(2026, 12, 20)), Made(2, Noon(2026, 12, 5), "beaten-hardcore", 5), Made(3, Noon(2025, 12, 5)), Made(4, Noon(2026, 12, 26), "", 3), Made(5, null), Made(6, Noon(2020, 1, 1), "", 3)];
        string Of(bool oldest) => string.Join(" ", CollectionOrder.Months(some, oldest).Select(m => $"{(m.Start is { } start ? start.ToString("yyyy-MM") : m.IsPlaying ? "agora" : "sem")}:{string.Join(",", m.Games.Select(g => g.Id))}"));
        Assert.Equal("agora:4,6 2026-12:1,2 2025-12:3 sem:5", Of(false));
        Assert.Equal("2025-12:3 2026-12:2,1 agora:6,4 sem:5", Of(true));
    }

    [Fact]
    public void Marcos_de_numero_redondo_e_masterizados_de_cada_ano()
    {
        var many = Enumerable.Range(1, 620).Select(i => Made(i, Noon(2015, 1, 1).AddDays(i))).Append(Made(900, Noon(2014, 1, 1), "beaten-hardcore", 5)).Reverse().ToList();
        Assert.Equal([600, 500, 450, 400, 350, 300, 250, 200, 150, 100, 50, 25, 10, 1], CollectionOrder.Marks(many).Select(m => m.Number));
        Assert.Equal((600, 1), (CollectionOrder.Marks(many)[0].Game.Id, CollectionOrder.Marks(many)[^1].Game.Id)); // zerados não contam
        Assert.Equal([(2026, 1), (2025, 0), (2024, 2)], CollectionOrder.Years([Made(1, Noon(2024, 2, 1)), Made(2, Noon(2024, 3, 1)), Made(3, Noon(2026, 3, 1)), Made(4, null)]));
        Assert.True(CollectionOrder.Marks([]).Count == 0 && CollectionOrder.Years([]).Count == 0);
    }

    [Fact]
    public void Conquistas_de_um_jogo_em_cada_ordem()
    {
        Achievement One(int id, int order, DateTime? at, bool softcore = false) => new() { Id = id, Order = order, Earned = softcore ? _now : at, EarnedHardcore = at };
        Achievement[] set = [One(1, 4, Noon(2026, 1, 1)), One(2, 1, null), One(3, 2, Noon(2026, 3, 1)), One(4, 3, null, softcore: true), One(5, 5, Noon(2026, 3, 1)), One(6, 6, Noon(2026, 2, 1))];
        IEnumerable<int> By(string order) => CollectionOrder.SortSet(set, order).Select(a => a.Id);
        Assert.Equal([3, 1, 5, 6, 2, 4], By("unlocked")); // só em softcore ainda falta
        Assert.Equal([2, 3, 4, 1, 5, 6], By("site"));
        Assert.Equal([3, 5, 6, 1, 2, 4], By("newest")); // as que saíram juntas, na ordem do site
    }

    [Fact]
    public async Task O_perfil_e_a_colecao_dividem_a_mesma_consulta()
    {
        await _watcher.TickAsync();
        Assert.Equal(0, Lists); // fechada, não consulta
        _games.IsOpen = true;
        _games.IsOpen = false;
        _profile.IsOpen = true;
        Assert.Equal((1, 6), (Lists, _profile.Games!.Count));
        _profile.IsOpen = false;
        _now += TimeSpan.FromMinutes(9);
        _games.IsOpen = true;
        foreach (var order in CollectionOrder.All) _games.SortBy(order);
        _games.Find = "a";
        Assert.Equal(1, Lists);
        await _games.RefreshAsync();
        Assert.Equal((2, _now), (Lists, _games.UpdatedAt));
        // uma conquista nova refaz a lista com a aba aberta; fechada, só ao abrir
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-27 14:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal(3, Lists);
        _games.IsOpen = false;
        _site.Games[1][2]["DateEarnedHardcore"] = "2026-12-27 14:10:00";
        await _watcher.RefreshAsync();
        Assert.Equal(3, Lists);
        _games.IsOpen = true;
        Assert.Equal(4, Lists);
    }

    [Fact]
    public async Task Sem_resposta_o_que_havia_fica_e_a_proxima_vez_tenta_de_novo()
    {
        _site.Status = HttpStatusCode.ServiceUnavailable;
        _games.IsOpen = true;
        Assert.Equal((false, ApiErrorKind.Server, false), (_games.IsReady, _games.Error!.Kind, _games.IsLoading));
        _site.Status = HttpStatusCode.OK;
        await _games.RefreshAsync();
        Assert.Equal((true, null, 5), (_games.IsReady, _games.Error, _games.Shown.Count));
        _site.Offline = true;
        await _games.RefreshAsync();
        Assert.Equal((ApiErrorKind.Network, 5), (_games.Error!.Kind, _games.Shown.Count));
        _site.Offline = false;
        _games.IsOpen = false;
        _games.IsOpen = true;
        Assert.Null(_games.Error);
    }

    [Fact]
    public async Task As_conquistas_de_um_jogo_custam_uma_consulta_e_a_do_jogo_na_tela_nenhuma()
    {
        _settings.Data.GameId = 1;
        await _watcher.TickAsync();
        _games.IsOpen = true;
        var before = Sets;
        _games.Opened = 1;
        Assert.Equal((before, 4), (Sets, _games.DetailsOf(1)!.Achievements.Count));
        _games.Opened = 2;
        _games.Opened = 0;
        _games.Opened = 2;
        Assert.Equal((before + 1, 1), (Sets, _games.DetailsOf(2)!.Achievements.Count));
        await _games.RefreshAsync();
        Assert.Equal((before + 2, true), (Sets, _games.DetailsOf(2) != null));
        _site.Failing = "GetGameInfoAndUserProgress";
        _games.Opened = 3;
        Assert.Equal((null, ApiErrorKind.Server), (_games.DetailsOf(3), _games.ErrorOf(3)!.Kind));
        _site.Failing = "";
        await _games.FetchAsync();
        Assert.Equal((true, null), (_games.DetailsOf(3) != null, _games.ErrorOf(3)));
    }

    [Fact]
    public async Task Outro_usuario_nao_herda_nada_nem_uma_resposta_atrasada()
    {
        await _watcher.TickAsync();
        _games.IsOpen = true;
        (_games.Find, _games.Standing) = ("base", Standing.Playing);
        var gate = _site.Gates[2] = new();
        _games.Opened = 2;
        _site.Progress = [FakeSite.Progressed(99, "Da Fulana", 3, 5)];
        await _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        gate.SetResult();
        await Task.Yield();
        Assert.Equal(("Da Fulana", "", 0, null), (Names(), _games.Find, _games.Opened, _games.DetailsOf(2)));
    }

    [Fact]
    public void Um_arquivo_editado_a_mao_volta_ao_de_fabrica()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "desktop.json"), """{"Collection":{"View":"parede","Order":"sorte","Down":false,"Group":"cor","SetOrder":"x","Zoom":900}}""");
        Assert.True(new Settings(_folder.Path).Data.Collection is { View: "list", Order: "last", Down: true, Group: "console", SetOrder: "unlocked", Zoom: SizeSlider.Most });
        File.WriteAllText(Path.Combine(_folder.Path, "desktop.json"), """{"Collection":null}""");
        Assert.True(new Settings(_folder.Path).Data.Collection is { View: "list", Open: false, Marks: true, Subsets: true });
    }
}
