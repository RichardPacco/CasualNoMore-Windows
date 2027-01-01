using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class WantTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new() { Friend = "Fulana" };
    readonly Settings _settings;
    readonly Watcher _watcher;
    WantViewModel _want;
    DateTime _now = new(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc);
    bool _playing;

    public WantTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path) { Data = { Username = "jogador" } };
        _site.Wanted =
        [
            FakeSite.Want(1, "Couraça", 450, 36, "SNES/Super Famicom"), FakeSite.Want(2, "~Hack~ Maré baixa", 300, 27, "Game Boy Color"), FakeSite.Want(3, "Âncora [Subset - Bônus]", 100, 10),
            FakeSite.Want(4, "Sem conquistas", 0, 0), FakeSite.Want(5, "Deriva", 400, 20, "Dreamcast"), FakeSite.Want(6, "Ninguém terminou", 200, 12),
        ];
        _site.Numbers[1] = FakeSite.Number((9.2, 40), (5.1, 80), 1000, (700, 900, false), (110, 48, false));
        _site.Numbers[2] = FakeSite.Number((3, 4), (2, 9), 200, (600, 100, true), (0, 50, true));
        _site.Numbers[3] = FakeSite.Number((0.5, 12), (0, 0), 50, (120, 25, false));
        _site.Numbers[5] = FakeSite.Number((14, 30), (8.4, 3), 500, (1000, 5, true));
        _site.Numbers[6] = FakeSite.Number((0, 0), (0, 0), 0);
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        _want = Create(_settings);
    }

    WantViewModel Create(Settings settings) => new(_watcher, settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site), () => _playing, () => _now);

    public void Dispose()
    {
        _want.Dispose();
        _folder.Dispose();
    }

    int Lists => _site.Calls.Count(c => c == "GetUserWantToPlayList");
    string Order => string.Join(" ", _want.Shown.Select(e => e.Game.Id));
    WantEntry One(int id) => _want.Shown.Single(e => e.Game.Id == id);
    void Pass(double seconds) { for (var i = 0; i < Math.Round(seconds * 5); i++) { _now = _now.AddSeconds(0.2); _want.Tick(); } }

    [Theory]
    [InlineData("~Hack~ Maré baixa", "Maré baixa", "Hack")]
    [InlineData("~Hack~ ~Demo~ Um", "Um", "Hack, Demo")]
    [InlineData("Jogo [Subset - Bônus]", "Jogo", "Subset: Bônus")]
    [InlineData("~Homebrew~ Dois [Subset - Sem dano]", "Dois", "Homebrew, Subset: Sem dano")]
    [InlineData("Jogo [Disco 2]", "Jogo [Disco 2]", "")]
    [InlineData("~Hack~", "~Hack~", "")]
    public void As_marcas_do_titulo_viram_etiquetas(string title, string name, string tags)
    {
        var game = new WantedGame(1, title, "", "SNES/Super Famicom", 0, 0);
        Assert.Equal((name, tags, "SNES"), (game.Name, string.Join(", ", game.Tags), game.ShortConsole));
    }

    [Fact]
    public void Fechada_nao_consulta_nada()
    {
        Pass(5);
        Assert.DoesNotContain("GetUserWantToPlayList", _site.Calls);
        _want.IsOpen = true;
        Assert.Equal((1, 1), (Lists, _site.Asked.Count)); // a lista e o primeiro jogo; os outros, um por segundo
        _want.IsOpen = false;
        _want.IsOpen = true;
        Assert.Equal(1, Lists); // ainda é nova
        _now = _now.AddMinutes(11);
        _want.IsOpen = false;
        _want.IsOpen = true;
        Assert.Equal(2, Lists);
        _ = _want.LoadAsync(true); // o botão Atualizar
        Assert.Equal(3, Lists);
    }

    [Fact]
    public void Busca_um_jogo_por_segundo_e_guarda_no_computador()
    {
        _want.IsOpen = true;
        Assert.Equal((true, 1, 5), (_want.Fetcher.IsRunning, _want.Fetcher.Done, _want.Fetcher.Total)); // o sem conquistas não tem o que buscar
        Pass(0.8);
        Assert.Single(_site.Asked);
        Pass(2);
        Assert.Equal(3, _site.Asked.Count);
        _want.IsOpen = false; // continua com a aba fechada
        Pass(5);
        Assert.Equal((false, "1 2 3 5 6"), (_want.Fetcher.IsRunning, string.Join(" ", _site.Asked.Order())));
        _want.IsOpen = true;
        Assert.Equal((5, 5), _want.Known);

        // outro dia, outra vez aberto: nada a buscar
        _want.Dispose();
        _want = Create(new Settings(_folder.Path));
        _want.IsOpen = true;
        Pass(3);
        Assert.Equal((5, (5, 5)), (_site.Asked.Count, _want.Known));
        Assert.Equal(9.2 * 3600, One(1).Stats!.Mastery!.Value, 1);
        // um jogo novo na lista: só ele
        _site.Wanted.Add(FakeSite.Want(7, "Novo", 50, 5));
        _site.Numbers[7] = FakeSite.Number((1, 9), (1, 9), 10, (60, 5, false));
        _ = _want.LoadAsync(true);
        Pass(3);
        Assert.Equal((6, 7), (_site.Asked.Count, _site.Asked[^1]));
    }

    [Fact]
    public void Os_numeros_sao_os_do_app_mobile()
    {
        _want.IsOpen = true;
        Pass(8);
        string Text(int id, string column) => WantViewModel.Text(One(id), column) ?? "-";
        Assert.Equal(("~9,2 h", "~5,1 h", "49", "810", "1,80x", "nenhuma", "4,8%", "1.000"), (Text(1, "mastery"), Text(1, "beat"), Text(1, "rate"), Text(1, "retro"), Text(1, "ratio"), Text(1, "missable"), Text(1, "rarest"), Text(1, "players")));
        Assert.Equal(("~30 min", "-", "2", true, false), (Text(3, "mastery"), Text(3, "beat"), Text(2, "missable"), One(2).FewMastery, One(2).FewBeat));
        Assert.Equal(("-", "-", "-", "-", "200"), (Text(6, "mastery"), Text(6, "players"), Text(6, "rarest"), Text(6, "missable"), Text(6, "points"))); // sem o dado não é zero
        Assert.True(One(5).FewBeat);
        Lang.Use("en");
        Assert.Equal(("~9.2 h", "1.80x", "none"), (Text(1, "mastery"), Text(1, "ratio"), Text(1, "missable")));
        Lang.Use("pt");
    }

    [Theory]
    [InlineData("0.5 h", 1800, "~30 min")]
    [InlineData("quase 1 h", 3580, "~1 h")]
    [InlineData("um minuto", 10, "~1 min")]
    [InlineData("redondo", 7200, "~2 h")]
    [InlineData("grande", 5400000, "~1.500 h")]
    public void Horas_por_extenso(string _, int seconds, string text) => Assert.Equal(text, WantViewModel.Hours(seconds));

    [Fact]
    public void Ordens_com_quem_nao_tem_o_dado_sempre_no_fim()
    {
        _want.IsOpen = true;
        Pass(8);
        Assert.Equal("3 2 1 5 6", Order); // o tempo de mastery, do menor para o maior
        _want.SortBy("mastery");
        Assert.Equal("5 1 2 3 6", Order); // de novo inverte
        foreach (var (order, down, first, last) in new[]
                 {
                     ("points", true, "1 5 2 6 3", "3 6 2 5 1"), ("rate", true, "3 2 1 5 6", "5 1 2 3 6"), ("beat", false, "2 1 5 3 6", "5 1 2 3 6"), ("retro", true, "5 1 2 3 6", "3 2 1 5 6"),
                     ("missable", false, "3 1 5 2 6", "2 5 3 1 6"), ("rarest", true, "3 2 1 5 6", "5 1 2 3 6"), ("players", true, "1 5 2 3 6", "3 2 5 1 6"), ("ratio", false, "3 1 2 5 6", "5 2 1 3 6"),
                     ("name", false, "3 1 5 2 6", "6 2 5 1 3"), ("achievements", true, "1 2 5 6 3", "3 6 5 2 1"), ("console", false, "5 2 3 6 1", "1 3 6 2 5"),
                 })
        {
            _want.SortBy(order);
            Assert.Equal((order, down, first), (_want.Options.Order, _want.Options.Down, Order));
            _want.SortBy(order);
            Assert.Equal((order, last), (order, Order));
        }
        Assert.Equal(("console", true), (new Settings(_folder.Path).Data.Want.Order, new Settings(_folder.Path).Data.Want.Down)); // fica salva
    }

    [Fact]
    public void Filtros()
    {
        _want.IsOpen = true;
        _want.NoMissable = true;
        _want.SortBy("name");
        Assert.Equal("1", Order); // dos outros ainda não dá para saber
        Pass(8);
        Assert.Equal("3 1", Order);
        _want.NoMissable = false;
        _want.Limit = 5;
        Assert.Equal("3 2", Order); // quem não tem o tempo fica de fora
        _want.Limit = 10;
        Assert.Equal("3 1 2", Order);
        _want.Find = " HACK ";
        Assert.Equal(("2", true), (Order, _want.IsFiltered));
        _want.Find = "couraca"; // sem acento também acha
        Assert.Equal("1", Order);
        _want.ClearFilters();
        Assert.Equal(("3 1 5 2 6", false), (Order, _want.IsFiltered));
        Assert.Equal("Dreamcast 1, Game Boy Color 1, PlayStation 2 2, SNES 1", string.Join(", ", _want.Consoles.Select(c => $"{c.Name} {c.Count}")));
        _want.Console = "PlayStation 2";
        Assert.Equal("3 6", Order);
        (_want.Options.Hacks, _want.Options.Subsets, _want.Options.Empty) = (false, false, true);
        _want.Save();
        Assert.Equal("6 4", Order);
        _want.Console = "";
        Assert.Equal("1 5 6 4", Order);
        _site.Wanted.Clear();
        _want.Console = "Dreamcast";
        _ = _want.LoadAsync(true);
        Assert.Equal((0, ""), (_want.Games!.Count, _want.Console));
    }

    [Fact]
    public void Atualizar_um_jogo_so()
    {
        _want.IsOpen = true;
        Pass(8);
        var asked = _site.Asked.Count;
        _site.Numbers[1] = FakeSite.Number((8, 41), (5, 81), 1100, (900, 900, true));
        _now = _now.AddDays(20);
        _ = _want.UpdateAsync(1);
        Assert.Equal((asked + 1, 1, 0, "Atualizado agora", ""), (_site.Asked.Count, _site.Asked[^1], _want.Updating, _want.NoteOf(1), _want.NoteOf(2)));
        Assert.Equal(("~8 h", _now), (WantViewModel.Text(One(1), "mastery"), One(1).Stats!.At));
        Assert.Equal(_now, new Settings(_folder.Path).Stats.Of(1)!.At); // já está no disco
        _site.Offline = true;
        _ = _want.UpdateAsync(1);
        Assert.Equal((Lang.T("errNetwork"), "~8 h"), (_want.NoteOf(1), WantViewModel.Text(One(1), "mastery"))); // o que havia continua
        _site.Offline = false;

        // no meio da busca de todos, sem esperar por ela
        _want.UpdateAll();
        Pass(1);
        _ = _want.UpdateAsync(5);
        Assert.Equal(("Atualizado agora", true), (_want.NoteOf(5), _want.Fetcher.IsRunning));
    }

    [Fact]
    public void Hashes_so_do_jogo_escolhido_uma_vez_e_guardados()
    {
        _site.Hashes[5] = [FakeSite.Hash("Deriva (USA).chd", "BBBB2222", "redump"), FakeSite.Hash("Deriva (Japan) (Ru).chd", "aaaa1111", "redump", "rapatches", "novidade"), FakeSite.Hash("repetido", "aaaa1111"), FakeSite.Hash("sem hash", "")];
        _want.IsOpen = true;
        // enquanto os números chegam, o primeiro da lista muda sozinho: só o que a pessoa escolheu conta
        _want.Show(1, chosen: false);
        Pass(2);
        Assert.Empty(_site.HashesAsked);
        Assert.False(_want.WantsHashes(1));
        // passando por vários, só o último
        foreach (var id in new[] { 2, 3, 6, 5 }) { _want.Show(id, chosen: true); Pass(0.2); }
        Assert.Empty(_site.HashesAsked);
        Assert.True(_want.WantsHashes(5));
        Pass(1);
        Assert.Equal([5], _site.HashesAsked);
        Assert.Equal([("Deriva (Japan) (Ru).chd", "aaaa1111", "Redump, RAPatches, novidade"), ("Deriva (USA).chd", "bbbb2222", "Redump")], _want.HashesOf(5)!.Select(h => (h.Name, h.Md5, h.Source)));
        // de volta ao mesmo, e até com o app aberto de novo, não pergunta outra vez; um jogo sem nenhum também não
        foreach (var id in new[] { 6, 5, 6 }) { _want.Show(id, chosen: true); Pass(1); }
        Assert.Equal([5, 6], _site.HashesAsked);
        Assert.Empty(_want.HashesOf(6)!);
        Assert.Equal(2, new Settings(_folder.Path).Hashes.Of(5)!.Count);
        // nem um ano depois: só quando a pessoa atualizar o jogo
        _now = _now.AddDays(365);
        Pass(1);
        // e um jogo que ainda não tem set não tem o que aceitar
        _want.Options.Empty = true;
        _want.Save();
        Assert.Contains(_want.Shown, e => e.Game.Id == 4);
        _want.Show(4, chosen: true);
        Pass(1);
        Assert.Equal([5, 6], _site.HashesAsked);
    }

    [Fact]
    public async Task Hashes_vem_de_novo_quando_o_jogo_e_atualizado()
    {
        _site.Hashes[5] = [FakeSite.Hash("Deriva (USA).chd", "aaaa")];
        _want.IsOpen = true;
        Pass(20);
        foreach (var id in new[] { 5, 6, 1 }) { _want.Show(id, chosen: true); Pass(1); }
        // um jogo: junto com os números dele, e uma vez só, mesmo com a ficha aberta nele
        _site.Hashes[1] = [FakeSite.Hash("Couraça (Brasil).sfc", "cccc")];
        _site.HashGate = new();
        var update = _want.UpdateAsync(1);
        Pass(2);
        _site.HashGate.SetResult();
        await update;
        Pass(2);
        Assert.Equal([5, 6, 1, 1], _site.HashesAsked);
        Assert.Equal("cccc", Assert.Single(_want.HashesOf(1)!).Md5);
        // todos: os do jogo da ficha vêm logo, e os outros, só quando a pessoa os abrir; até lá, ficam os que já havia
        _site.Hashes[5] = [FakeSite.Hash("Deriva (USA) (Rev 1).chd", "bbbb")];
        _want.UpdateAll();
        Pass(20);
        Assert.Equal([5, 6, 1, 1, 1], _site.HashesAsked);
        Assert.Equal("aaaa", _want.HashesOf(5)![0].Md5);
        Assert.True(new Settings(_folder.Path).Hashes is var saved && saved.Needs(5) && saved.Needs(6) && !saved.Needs(1)); // vale também com o app aberto de novo
        _want.Show(5, chosen: true);
        Pass(3);
        Assert.Equal([5, 6, 1, 1, 1, 5], _site.HashesAsked);
        Assert.Equal("bbbb", _want.HashesOf(5)![0].Md5);
        // sem resposta do site, os antigos continuam na ficha, sem insistir
        _site.Failing = "GetGameHashes";
        var calls = _site.Calls.Count(c => c == "GetGameHashes");
        _want.UpdateAll();
        Pass(20);
        Assert.Equal((calls + 1, "bbbb", null), (_site.Calls.Count(c => c == "GetGameHashes"), _want.HashesOf(5)![0].Md5, _want.HashesErrorOf(5)));
    }

    [Fact]
    public async Task Hashes_com_erro_dizem_o_motivo_e_nao_insistem_sozinhos()
    {
        _want.IsOpen = true;
        Pass(20);
        _site.Failing = "GetGameHashes";
        _want.Show(1, chosen: false); // com os números prontos, o primeiro da lista também vale
        Pass(10);
        Assert.True(_want.HashesErrorOf(1) is { Kind: ApiErrorKind.Server } && _want.HashesOf(1) == null && _site.Calls.Count(c => c == "GetGameHashes") == 1);
        _site.Failing = "";
        await _want.AskHashesAsync(1);
        Assert.True(_want.HashesErrorOf(1) == null && _want.HashesOf(1) is { Count: 0 });
        // Atualizar este jogo os traz de novo
        _site.Hashes[1] = [FakeSite.Hash("Couraça (Brasil).sfc", "cccc")];
        await _want.UpdateAsync(1);
        Assert.Equal("cccc", Assert.Single(_want.HashesOf(1)!).Md5);
        // mesmo depois de um erro na ficha: ele some
        _site.Failing = "GetGameHashes";
        _want.Show(3, chosen: true);
        Pass(1);
        Assert.NotNull(_want.HashesErrorOf(3));
        _site.Failing = "";
        await _want.UpdateAsync(3);
        Assert.True(_want.HashesErrorOf(3) == null && _want.HashesOf(3) is { Count: 0 });
        // desligados, nenhuma consulta
        _want.Options.Hashes = false;
        var asked = _site.HashesAsked.Count;
        _want.Show(2, chosen: true);
        Pass(3);
        await _want.UpdateAsync(2);
        Assert.Equal(asked, _site.HashesAsked.Count);
    }

    [Fact]
    public void Atualizar_todos_comeca_pelos_que_faltam_e_segue_pelos_mais_antigos()
    {
        _want.Options.Auto = false;
        _want.IsOpen = true;
        Pass(3);
        Assert.Equal((0, (0, 5)), (_site.Asked.Count, _want.Known)); // só quando a pessoa pedir
        _ = _want.UpdateAsync(5);
        Pass(3);
        _ = _want.UpdateAsync(1);
        _site.Asked.Clear();
        _want.UpdateAll();
        Pass(3);
        _want.Stop();
        Pass(5);
        Assert.Equal((false, 4), (_want.Fetcher.IsRunning, _site.Asked.Count));
        Assert.Equal("2 3 6 5", string.Join(" ", _site.Asked));
        _want.UpdateAll(); // continua de onde parou: agora o 1 é o mais antigo
        Assert.Equal(1, _site.Asked[^1]);
    }

    [Fact]
    public void Parar_vale_ate_abrir_a_aba_de_novo()
    {
        _want.IsOpen = true;
        _want.Stop();
        _want.SortBy("name");
        _ = _want.LoadAsync(true);
        Pass(3);
        Assert.Equal((1, (1, 5)), (_site.Asked.Count, _want.Known));
        _want.FetchMissing(true); // o botão
        Pass(2);
        _want.Stop();
        Assert.Equal(4, _site.Asked.Count);
        _want.IsOpen = false;
        _want.IsOpen = true;
        Pass(4);
        Assert.Equal((5, 5), _want.Known);
    }

    [Fact]
    public void Espera_enquanto_a_pessoa_joga()
    {
        _want.IsOpen = true;
        _playing = true;
        Pass(20);
        Assert.Equal((1, true), (_site.Asked.Count, _want.Fetcher.IsHeld));
        _playing = false;
        Pass(1);
        Assert.Equal((2, false), (_site.Asked.Count, _want.Fetcher.IsHeld));
        _playing = true;
        _want.Insist(); // Buscar agora
        Pass(5);
        Assert.Equal(5, _site.Asked.Count);
        _want.UpdateAll(); // pedido durante o jogo: não espera
        Pass(6);
        Assert.Equal((10, false), (_site.Asked.Count, _want.Fetcher.IsRunning));
    }

    [Fact]
    public void Com_o_limite_do_site_espera_e_continua_do_mesmo_jogo()
    {
        _want.IsOpen = true;
        _site.Status = HttpStatusCode.TooManyRequests; // Retry-After de 77 s
        Pass(1);
        Assert.Equal((true, 1), (_want.Fetcher.IsRunning, _want.Fetcher.Done));
        Assert.InRange(_want.Fetcher.Wait.TotalSeconds, 70, 77);
        _site.Status = HttpStatusCode.OK;
        Pass(60);
        Assert.Single(_site.Asked);
        Pass(30);
        Assert.Equal(((5, 5), false), (_want.Known, _want.Fetcher.IsRunning));
        // e quando ele não para de pedir, a busca desiste
        _site.Status = HttpStatusCode.TooManyRequests;
        _want.UpdateAll();
        Pass(900);
        Assert.Equal((false, ApiErrorKind.RateLimit), (_want.Fetcher.IsRunning, _want.Fetcher.Error!.Kind));
        _site.Status = HttpStatusCode.OK;
        _want.Continue();
        Pass(6);
        Assert.Equal((false, null), (_want.Fetcher.IsRunning, _want.Fetcher.Error));
    }

    [Fact]
    public async Task Se_o_site_pediu_para_esperar_a_busca_tambem_espera()
    {
        var time = new FakeTime();
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data, time);
        using var want = new WantViewModel(watcher, _settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site), () => false, () => _now);
        want.IsOpen = true;
        _site.Status = HttpStatusCode.TooManyRequests;
        await watcher.TickAsync();
        _site.Status = HttpStatusCode.OK;
        for (var i = 0; i < 10; i++) { _now = _now.AddSeconds(1); want.Tick(); }
        Assert.Equal((1, true), (_site.Asked.Count, want.Fetcher.Wait > TimeSpan.FromSeconds(60)));
        time.Advance(80);
        want.Tick();
        Assert.Equal(2, _site.Asked.Count);
    }

    [Fact]
    public void Sem_internet_para_e_continua_quando_a_pessoa_quiser()
    {
        _want.IsOpen = true;
        _site.Offline = true;
        Pass(1);
        Assert.Equal((false, ApiErrorKind.Network, 1), (_want.Fetcher.IsRunning, _want.Fetcher.Error!.Kind, _want.Fetcher.Done));
        _site.Offline = false;
        Pass(10);
        Assert.Single(_site.Asked);
        _want.Continue();
        Pass(5);
        Assert.Equal((5, 5), _want.Known);
    }

    [Fact]
    public void Um_jogo_com_problema_nao_para_a_busca_e_um_que_sumiu_nao_e_pedido_sempre()
    {
        _site.Numbers.Remove(3); // o site não o conhece mais
        _want.IsOpen = true;
        _site.Failing = "GetGameProgression";
        Pass(1);
        _site.Failing = "";
        Pass(6);
        Assert.Equal((4, 5), _want.Known); // o que falhou fica sem dados até a próxima visita
        Assert.Null(One(3).Stats!.Mastery);
        _want.IsOpen = false;
        _want.IsOpen = true;
        Pass(2);
        Assert.Equal(((5, 5), 5), (_want.Known, _site.Asked.Count));
        // vários seguidos: o site está com problemas
        _site.Failing = "GetGameProgression";
        _want.UpdateAll();
        Pass(10);
        Assert.Equal(ApiErrorKind.Server, _want.Fetcher.Error!.Kind);
    }

    [Fact]
    public async Task A_lista_de_outra_pessoa_e_particular_e_nao_tira_da_conta()
    {
        var left = false;
        _watcher.AuthFailed += () => left = true;
        _want.IsOpen = true;
        await _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        Assert.Equal((true, false, null), (_want.IsPrivate, left, _want.Games));
        Pass(5);
        Assert.False(_want.Fetcher.IsRunning); // a busca era da lista de antes
        await _watcher.SwitchAsync(_watcher.Api.For("jogador"));
        Assert.Equal((false, 6), (_want.IsPrivate, _want.Games!.Count));
        // a busca que parou por erro na lista de um não deixa o aviso na do outro
        Pass(8);
        _site.Failing = "GetGameProgression";
        _want.UpdateAll();
        Pass(8);
        Assert.NotNull(_want.Fetcher.Error);
        _site.Failing = "";
        await _watcher.SwitchAsync(_watcher.Api.For("jogador"));
        Assert.Equal((null, 0, false), (_want.Fetcher.Error, _want.Fetcher.Total, _want.Fetcher.IsRunning));
    }

    [Fact]
    public void Sem_a_lista_diz_o_erro_e_mantem_a_que_ja_tinha()
    {
        _site.Failing = "GetUserWantToPlayList";
        _want.IsOpen = true;
        Assert.Equal((ApiErrorKind.Server, null, false), (_want.Error!.Kind, _want.Games, _want.IsLoading));
        _site.Failing = "";
        _ = _want.LoadAsync();
        Assert.Equal((null, 6), (_want.Error, _want.Games!.Count));
        _site.Offline = true;
        _ = _want.LoadAsync(true);
        Assert.Equal((ApiErrorKind.Network, 6), (_want.Error!.Kind, _want.Games!.Count));
    }

    [Fact]
    public void Uma_lista_de_mais_de_500_vem_inteira()
    {
        _want.Options.Auto = false;
        _site.Wanted = Enumerable.Range(1, 1100).Select(i => FakeSite.Want(i, $"Jogo {i}", 100, 10)).ToList();
        _want.IsOpen = true;
        Assert.Equal((3, 1100), (Lists, _want.Shown.Count));
    }

    [Fact]
    public async Task Os_dados_que_Jogando_busca_servem_a_lista()
    {
        using var play = new PlayViewModel(_watcher, new MainViewModel(_watcher, _settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site)), _settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site), () => _now);
        _settings.Data.GameId = 1;
        await _watcher.TickAsync();
        Assert.Equal("1", string.Join(" ", _site.Asked));
        _want.IsOpen = true;
        Pass(8);
        Assert.Equal((5, 1), (_site.Asked.Count, _site.Asked.Count(id => id == 1)));
        Assert.NotNull(One(1).Stats);
    }

    [Fact]
    public async Task Limpar_o_app_apaga_os_dados_e_a_busca_nao_os_traz_de_volta()
    {
        _want.IsOpen = true;
        Pass(8);
        Assert.True(File.Exists(Path.Combine(_folder.Path, "desktop_stats.json")));
        Assert.True(await _settings.EraseAsync());
        _want.UpdateAll();
        Pass(8);
        Assert.False(File.Exists(Path.Combine(_folder.Path, "desktop_stats.json")));
    }

    [Fact]
    public void Opcoes_e_dados_estragados_no_arquivo_nao_impedem_de_abrir()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "desktop.json"), """{"Want":{"Order":"x","Down":true,"Columns":null}}""");
        File.WriteAllText(Path.Combine(_folder.Path, "desktop_stats.json"), "[1,");
        var settings = new Settings(_folder.Path);
        Assert.Equal(("mastery", false, 8, null), (settings.Data.Want.Order, settings.Data.Want.Down, settings.Data.Want.Columns.Count, settings.Stats.Of(1)));
        File.WriteAllText(Path.Combine(_folder.Path, "desktop.json"), """{"Want":null}""");
        Assert.True(new Settings(_folder.Path).Data.Want.Auto);
    }
}
