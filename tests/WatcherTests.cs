using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class WatcherTests
{
    readonly FakeSite _site = new();
    readonly FakeTime _time = new();
    readonly SettingsData _data = new() { UnlockSeconds = 15 };
    readonly List<int> _unlocked = [];
    readonly List<string> _errors = [];
    readonly Watcher _watcher;

    public WatcherTests() => _watcher = Create(FakeSite.Key);

    Watcher Create(string key)
    {
        var watcher = new Watcher(new ApiClient("jogador", key, _site), _data, _time);
        watcher.Unlocked += items => _unlocked.AddRange(items.Select(a => a.Id));
        watcher.Failed += (error, seconds) => _errors.Add($"{error.Message} {seconds} s");
        return watcher;
    }

    int Count(string name) => _site.Calls.Count(c => c == name);
    const string Recent = "GetUserRecentAchievements", Full = "GetGameInfoAndUserProgress", ProfileCall = "GetUserSummary";

    [Fact]
    public async Task Segue_o_jogo_atual_e_so_conta_hardcore()
    {
        await _watcher.TickAsync();
        Assert.Equal(1, _watcher.Game!.Id);
        Assert.Equal(1, _watcher.Game.NumUnlocked); // a 4 é só softcore
        Assert.Equal(AchievementType.Missable, _watcher.Game.Achievements[3].Type);
        Assert.Empty(_unlocked);
    }

    [Fact]
    public async Task Troca_de_usuario_com_a_mesma_chave_sem_misturar_nem_comemorar()
    {
        (_site.Friend, _data.Username) = ("Fulana", "jogador");
        _site.FriendEarned.UnionWith([2, 3]);
        await _watcher.TickAsync();
        Assert.Equal("Jogador", _watcher.Profile!.User);
        var switched = 0;
        _watcher.Switched += () => { switched++; Assert.Null(_watcher.Game); };

        // uma resposta do anterior ainda está a caminho
        var late = _site.Gates[1] = new();
        var old = _watcher.RefreshAsync();
        _site.Gates.Clear();
        await _watcher.SwitchAsync(_watcher.Api.For("fulana"));
        Assert.Equal((1, "Fulana", 77, 2), (switched, _watcher.Profile!.User, _watcher.Profile.Points, _watcher.Game!.NumUnlocked));
        late.SetResult();
        await old;
        Assert.Equal(("Fulana", 2), (_watcher.Profile.User, _watcher.Game.NumUnlocked)); // a atrasada não vale
        Assert.Empty(_unlocked); // o que ela já tinha não é novidade
        Assert.Empty(_errors);

        _site.UsersAsked.Clear();
        _time.Advance(1000);
        await _watcher.TickAsync();
        Assert.All(_site.UsersAsked, u => Assert.Equal("fulana", u));
    }

    [Fact]
    public async Task Trocar_de_usuario_respeita_a_espera_pedida_pelo_site()
    {
        _site.Friend = "Fulana";
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.TooManyRequests;
        await _watcher.RefreshAsync();
        _site.Status = HttpStatusCode.OK;
        var calls = _site.Calls.Count;
        await _watcher.SwitchAsync(_watcher.Api.For("Fulana"));
        Assert.Equal((calls, (Profile?)null), (_site.Calls.Count, _watcher.Profile));
        _time.Advance(80);
        await _watcher.TickAsync();
        Assert.Equal("Fulana", _watcher.Profile!.User);
    }

    [Fact]
    public async Task Avisa_cada_desbloqueio_uma_vez()
    {
        await _watcher.TickAsync();
        foreach (var id in new[] { 1, 2, 4, 999 }) _site.Unlock(id); // 4: de softcore para hardcore
        _time.Advance(15);
        await _watcher.TickAsync();
        _time.Advance(15);
        await _watcher.TickAsync();
        await _watcher.RefreshAsync(); // a lista completa ainda não traz os novos
        Assert.Equal([2, 4], _unlocked);
        Assert.Equal(3, _watcher.Game!.NumUnlocked);
    }

    [Fact]
    public async Task Avisa_a_masterizacao_uma_vez_depois_da_ultima_conquista()
    {
        var events = new List<string>();
        _watcher.Unlocked += items => events.AddRange(items.Select(a => a.Id.ToString()));
        _watcher.Mastered += m => events.Add($"masterizado {m.Total}");
        await _watcher.TickAsync(); // a 1 já estava obtida
        _site.Unlock(2);
        _site.Unlock(3);
        _site.Unlock(4, hardcore: false); // só softcore: ainda não masterizou
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.Equal(["2", "3"], events);
        _site.Unlock(4);
        _time.Advance(15);
        await _watcher.TickAsync();
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.Equal(["2", "3", "4", "masterizado 4"], events);
    }

    [Fact]
    public async Task Abrir_um_jogo_ja_masterizado_ou_sem_conquistas_nao_comemora()
    {
        var mastered = 0;
        _watcher.Mastered += _ => mastered++;
        _site.Games[1] = [FakeSite.Item(1, hardcore: "2024-01-01 10:00:00"), FakeSite.Item(2, hardcore: "2024-01-05 10:00:00")];
        await _watcher.TickAsync();
        await _watcher.RefreshAsync();
        Assert.True(_watcher.Game!.Mastered);
        await _watcher.WatchAsync(3);
        Assert.False(_watcher.Game!.Mastered);
        Assert.Null(Mastery.From(_watcher.Game));
        Assert.Equal(0, mastered);
    }

    [Fact]
    public async Task Lista_completa_pega_desbloqueio_atrasado()
    {
        await _watcher.TickAsync();
        _site.Games[1][1]["DateEarnedHardcore"] = "2024-02-01 10:00:00";
        _time.Advance(300);
        await _watcher.TickAsync();
        Assert.Equal([2], _unlocked);
    }

    [Fact]
    public async Task Intervalos_configurados_valem_na_hora()
    {
        await _watcher.TickAsync();
        _time.Advance(14);
        await _watcher.TickAsync();
        Assert.Equal(0, Count(Recent));
        _data.UnlockSeconds = 5;
        await _watcher.TickAsync();
        Assert.Equal(1, Count(Recent));
        _time.Advance(5);
        await _watcher.TickAsync();
        Assert.Equal(2, Count(Recent));
        _data.UnlockSeconds = 120;
        _data.ProfileSeconds = 30;
        _data.FullSeconds = 60;
        _time.Advance(41); // 60 s desde o início
        await _watcher.TickAsync();
        Assert.Equal((2, 2, 2), (Count(Recent), Count(ProfileCall), Count(Full)));
    }

    [Fact]
    public async Task Fora_de_Jogando_os_desbloqueios_so_vem_com_a_lista_completa_ou_a_pedido()
    {
        _data.ProfileSeconds = 900;
        await _watcher.TickAsync();
        _watcher.Frequent = false;
        _site.Games[1][1]["DateEarnedHardcore"] = "2026-12-23 12:00:00";
        for (var i = 0; i < 29; i++) { _time.Advance(10); await _watcher.TickAsync(); }
        Assert.Equal((0, 1, 1), (Count(Recent), Count(Full), Count(ProfileCall)));
        Assert.Equal((10.0, false), (_watcher.Next().Left.TotalSeconds, _watcher.Next().Retry)); // a contagem é a da lista completa
        _time.Advance(10);
        await _watcher.TickAsync();
        Assert.Equal((0, 2), (Count(Recent), Count(Full)));
        Assert.Equal([2], _unlocked); // e o aviso sai mesmo assim
        await _watcher.RefreshAsync(); // o botão Atualizar
        Assert.Equal(1, Count(Recent));
        // de volta a Jogando: confere na hora, e continua conferindo
        _time.Advance(60);
        _watcher.Frequent = true;
        await _watcher.TickAsync();
        Assert.Equal(2, Count(Recent));
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.Equal((3, 3), (Count(Recent), Count(Full)));
    }

    [Fact]
    public async Task Voltar_a_Jogando_depois_de_muito_tempo_confere_a_lista_completa()
    {
        _data.FullSeconds = 1800;
        await _watcher.TickAsync();
        _watcher.Frequent = false;
        _time.Advance(21 * 60); // os recentes só voltam 20 minutos
        _watcher.Frequent = true;
        await _watcher.TickAsync();
        Assert.Equal((0, 2), (Count(Recent), Count(Full)));
    }

    [Fact]
    public async Task Um_segundo_e_um_segundo_mesmo_com_o_site_demorando()
    {
        _data.UnlockSeconds = 1;
        await _watcher.TickAsync();
        _site.OnCall = name => { if (name == Recent) _time.Advance(0.4); }; // demora da resposta
        _time.Advance(1);
        for (var i = 1; i <= 5; i++)
        {
            await _watcher.TickAsync();
            Assert.Equal(i, Count(Recent));
            _time.Advance(0.5);
            await _watcher.TickAsync(); // 0,9 s: ainda não
            Assert.Equal(i, Count(Recent));
            _time.Advance(0.1);
        }
    }

    [Fact]
    public async Task Consulta_lenta_nao_se_acumula()
    {
        _data.UnlockSeconds = 1;
        await _watcher.TickAsync();
        Task? inner = null;
        _site.OnCall = name =>
        {
            if (name != Recent || inner != null) return;
            _time.Advance(3);
            inner = _watcher.TickAsync(); // a anterior ainda não voltou
        };
        _time.Advance(1);
        await _watcher.TickAsync();
        await inner!;
        Assert.Equal(1, Count(Recent));
    }

    [Fact]
    public async Task Troca_sozinho_mas_respeita_escolha_manual()
    {
        await _watcher.TickAsync();
        _site.LastGame = 2;
        await _watcher.RefreshAsync();
        Assert.Equal(2, _watcher.Game!.Id);
        _data.FollowCurrent = false;
        await _watcher.WatchAsync(1);
        await _watcher.RefreshAsync();
        Assert.Equal(1, _watcher.Game!.Id);
    }

    [Fact]
    public async Task Resposta_atrasada_do_jogo_anterior_e_ignorada()
    {
        _data.FollowCurrent = false;
        _data.GameId = 1;
        var gate = _site.Gates[1] = new();
        var first = _watcher.TickAsync();
        await _watcher.WatchAsync(2);
        gate.SetResult();
        await first;
        Assert.Equal(2, _watcher.Game!.Id);
    }

    [Fact]
    public async Task Limite_do_site_pausa_as_consultas()
    {
        _site.Status = HttpStatusCode.TooManyRequests;
        await _watcher.TickAsync();
        Assert.Contains("77 s", _errors.Single());
        _site.Status = HttpStatusCode.OK;
        _time.Advance(76);
        await _watcher.TickAsync();
        Assert.Single(_site.Calls);
        _time.Advance(1);
        await _watcher.TickAsync();
        Assert.NotNull(_watcher.Game);
    }

    [Fact]
    public async Task Atualizar_respeita_o_limite_do_site_e_diz_quanto_falta()
    {
        _site.Status = HttpStatusCode.TooManyRequests;
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.OK;
        _time.Advance(50);
        await _watcher.RefreshAsync();
        Assert.Single(_site.Calls);
        Assert.Contains("27 s", _errors[^1]);
        _time.Advance(27);
        await _watcher.RefreshAsync();
        Assert.NotNull(_watcher.Game);
        Assert.False(_watcher.MustWait());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // a lista completa chega por último
    public async Task Atualizar_faz_as_tres_consultas_e_o_automatico_nao_repete(bool fullLast)
    {
        await _watcher.TickAsync();
        _site.Calls.Clear();
        _site.Unlock(2);
        _site.Games[1][2]["DateEarnedHardcore"] = "2024-05-01 10:00:00";
        var gate = new TaskCompletionSource();
        if (fullLast) _site.Gates[1] = gate;
        var refresh = _watcher.RefreshAsync();
        gate.SetResult();
        await refresh;
        Assert.Equal(fullLast ? [2, 3] : [3, 2], _unlocked);
        Assert.Equal([Full, Recent, ProfileCall], _site.Calls.Order());
        Assert.Equal([2, 3], _unlocked.Order()); // um só veio nos recentes, o outro só na lista; cada um avisado uma vez
        await _watcher.TickAsync();
        Assert.Equal(3, _site.Calls.Count);
        _time.Advance(300);
        await _watcher.TickAsync(); // automático: a lista completa dispensa os recentes
        Assert.Equal((2, 1), (Count(Full), Count(Recent)));
    }

    [Fact]
    public async Task Falhas_simultaneas_contam_como_uma()
    {
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.InternalServerError;
        await _watcher.RefreshAsync();
        Assert.Equal(3, _errors.Count);
        Assert.All(_errors, e => Assert.EndsWith(" 30 s", e));
    }

    [Fact]
    public async Task Atualizar_tenta_na_hora_depois_de_ficar_sem_internet()
    {
        _site.Offline = true;
        await _watcher.TickAsync();
        _site.Offline = false;
        await _watcher.TickAsync(); // o automático continua esperando
        Assert.Null(_watcher.Game);
        await _watcher.RefreshAsync();
        Assert.NotNull(_watcher.Game);
    }

    [Fact]
    public async Task Sem_internet_nao_mostra_a_chave()
    {
        _site.Offline = true;
        await _watcher.TickAsync();
        Assert.DoesNotContain("chave", _errors.Single());
    }

    [Fact]
    public async Task Chave_recusada_para_tudo()
    {
        var watcher = Create("errada");
        var fired = 0;
        watcher.AuthFailed += () => fired++;
        await watcher.TickAsync();
        await watcher.TickAsync();
        Assert.Equal((1, 1), (fired, _site.Calls.Count));
    }

    [Fact]
    public async Task Espera_dobra_a_cada_erro_ate_cinco_minutos_e_zera_no_sucesso()
    {
        _site.Status = HttpStatusCode.InternalServerError;
        foreach (var seconds in new[] { 30, 60, 120, 240, 300, 300 })
        {
            await _watcher.TickAsync();
            Assert.EndsWith($" {seconds} s", _errors[^1]);
            _time.Advance(seconds);
        }
        _site.Status = HttpStatusCode.OK;
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.InternalServerError;
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.EndsWith(" 30 s", _errors[^1]);
    }

    [Fact]
    public async Task Softcore_e_depois_hardcore_sao_dois_avisos()
    {
        await _watcher.TickAsync();
        _site.Unlock(2, hardcore: false);
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.Equal((UnlockState.Softcore, 1), (_watcher.Game!.Achievements[2].State, _watcher.Game.NumUnlocked));
        _site.Unlock(2);
        _time.Advance(15);
        await _watcher.TickAsync();
        Assert.Equal([2, 2], _unlocked);
        Assert.Equal(2, _watcher.Game.NumUnlocked);
    }

    [Fact]
    public async Task Trocar_de_jogo_nao_avisa_o_que_ja_estava_desbloqueado()
    {
        _site.Games[2][0]["DateEarnedHardcore"] = "2024-01-01 10:00:00";
        await _watcher.TickAsync();
        await _watcher.WatchAsync(2);
        Assert.Equal(1, _watcher.Game!.NumUnlocked);
        Assert.Empty(_unlocked);
    }

    [Fact]
    public async Task Escolher_o_mesmo_jogo_nao_consulta_de_novo()
    {
        await _watcher.TickAsync();
        await _watcher.WatchAsync(1);
        Assert.Equal(1, Count(Full));
    }

    [Fact]
    public async Task Resposta_que_chega_depois_de_parar_e_ignorada()
    {
        _data.GameId = 1;
        var gate = _site.Gates[1] = new();
        var tick = _watcher.TickAsync();
        _watcher.Stop();
        gate.SetResult();
        await tick;
        Assert.Null(_watcher.Game);
        await _watcher.RefreshAsync();
        Assert.Equal(1, Count(Full));
    }

    [Fact]
    public async Task Jogo_sem_conquistas()
    {
        _site.LastGame = 3;
        await _watcher.TickAsync();
        Assert.Empty(_watcher.Game!.Achievements);
    }
}
