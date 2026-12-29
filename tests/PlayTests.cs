using CasualNoMore;

namespace CasualNoMore.Tests;

public class PlaySessionTests
{
    DateTime _now = new(2026, 12, 27, 20, 0, 0, DateTimeKind.Utc);
    static Achievement Won(int id, int points = 5) => new() { Id = id, Points = points, EarnedHardcore = DateTime.UtcNow };

    [Fact]
    public void Sessao_comeca_com_um_sinal_novo_e_acaba_depois_de_um_tempo_sem_nenhum()
    {
        var session = new PlaySession(() => _now);
        session.Signal(_now.AddHours(-3)); // jogou antes de o app abrir: não conta
        Assert.Equal((false, false, null), (session.IsPlaying, session.IsOver, session.Start));
        session.Signal(_now.AddMinutes(-1));
        Assert.True(session.IsPlaying);
        for (var i = 0; i < 6; i++) { _now = _now.AddMinutes(10); session.Signal(_now); }
        Assert.Equal((true, 61), (session.IsPlaying, (int)session.Length.TotalMinutes));
        _now += PlaySession.Quiet;
        Assert.Equal((false, true, 61), (session.IsPlaying, session.IsOver, (int)session.Length.TotalMinutes)); // o tempo parado não entra
    }

    [Fact]
    public void Pausa_curta_continua_a_mesma_sessao_e_longa_comeca_outra()
    {
        var session = new PlaySession(() => _now);
        session.Add([Won(1), Won(2, 10), new Achievement { Id = 3, Points = 50, Earned = _now }]); // a 3 é só softcore
        session.Add([Won(2, 10)]); // de novo: não repete
        Assert.Equal((2, 15), (session.Unlocks.Count, session.Points));
        var start = session.Start;
        _now = _now.AddMinutes(40);
        session.Signal(_now);
        Assert.Equal((start, 2), (session.Start, session.Unlocks.Count));
        _now = _now.AddMinutes(50);
        session.Signal(_now);
        Assert.Equal((_now, 0), (session.Start, session.Unlocks.Count));
    }

    [Fact]
    public void Sinal_do_futuro_ou_repetido_nao_estica_a_sessao()
    {
        var session = new PlaySession(() => _now);
        session.Signal(_now.AddHours(2)); // o relógio daqui está atrasado
        Assert.Equal((_now, _now), (session.Start, session.Last));
        var last = _now;
        _now = _now.AddMinutes(5);
        session.Signal(last);
        Assert.Equal(last, session.Last);
    }

    [Fact]
    public void Tempo_de_jogo_anda_sozinho_e_o_site_corrige_so_para_a_frente()
    {
        var clock = new PlayClock(() => _now);
        void Pass(int seconds, bool playing) { for (var i = 0; i < seconds; i += 30) { _now = _now.AddSeconds(30); clock.Tick(playing); } }
        clock.Set(1, TimeSpan.FromHours(6));
        clock.Tick(true);
        Pass(600, playing: true);
        Assert.Equal(TimeSpan.FromMinutes(370), clock.Played);
        clock.Set(1, TimeSpan.FromMinutes(365)); // resposta de antes do que já contou
        Assert.Equal(TimeSpan.FromMinutes(370), clock.Played);
        clock.Set(1, TimeSpan.FromMinutes(372));
        Pass(600, playing: false);
        Assert.Equal(TimeSpan.FromMinutes(372), clock.Played);
        _now = _now.AddHours(8); // o computador dormiu
        clock.Tick(true);
        Assert.Equal(TimeSpan.FromMinutes(372), clock.Played);
        clock.Set(2, TimeSpan.Zero); // outro jogo
        Assert.Equal(TimeSpan.Zero, clock.Played);
    }

    [Theory]
    [InlineData(400, 372, true)] // 28 minutos antes
    [InlineData(400, 360, false)] // cedo demais
    [InlineData(400, 430, true)] // passou um pouco
    [InlineData(400, 440, false)]
    [InlineData(10, 1, true)] // no começo do jogo, vale uma folga mínima
    [InlineData(10, 40, false)]
    [InlineData(3000, 2800, true)] // em jogos longos, a folga cresce
    public void Perto_e_um_pouco_antes_ou_um_pouco_depois(int typicalMinutes, int playedMinutes, bool near) =>
        Assert.Equal(near, PlayOrder.IsNear(new(1, typicalMinutes * 60, 50), TimeSpan.FromMinutes(playedMinutes)));
}

[Collection("Idioma")]
public sealed class PlayViewModelTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new();
    readonly Settings _settings;
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly PlayViewModel _play;
    DateTime _now = new(2026, 12, 27, 20, 0, 0, DateTimeKind.Utc);

    public PlayViewModelTests()
    {
        Lang.Use("pt");
        PlayViewModel.CommentsPause = TimeSpan.Zero;
        _settings = new Settings(_folder.Path) { Data = { Username = "jogador" } };
        // com 6 h de jogo: a 1 já saiu; 2 = 3 h, 3 = 6 h 20 (perdível), 4 = 9 h, 5 = 6 h 40; a 6 não tem tempo, e a 7 tem poucos jogadores
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2026-12-01 10:00:00"), FakeSite.Item(2, awarded: 90), FakeSite.Item(3, "missable", awarded: 20), FakeSite.Item(4, awarded: 60), FakeSite.Item(5, awarded: 30), FakeSite.Item(6, awarded: 50), FakeSite.Item(7, awarded: 40)];
        _site.Times = [(1, 600, 90), (2, 3 * 3600, 90), (3, 380 * 60, 90), (4, 9 * 3600, 90), (5, 400 * 60, 90), (7, 361 * 60, 2)];
        (_site.Playtime, _site.Seen) = (6 * 3600, _now.AddMinutes(-1));
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        var images = new ImageCache(Path.Combine(_folder.Path, "img"), _site);
        _model = new MainViewModel(_watcher, _settings, images);
        _play = new PlayViewModel(_watcher, _model, _settings, images, () => _now);
    }

    public void Dispose()
    {
        _play.Dispose();
        _model.Detach();
        _folder.Dispose();
    }

    string Order => string.Join(" ", _play.Waiting.Select(i => i.Id));
    static string Text(PlayViewModel.Row row) => row.Note;
    async Task RefreshAsync() { _now = _now.AddMinutes(1); _site.Seen = _now; await _watcher.RefreshAsync(); }

    [Fact]
    public async Task Fila_segue_o_tempo_de_jogo_com_as_fixadas_primeiro()
    {
        Assert.Equal(PlayState.NoGame, _play.State);
        await _watcher.TickAsync();
        // daqui para a frente, depois as sem tempo na ordem do site, e por último a que costuma sair antes
        Assert.Equal((PlayState.Focus, "3 5 4 6 7 2"), (_play.State, Order));
        Assert.Equal((3, false), (_play.Focus!.Id, _play.IsChosen));
        _play.Snooze(); // sem o aviso, só a ordem
        Assert.Equal(["por volta de 6 h 40", "por volta de 9 h", "50,0% de desbloqueio", "40,0% de desbloqueio", "costuma sair com 3 h"], _play.Queue.Select(Text));
        _model.TogglePin(_model.Find(4)!);
        Assert.Equal(("4 3 5 6 7 2", 4, true), (Order, _play.Focus!.Id, _play.IsChosen));
        Assert.Equal("Perdível, por volta de 6 h 20", _play.Queue.First().Note);
        _settings.Data.Play.Order = PlayOrder.BySite;
        _play.Save();
        Assert.Equal("4 2 3 5 6 7", Order);
        _settings.Data.Play.Order = PlayOrder.ByEase;
        _play.Save();
        Assert.Equal("4 2 6 7 5 3", Order);
        Lang.Use("en");
        Assert.Contains("90.0% unlock rate", _play.Queue.Select(Text).Prepend(Lang.T("unlockRate", _model.Find(2)!.Rarity)));
    }

    [Fact]
    public async Task Tempo_tipico_e_uma_consulta_por_jogo_guardada_e_a_falta_dele_nao_atrapalha()
    {
        await _watcher.TickAsync();
        await RefreshAsync();
        Assert.Single(_site.Calls, "GetGameProgression");
        using var again = new PlayViewModel(_watcher, _model, new Settings(_folder.Path), new ImageCache(_folder.Path, _site), () => _now);
        Assert.True(again.HasTimes);
        Assert.Single(_site.Calls, "GetGameProgression");
        _site.Times = [];
        var gate = _site.Gate = new();
        var loading = _watcher.WatchAsync(2);
        Assert.Equal(PlayState.Loading, _play.State); // sem esperar, a conquista em foco trocaria um instante depois
        gate.SetResult();
        await loading;
        Assert.Equal((false, "20", "40,0% de desbloqueio"), (_play.HasTimes, Order, Lang.T("unlockRate", _play.Focus!.Rarity)));
    }

    [Fact]
    public async Task Pular_passa_para_a_seguinte_fica_salvo_e_volta_de_uma_vez()
    {
        await _watcher.TickAsync();
        _play.Snooze();
        Assert.Equal((3, false), (_play.Focus!.Id, _play.CanUndo));
        _play.Skip();
        _play.Skip();
        Assert.Equal((4, "4 6 7 2", 2, true, false), (_play.Focus!.Id, Order, _play.SkippedCount, _play.CanUndo, _play.IsChosen));
        Assert.Equal([3, 5], new Settings(_folder.Path).Data.Play.Skipped[1]);
        await RefreshAsync(); // o tempo passa, e as puladas não voltam sozinhas
        Assert.Equal(("4 6 7 2", false), (Order, _play.CanUndo));
        _play.Skip();
        _play.Skip();
        _play.Undo(); // um passo por vez, do último ao primeiro
        Assert.Equal("6 7 2", Order);
        _play.Undo();
        Assert.Equal(("4 6 7 2", false), (Order, _play.CanUndo)); // os de antes, de mais de 20 segundos, não voltam mais
        _play.BringAllBack();
        Assert.Equal(("3 5 4 6 7 2", 0, false), (Order, _play.SkippedCount, new Settings(_folder.Path).Data.Play.Skipped.ContainsKey(1)));
        _play.Undo(); // trouxe todas sem querer
        Assert.Equal("4 6 7 2", Order);

        // fixar na lista uma que estava pulada a traz de volta, na frente
        _model.TogglePin(_model.Find(5)!);
        Assert.Equal(("5 4 6 7 2", true, 1), (Order, _play.IsChosen, _play.SkippedCount));
        _play.Skip(); // uma fixada também pode ser pulada, e continua fixada
        Assert.Equal((4, true), (_play.Focus!.Id, _model.Find(5)!.IsPinned));

        // pulou tudo
        while (_play.Focus != null) _play.Skip();
        Assert.Equal((PlayState.Empty, 6), (_play.State, _play.SkippedCount));
        _play.BringAllBack();
        Assert.Equal((PlayState.Focus, 5, 0), (_play.State, _play.Focus!.Id, _play.SkippedCount));
    }

    [Fact]
    public async Task Pular_vale_so_para_o_jogo_na_tela_e_uma_ganha_deixa_de_contar()
    {
        await _watcher.TickAsync();
        _play.Skip();
        Assert.Equal((1, true), (_play.SkippedCount, _play.CanUndo));
        _settings.Data.FollowCurrent = false;
        await _watcher.WatchAsync(2);
        Assert.Equal((0, false), (_play.SkippedCount, _play.CanUndo));
        _play.Undo(); // nada a desfazer neste jogo
        await _watcher.WatchAsync(1);
        Assert.Equal((1, "5 4 6 7 2"), (_play.SkippedCount, Order));
        _site.Games[1][2]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        await RefreshAsync();
        Assert.Equal(0, _play.SkippedCount);
    }

    [Fact]
    public async Task Avisa_da_perdivel_por_perto_so_jogando_e_respeita_a_resposta()
    {
        _settings.Data.Play.Order = PlayOrder.BySite;
        await _watcher.TickAsync();
        Assert.Equal((3, true, "2 3 4 5 6 7"), (_play.Focus!.Id, _play.IsWarning, Order)); // passa à frente da ordem
        Assert.Empty(_play.Queue); // não há outra perdível
        _play.Snooze(); // agora não: volta ao lugar dela
        Assert.Equal((2, false, false), (_play.Focus!.Id, _play.IsWarning, _play.IsChosen));

        using var play = new PlayViewModel(_watcher, _model, _settings, new ImageCache(_folder.Path, _site), () => _now); // abriu de novo
        Assert.Equal((3, true), (play.Focus!.Id, play.IsWarning));
        play.Accept(); // vou tentar: fica na frente, sem o aviso, até sair
        Assert.Equal((3, false, true, 3), (play.Focus!.Id, play.IsWarning, play.IsChosen, new Settings(_folder.Path).Data.Play.Trying[1]));
        play.Skip();
        Assert.Equal((2, false), (play.Focus!.Id, _settings.Data.Play.Trying.ContainsKey(1)));
        play.Undo();
        Assert.Equal((3, true), (play.Focus!.Id, play.IsWarning)); // voltou à fila sem estar na frente: avisa
        play.Skip(); // desta vez, pelo aviso
        play.Undo();
        Assert.Equal((2, false, "2 3 4 5 6 7"), (play.Focus!.Id, play.IsWarning, string.Join(" ", play.Waiting.Select(i => i.Id)))); // já respondeu: não reabre na mesma hora
        _now = _now.AddSeconds(30);
        play.Tick();
        Assert.False(play.CanUndo);
    }

    [Fact]
    public async Task A_que_vai_tentar_sai_da_frente_quando_e_ganha_ou_quando_outra_e_fixada()
    {
        await _watcher.TickAsync();
        _play.Accept();
        _model.TogglePin(_model.Find(4)!);
        Assert.Equal("4 3 5 6 7 2", Order);
        _model.TogglePin(_model.Find(4)!);
        _settings.Data.Play.Trying[1] = 2;
        _play.Save();
        Assert.Equal("2 3 5 4 6 7", Order);
        _play.Snooze();
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        await RefreshAsync();
        Assert.Equal((3, false, false), (_play.Focus!.Id, _play.IsChosen, _settings.Data.Play.Trying.ContainsKey(1)));
    }

    [Fact]
    public async Task Sem_a_opcao_ou_parada_nao_avisa()
    {
        _settings.Data.Play.Warn = false;
        await _watcher.TickAsync();
        Assert.False(_play.IsWarning);
        _settings.Data.Play.Warn = true;
        _play.Save();
        Assert.True(_play.IsWarning);
        _now += PlaySession.Quiet;
        _play.Tick();
        Assert.Equal((PlayState.Over, false), (_play.State, _play.IsWarning));
        _play.Return(); // quer ver as conquistas mesmo parada
        Assert.Equal((PlayState.Focus, false), (_play.State, _play.IsWarning));
    }

    [Fact]
    public async Task Percebe_que_a_pessoa_joga_pela_data_pela_atividade_ou_pelo_tempo_de_jogo()
    {
        var started = 0;
        _play.Started += () => started++;
        (_site.Seen, _site.LastGame) = (null, 1); // o site não diz a hora
        await _watcher.TickAsync();
        Assert.Equal((false, PlayState.Focus), (_play.Session.IsPlaying, _play.State)); // não sabe: mostra as conquistas
        _site.Presence = "Capítulo 3";
        await _watcher.RefreshAsync();
        Assert.Equal((true, 1), (_play.Session.IsPlaying, started));
        _now += PlaySession.Quiet;
        _play.Tick();
        Assert.False(_play.Session.IsPlaying);
        _site.Playtime += 300;
        await _watcher.RefreshAsync();
        Assert.Equal((true, 2), (_play.Session.IsPlaying, started));
        // jogando outro jogo, com este só na tela: não é sinal
        _now += PlaySession.Quiet;
        _settings.Data.FollowCurrent = false;
        (_site.LastGame, _site.Seen) = (2, _now);
        await _watcher.RefreshAsync();
        Assert.False(_play.Session.IsPlaying);
    }

    [Fact]
    public async Task Cada_jogo_tem_a_sua_sessao()
    {
        await _watcher.TickAsync();
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        await RefreshAsync();
        Assert.Equal((true, 1), (_play.Session.IsPlaying, _play.Session.Unlocks.Count));
        _settings.Data.FollowCurrent = false;
        await _watcher.WatchAsync(2); // só olhando outro jogo
        Assert.Equal((false, 0, false), (_play.Session.IsPlaying, _play.Session.Unlocks.Count, _play.Session.IsOver));
        await _watcher.WatchAsync(1);
        Assert.Equal((true, 1), (_play.Session.IsPlaying, _play.Session.Unlocks.Count));
        (_site.LastGame, _site.Seen, _now) = (2, _now.AddMinutes(1), _now.AddMinutes(1)); // agora foi jogar o outro
        await _watcher.RefreshAsync();
        await _watcher.WatchAsync(2);
        Assert.Equal((true, 0), (_play.Session.IsPlaying, _play.Session.Unlocks.Count));
        // voltou ao primeiro bem depois: vê as conquistas, e o resumo aparece quando parar de novo
        _now += PlaySession.Quiet;
        await _watcher.WatchAsync(1);
        Assert.Equal((true, PlayState.Focus), (_play.Session.IsOver, _play.State));
        (_site.LastGame, _site.Seen) = (1, _now);
        await _watcher.RefreshAsync();
        _now += PlaySession.Quiet;
        _play.Tick();
        Assert.Equal(PlayState.Over, _play.State);
    }

    [Fact]
    public async Task Outro_usuario_tem_a_sua_sessao_e_o_seu_tempo_de_jogo()
    {
        _site.Friend = "Fulana";
        _site.FriendEarned.Add(5);
        _site.Comments[3] = [FakeSite.Comment("Jogador", "Oi!"), FakeSite.Comment("Fulana", "Boa!")];
        await _watcher.TickAsync();
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        await RefreshAsync();
        _play.Skip();
        Assert.Equal((1, true), (_play.Session.Unlocks.Count, _play.CanUndo));
        (_site.Playtime, _site.Seen) = (600, null); // ela tem 10 min de jogo, menos que o anterior
        await _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        Assert.Equal((0, false, 1, TimeSpan.FromMinutes(10)), (_play.Session.Unlocks.Count, _play.CanUndo, _play.SkippedCount, _play.Played));
        Assert.Equal((PlayState.Focus, "1 2 4 6 7"), (_play.State, Order)); // a 5 ela já tem, e a 3 continua pulada
        _play.BringAllBack();
        Assert.Single(_site.Calls, "GetGameProgression"); // o tempo típico é do jogo, e não de quem joga
        _play.Skip(); _play.Skip();
        _play.LoadComments();
        Assert.Equal(["Jogador", "Fulana"], _play.Comments!.Select(c => c.User)); // os comentários valem para todos
    }

    [Fact]
    public async Task Conquista_nova_vira_um_momento_e_conta_na_sessao()
    {
        var moments = new List<PlayViewModel.Moment>();
        _play.Unlocked += moments.AddRange;
        await _watcher.TickAsync();
        _site.Games[1][1]["DateEarnedHardcore"] = _site.Games[1][4]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        await RefreshAsync();
        Assert.Equal([("Conquista 2", "1 de 2"), ("Conquista 5", "2 de 2")], moments.Select(m => (m.Item!.Title, m.Turn)));
        Assert.All(moments, m => Assert.False(m.Ahead || m.Heading != "Conquista desbloqueada")); // em foco estava a 1, e ela continua
        Assert.Equal((2, 10), (_play.Session.Unlocks.Count, _play.Session.Points));
        moments.Clear();
        foreach (var i in new[] { 2, 3, 5, 6 }) _site.Games[1][i]["DateEarnedHardcore"] = "2026-12-27 20:01:00";
        await RefreshAsync();
        Assert.Equal((2, null, PlayState.Mastered), (moments.Count(m => m.Ahead || m.Item == null), moments[^1].Item, _play.State));
        Assert.True(moments[0].Ahead); // a que estava em foco é a primeira a passar
        Assert.Equal((5, _site.Games[1].Count), (moments.Count, _play.Mastered!.Badges.Count));
        Assert.Same(_play.Mastered, _play.Mastered); // não baixa os ícones de novo a cada atualização
    }

    [Fact]
    public async Task Comentarios_sao_de_gente_com_uma_consulta_por_conquista_vista()
    {
        _site.Comments[3] = [FakeSite.Comment("Server", "Exploradora edited this achievement's logic."), FakeSite.Comment("A", "Boa!"), FakeSite.Comment("Jogador", "Consegui na terceira tentativa."), FakeSite.Comment("C", "Suba nas caixas à esquerda.")];
        await _watcher.TickAsync();
        Assert.Null(_play.Comments);
        Assert.DoesNotContain("GetComments", _site.Calls); // só quando a tela mostra a área
        _play.LoadComments();
        Assert.Equal(["A", "Jogador", "C"], _play.Comments!.Select(c => c.User));
        await RefreshAsync();
        _play.LoadComments();
        Assert.Single(_site.Calls, "GetComments");

        // sem ninguém, a resposta também fica guardada
        _play.Skip();
        _play.LoadComments();
        _play.LoadComments();
        Assert.Empty(_play.Comments!);
        Assert.Equal(2, _site.Calls.Count(c => c == "GetComments"));

        _settings.Data.Play.Comments = false; // desligado, nem consulta
        _play.Skip();
        _play.LoadComments();
        Assert.Equal(2, _site.Calls.Count(c => c == "GetComments"));
    }

    [Fact]
    public async Task Pular_varias_seguidas_busca_so_os_comentarios_da_ultima()
    {
        await _watcher.TickAsync();
        PlayViewModel.CommentsPause = TimeSpan.FromMilliseconds(60);
        for (var i = 0; i < 3; i++) { _play.LoadComments(); _play.Skip(); }
        _play.LoadComments();
        for (var i = 0; i < 100 && _play.Comments == null; i++) await Task.Delay(20);
        Assert.NotNull(_play.Comments);
        Assert.Single(_site.Calls, "GetComments");
        Assert.Contains($"i={_play.Focus!.Id}&", _site.CommentQueries.Single() + "&");
    }

    [Fact]
    public async Task Comentarios_que_falharam_sao_pedidos_de_novo_depois_de_um_tempo()
    {
        await _watcher.TickAsync();
        _site.Status = System.Net.HttpStatusCode.ServiceUnavailable;
        _play.LoadComments();
        Assert.Equal((true, true), (_play.CommentsFailed, _play.Comments == null));
        _site.Status = System.Net.HttpStatusCode.OK;
        _play.LoadComments(); // cedo demais
        Assert.Single(_site.Calls, "GetComments");
        _now = _now.AddMinutes(1);
        _play.LoadComments();
        Assert.Equal((false, 0), (_play.CommentsFailed, _play.Comments!.Count));
    }

    [Fact]
    public async Task Sem_o_tempo_tipico_nao_ha_consulta_e_vale_a_ordem_do_site()
    {
        _settings.Data.Play.Typical = false;
        await _watcher.TickAsync();
        Assert.Equal((PlayState.Focus, "2 3 4 5 6 7", false, false), (_play.State, Order, _play.HasTimes, _play.IsWarning));
        Assert.DoesNotContain("GetGameProgression", _site.Calls);
        _settings.Data.Play.Typical = true; // ligou: busca na hora
        _play.Save();
        Assert.Equal(("3 5 4 6 7 2", true), (Order, _play.IsWarning));
        _settings.Data.Play.Typical = false; // desligou: some, sem jogar fora o que já veio
        _play.Save();
        Assert.Equal(("2 3 4 5 6 7", (TypicalTime?)null), (Order, _play.TimeOf(_model.Find(4)!)));
        _settings.Data.Play.Typical = true;
        _play.Save();
        Assert.Single(_site.Calls, "GetGameProgression");
    }

    [Fact]
    public async Task Sem_o_tempo_de_jogo_a_fila_segue_do_comeco_e_nada_avisa()
    {
        _settings.Data.Play.PlayTime = false;
        await _watcher.TickAsync();
        Assert.Equal((TimeSpan.Zero, "2 3 5 4 6 7", false), (_play.Played, Order, _play.IsWarning)); // sem saber onde a pessoa está
        Assert.Equal("Perdível, por volta de 6 h 20", _play.Queue.First().Note);
        var calls = _site.Calls.Count;
        _settings.Data.Play.PlayTime = true;
        _play.Save();
        Assert.Equal((TimeSpan.FromHours(6), true, calls), (_play.Played, _play.IsWarning, _site.Calls.Count)); // já tinha vindo com o jogo
    }

    [Fact]
    public async Task Com_a_lista_aberta_nao_consulta_o_que_so_aparece_em_Jogando()
    {
        _play.IsOpen = false;
        await _watcher.TickAsync();
        Assert.DoesNotContain("GetGameProgression", _site.Calls);
        _play.IsOpen = true;
        Assert.Equal((PlayState.Focus, "3 5 4 6 7 2"), (_play.State, Order));
        Assert.Single(_site.Calls, "GetGameProgression");
    }

    [Theory]
    [InlineData(0, "0 min")]
    [InlineData(59, "59 min")]
    [InlineData(60, "1 h")]
    [InlineData(372, "6 h 12")]
    [InlineData(6005, "100 h 05")]
    public void Tempos_por_extenso(int minutes, string text) => Assert.Equal(text, PlayViewModel.Span(TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData("""{"Play":{"TextSize":"s"}}""", 65)]
    [InlineData("""{"Play":{"TextSize":"m"}}""", 80)]
    [InlineData("""{"Play":{"TextSize":"l"}}""", 100)]
    [InlineData("""{"Play":{"TextSize":"xxl"}}""", 160)]
    [InlineData("""{"Play":{"TextSize":"x"}}""", 100)]
    [InlineData("""{"Play":{"Zoom":135}}""", 135)]
    [InlineData("""{"Play":{"Zoom":9000}}""", 200)]
    [InlineData("""{"Play":{"Zoom":-1}}""", 60)]
    public void O_tamanho_escolhido_numa_versao_anterior_continua_valendo(string file, int zoom)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), file);
        var settings = new Settings(folder.Path);
        Assert.Equal(zoom, settings.Data.Play.Zoom);
        settings.Save();
        Assert.DoesNotContain("TextSize", File.ReadAllText(Path.Combine(folder.Path, "desktop.json"))); // senão, a cada vez que abrisse, voltaria ao antigo
        Assert.Equal((zoom, 100), (new Settings(folder.Path).Data.Play.Zoom, settings.Data.Want.Zoom));
    }

    [Fact]
    public void Opcoes_estragadas_no_arquivo_voltam_ao_padrao()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), """{"Play":{"Order":"x","Size":7,"TextSize":null,"Trying":null,"Skipped":null}}""");
        var play = new Settings(folder.Path).Data.Play;
        Assert.Equal((PlayOrder.ByTime, 100, 0, 0, true), (play.Order, play.Zoom, play.Trying.Count, play.Skipped.Count, play.Open));
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), """{"Play":null}""");
        Assert.True(new Settings(folder.Path).Data.Play.Focus);
    }
}
