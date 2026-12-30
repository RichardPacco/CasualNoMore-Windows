using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class ViewModelTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new();
    readonly Settings _settings;
    readonly Watcher _watcher;
    readonly MainViewModel _model;

    public ViewModelTests()
    {
        Lang.Use("pt");
        _settings = new Settings(_folder.Path);
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data);
        _model = new MainViewModel(_watcher, _settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site));
    }

    public void Dispose()
    {
        _model.Detach();
        _folder.Dispose();
    }

    [Theory]
    [InlineData(51, RarityTier.Common)]
    [InlineData(50, RarityTier.Uncommon)]
    [InlineData(25, RarityTier.Rare)]
    [InlineData(10, RarityTier.Epic)]
    [InlineData(5, RarityTier.Legendary)]
    [InlineData(1, RarityTier.Pearlescent)]
    [InlineData(0, RarityTier.Pearlescent)]
    public async Task Faixas_de_raridade_iguais_as_do_mobile(int awarded, RarityTier tier)
    {
        _site.Games[1] = [FakeSite.Item(1, awarded: awarded, awardedHardcore: 0)];
        await _watcher.TickAsync();
        Assert.Equal((tier, $"{awarded},0%", "0,0%"), (_model.Rows[0].Tier, _model.Rows[0].Rarity, _model.Rows[0].RarityHardcore));
    }

    [Fact]
    public async Task Cada_conquista_cai_na_secao_certa()
    {
        _site.Games[1] =
        [
            FakeSite.Item(3), FakeSite.Item(1), FakeSite.Item(2, "missable"), FakeSite.Item(4, "missable", hardcore: "2024-01-01 10:00:00"),
            FakeSite.Item(5, hardcore: "2024-03-01 10:00:00"), FakeSite.Item(6, "missable", softcore: "2024-01-01 10:00:00"),
        ];
        await _watcher.TickAsync();
        Assert.Equal([2, 6], _model.Missable.Select(i => i.Id)); // só softcore ainda pode ser perdida
        Assert.Equal([1, 3], _model.Rows.Select(i => i.Id)); // ordem do autor
        Assert.Equal("Só em softcore (não conta)", _model.Missable[1].Status);
        _model.ShowUnlocked = true;
        Assert.Equal([5, 4], _model.Rows.Select(i => i.Id)); // mais recente primeiro
        Assert.Equal(("2/6 conquistas", "33%", "10/30 pts"), (_model.DoneText, _model.PercentText, _model.PointsText));
    }

    [Fact]
    public async Task Filtro_procura_no_titulo_e_na_descricao_sem_esconder_as_fixadas()
    {
        await _watcher.TickAsync();
        _model.TogglePin(_model.Rows[0]);
        _model.Filter = " TAREFA 4 ";
        Assert.Equal([4], _model.Rows.Select(i => i.Id));
        Assert.Empty(_model.Missable);
        Assert.Single(_model.Pinned);
        _model.Filter = "nada disso";
        Assert.Equal(Lang.T("noMatch"), _model.RowsHint);
    }

    [Fact]
    public async Task Fixadas_sao_de_cada_jogo_e_voltam_ao_reabrir()
    {
        await _watcher.TickAsync();
        _model.TogglePin(_model.Rows[0]);
        _model.ClearPins();
        await _watcher.WatchAsync(2);
        Assert.False(_model.CanUndoClear); // não desfaz no jogo errado
        _model.TogglePin(_model.Rows[0]);
        await _watcher.WatchAsync(1);
        Assert.Empty(_model.Pinned);
        Assert.Equal([20], new Settings(_folder.Path).PinsOf(2));
    }

    [Fact]
    public async Task Aviso_diferencia_uma_varias_e_so_softcore()
    {
        await _watcher.TickAsync();
        _site.Games[1][1]["DateEarned"] = "2024-05-01 10:00:00";
        await _watcher.RefreshAsync();
        Assert.StartsWith("Desbloqueio só em softcore", _model.Banner);
        _site.Games[1][1]["DateEarnedHardcore"] = "2024-05-02 10:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal("Conquista desbloqueada: Conquista 2", _model.Banner);
        Assert.True(_model.UnlockedCount == 2 && !_model.Mastered);
        foreach (var i in new[] { 2, 3 }) _site.Games[1][i]["DateEarnedHardcore"] = "2024-05-03 10:00:00";
        await _watcher.RefreshAsync();
        Assert.Equal("Conquistas desbloqueadas: Conquista 3, Conquista 4", _model.Banner);
        Assert.True(_model.Mastered);
        Assert.Equal(Lang.T("missableDone"), _model.MissableHint);
        Lang.Use("en");
        Assert.StartsWith("Achievements unlocked:", _model.Banner);
    }

    [Fact]
    public async Task Contagem_regressiva_acompanha_a_proxima_consulta_e_a_espera_por_erro()
    {
        var time = new FakeTime();
        _settings.Data.UnlockSeconds = 5;
        _settings.Data.FullSeconds = 60;
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), _settings.Data, time);
        var model = new MainViewModel(watcher, _settings, new ImageCache(_folder.Path, _site));
        string Now() { model.UpdateCountdown(); return model.Countdown; }
        await watcher.TickAsync();
        Assert.Equal("Próxima atualização em 5 s", Now());
        time.Advance(3.2);
        Assert.Equal("Próxima atualização em 2 s", Now());
        time.Advance(5);
        Assert.Equal("Próxima atualização em 0 s", Now());
        await watcher.TickAsync();
        Assert.Equal("Próxima atualização em 5 s", Now());
        time.Advance(49);
        await watcher.TickAsync();
        Assert.Equal("Próxima atualização em 3 s", Now()); // a lista completa vence antes
        // fora de Jogando, a espera é de minutos
        (_settings.Data.FullSeconds, watcher.Frequent) = (300, false);
        Assert.Equal("Próxima atualização em 4 min", Now());
        (_settings.Data.FullSeconds, watcher.Frequent) = (60, true);
        _site.Status = System.Net.HttpStatusCode.TooManyRequests;
        time.Advance(3);
        await watcher.TickAsync();
        Assert.Equal(("Nova tentativa em 77 s", "Limite de consultas do site atingido."), (Now(), model.Status));
        time.Advance(70);
        Assert.Equal("Nova tentativa em 7 s", Now());
        Lang.Use("en");
        Assert.Equal("Retrying in 7 s", model.Countdown);
        _site.Status = System.Net.HttpStatusCode.OK;
        time.Advance(7);
        await watcher.TickAsync();
        Assert.Equal("", model.Status); // voltou: o motivo do erro some
        model.Detach();
    }

    [Fact]
    public async Task Atividade_so_aparece_no_jogo_que_esta_rodando()
    {
        await _watcher.TickAsync();
        Assert.StartsWith("Capítulo 2", _model.Presence);
        _settings.Data.FollowCurrent = false;
        await _watcher.WatchAsync(2);
        Assert.Equal("", _model.Presence);
    }

    [Fact]
    public async Task Ocultar_desbloqueadas_sai_da_aba_e_fica_salvo()
    {
        await _watcher.TickAsync();
        _model.ShowUnlocked = true;
        _model.HideUnlocked = true;
        Assert.Equal((true, false), (_model.ShowLocked, _model.UnlockedTabVisible));
        Assert.True(new Settings(_folder.Path).Data.HideUnlocked);
    }

    [Theory]
    [InlineData(1, "1 segundo", "1 second")]
    [InlineData(5, "5 segundos", "5 seconds")]
    [InlineData(60, "1 minuto", "1 minute")]
    [InlineData(90, "90 segundos", "90 seconds")]
    [InlineData(300, "5 minutos", "5 minutes")]
    public void Intervalos_por_extenso(int seconds, string pt, string en)
    {
        Assert.Equal(pt, Interval.Format(seconds));
        Lang.Use("en");
        Assert.Equal(en, Interval.Format(seconds));
    }

    [Fact]
    public void Intervalo_fora_da_lista_tambem_aparece() =>
        Assert.Equal([5, 7, 10], Interval.Options(7, 5, 10).Select(i => i.Seconds));
}
