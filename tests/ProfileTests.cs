using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class ProfileTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new() { Friend = "Fulana" };
    readonly Settings _settings;
    readonly Watcher _watcher;
    readonly MainViewModel _model;
    readonly GameLibrary _library;
    readonly ProfileViewModel _profile;
    DateTime _now = new(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc); // um domingo, em qualquer fuso das Américas à Europa

    public ProfileTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path) { Data = { Username = "jogador" } };
        _site.Progress =
        [
            FakeSite.Progressed(11, "Recém-começado", 1, 4), FakeSite.Progressed(12, "Quase lá", 27, 30), FakeSite.Progressed(13, "Falta menos", 9, 10, "beaten-hardcore"),
            FakeSite.Progressed(14, "Completo", 40, 40, "mastered", "2026-11-03T02:52:34+00:00"), FakeSite.Progressed(15, "Ganhou mais conquistas", 40, 44, "mastered", "2026-12-20T02:52:34+00:00"),
            FakeSite.Progressed(16, "Só softcore", 0, 20, "completed"), FakeSite.Progressed(17, "Sem prêmio ainda", 8, 8),
        ];
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        var images = new ImageCache(Path.Combine(_folder.Path, "img"), _site);
        _model = new MainViewModel(_watcher, _settings, images);
        _profile = new ProfileViewModel(_watcher, _model, _library = new(_watcher, () => _now), _settings, images, () => _now);
    }

    public void Dispose()
    {
        _profile.Dispose();
        _library.Dispose();
        _model.Detach();
        _folder.Dispose();
    }

    int Count(string name) => _site.Calls.Count(c => c == name);
    int Games => Count("GetUserCompletionProgress");
    int Earned => Count("GetAchievementsEarnedBetween");
    void Win(string date, int id, bool hardcore = true) => _site.Won.Add((date, id, hardcore));

    [Fact]
    public async Task Os_numeros_do_alto_ja_vem_com_a_atividade()
    {
        await _watcher.TickAsync();
        var user = _profile.User!;
        Assert.Equal((4210, 98300, "Termino tudo o que começo", 2019), (user.Rank, user.Ranked, user.Motto, user.Since!.Value.Year));
        Assert.Equal((0, 0), (Games, Earned)); // fechado, não consulta nada a mais
        _site.Rank = null; // quem tem poucos pontos fica fora da classificação
        await _watcher.RefreshAsync();
        Assert.Equal(0, _profile.User!.Rank);
    }

    [Fact]
    public async Task Perto_de_terminar_masterizados_e_zerados_so_em_hardcore()
    {
        await _profile.LoadAsync();
        Assert.Equal(["Falta menos", "Quase lá", "Ganhou mais conquistas", "Recém-começado"], _profile.Near.Select(g => g.Title)); // o do começo, só depois dos que passaram da metade
        Assert.Equal(["Ganhou mais conquistas", "Sem prêmio ainda", "Completo"], _profile.Mastered.Select(g => g.Title)); // o site mantém o título se o set cresce
        Assert.Equal(1, _profile.BeatenCount);
    }

    [Fact]
    public async Task Atividade_conta_por_dia_so_hardcore_e_desde_um_domingo()
    {
        Win("2026-12-27 12:00:00", 1); Win("2026-12-27 13:00:00", 2); Win("2026-12-26 12:00:00", 3); Win("2026-12-26 12:30:00", 4, hardcore: false); Win("2026-09-27 12:00:00", 5);
        await _profile.LoadAsync();
        Assert.Equal((new DateOnly(2026, 9, 27), DayOfWeek.Sunday, 92), (_profile.FirstDay, _profile.FirstDay.DayOfWeek, _profile.Days.Count));
        Assert.Equal((1, 1, 2, 4), (_profile.Days[0], _profile.Days[^2], _profile.Days[^1], _profile.Days.Sum()));
        Assert.Equal([2, 1, 3, 5], _profile.Earned!.Select(u => u.Id)); // do mais novo para o mais antigo
    }

    [Fact]
    public async Task Atividade_continua_de_onde_o_site_parou_quando_vem_cheia()
    {
        // o site devolve no máximo 500, das mais antigas para as mais novas: as novas não podem ficar de fora
        var start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 1100; i++) Win(start.AddMinutes(30 * i).ToString("yyyy-MM-dd HH:mm:ss"), 1000 + i);
        await _profile.LoadAsync();
        Assert.Equal((1100, 2099, 3), (_profile.Earned!.Count, _profile.Earned[0].Id, Earned));
    }

    [Fact]
    public async Task Quem_tem_mais_de_500_jogos_gasta_uma_consulta_a_cada_500()
    {
        _site.Progress = Enumerable.Range(1, 1001).Select(i => FakeSite.Progressed(i, "Jogo " + i, 1, 10)).ToList();
        await _profile.LoadAsync();
        Assert.Equal((1001, 3), (_profile.Games!.Count, Games));
    }

    [Fact]
    public async Task Abrir_de_novo_nao_consulta_por_10_minutos_e_atualizar_consulta()
    {
        _profile.IsOpen = true;
        Assert.Equal((1, 1), (Games, Earned));
        _profile.IsOpen = false;
        _now += TimeSpan.FromMinutes(9);
        _profile.IsOpen = true;
        Assert.Equal((1, 1), (Games, Earned));
        await _profile.LoadAsync(true);
        Assert.Equal((2, 2), (Games, Earned));
        _profile.IsOpen = false;
        _now += TimeSpan.FromMinutes(10);
        _profile.IsOpen = true;
        Assert.Equal((3, 3), (Games, Earned));
    }

    [Fact]
    public async Task Parte_desligada_so_economiza_se_nenhuma_outra_usa_a_mesma_consulta()
    {
        var o = _settings.Data.Profile;
        (o.Mastered, o.Activity, o.Latest) = (false, false, false);
        await _profile.LoadAsync();
        Assert.Equal((1, 0), (Games, Earned)); // Perto de terminar ainda precisa dos jogos
        o.Near = false;
        await _profile.LoadAsync(true);
        Assert.Equal((1, 0), (Games, Earned));
        _profile.IsOpen = true;
        o.Latest = true; // ligou com o perfil aberto: busca na hora
        _profile.Save();
        Assert.Equal((1, 1), (Games, Earned));
        Assert.True(new Settings(_folder.Path).Data.Profile is { Near: false, Latest: true });
    }

    [Fact]
    public async Task Erro_de_uma_parte_nao_derruba_a_outra_e_tentar_de_novo_resolve()
    {
        _site.Failing = "GetAchievementsEarnedBetween";
        await _profile.LoadAsync();
        Assert.Equal((7, true, null, true), (_profile.Games!.Count, _profile.Earned == null, _profile.GamesError, _profile.EarnedError != null));
        _site.Failing = "";
        await _profile.LoadAsync();
        Assert.Equal((1, true, true), (Games, _profile.Earned != null, _profile.EarnedError == null)); // só o que faltava
        // um erro depois não apaga o que já estava na tela
        _site.Status = HttpStatusCode.ServiceUnavailable;
        await _profile.LoadAsync(true);
        Assert.Equal((7, true), (_profile.Games.Count, _profile.GamesError != null));
        // e a tela sabe que ele é de antes
        Assert.Equal(ApiErrorKind.Server, _profile.Stale!.Kind);
        var at = _profile.UpdatedAt;
        _site.Status = HttpStatusCode.OK;
        _now += TimeSpan.FromMinutes(1);
        await _profile.LoadAsync(true);
        Assert.Equal((null, at + TimeSpan.FromMinutes(1)), (_profile.Stale, _profile.UpdatedAt));
    }

    [Fact]
    public async Task Conquista_nova_ou_outro_usuario_refazem_o_perfil()
    {
        await _watcher.TickAsync();
        _profile.IsOpen = true;
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-27 14:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal((2, 2), (Games, Earned));
        await _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        Assert.Equal((3, 3, "Fulana"), (Games, Earned, _site.UsersAsked.Last(u => u != "")));
        Assert.Equal("Fulana", _profile.User!.User);
    }

    [Fact]
    public async Task Acompanhar_um_jogo_o_poe_nas_outras_abas()
    {
        await _watcher.TickAsync();
        await _model.TrackAsync(2);
        Assert.Equal((2, 2, false), (_watcher.Game!.Id, _profile.CurrentGame, _settings.Data.FollowCurrent));
    }

    [Fact]
    public async Task Trocar_de_usuario_confere_antes_e_desistir_no_meio_nao_troca()
    {
        await _watcher.TickAsync();
        Assert.False(_profile.CanSwitchTo(" JOGADOR "));
        Assert.False(await _profile.SwitchAsync("Ninguém"));
        Assert.Equal(("O RetroAchievements não encontrou o usuário Ninguém.", "jogador"), (_profile.Message(), _settings.Data.Username));
        Assert.False(await _profile.SwitchAsync("fulana", () => false)); // fechou antes da resposta
        Assert.Equal("jogador", _settings.Data.Username);
        _site.Offline = true;
        Assert.False(await _profile.SwitchAsync("fulana"));
        Assert.Equal(Lang.T("errNetwork"), _profile.Message());
        _site.Offline = false;
        Assert.True(await _profile.SwitchAsync("fulana"));
        Assert.Equal(("Fulana", "Fulana", ""), (new Settings(_folder.Path).Data.Username, _watcher.Api.Username, _profile.Message())); // como o site escreve
    }
}
