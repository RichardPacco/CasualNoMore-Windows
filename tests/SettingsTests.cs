using System.Collections.ObjectModel;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class SettingsTests
{
    [Fact]
    public void Chave_fica_cifrada_e_sair_apaga()
    {
        using var folder = new TempFolder();
        var settings = new Settings(folder.Path) { Data = { Username = "jogador" }, Key = FakeSite.Key };
        settings.Save();
        Assert.DoesNotContain("chave", File.ReadAllText(Path.Combine(folder.Path, "desktop.json")));
        settings = new Settings(folder.Path);
        Assert.Equal(FakeSite.Key, settings.Key);
        settings.Key = null;
        settings.Save();
        Assert.Null(new Settings(folder.Path).Key);
    }

    [Fact]
    public void Pasta_com_o_nome_antigo_e_levada_uma_vez()
    {
        using var root = new TempFolder();
        var (old, current) = (Path.Combine(root.Path, "antiga"), Path.Combine(root.Path, "nova"));
        Settings.MoveOldFolder(old, current); // nada a levar
        Assert.False(Directory.Exists(current));
        var settings = new Settings(old) { Data = { Username = "jogador" }, Key = FakeSite.Key };
        settings.TogglePin(7, 1);
        Settings.MoveOldFolder(old, current);
        Assert.False(Directory.Exists(old));
        Assert.Equal(FakeSite.Key, new Settings(current).Key);
        Assert.Equal([1], new Settings(current).PinsOf(7));
        new Settings(old).Save();
        Settings.MoveOldFolder(old, current); // não passa por cima da nova
        Assert.Equal(FakeSite.Key, new Settings(current).Key);
    }

    [Theory]
    [InlineData("{quebrado", 5)]
    [InlineData("{\"UnlockSeconds\":300}", 30)]
    [InlineData("{\"UnlockSeconds\":0,\"Pins\":null}", 1)]
    public void Arquivo_ruim_nao_derruba(string content, int unlock)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), content);
        var settings = new Settings(folder.Path);
        Assert.Equal(unlock, settings.Data.UnlockSeconds);
        settings.TogglePin(1, 2);
        Assert.Equal([2], new Settings(folder.Path).PinsOf(1));
    }

    [Fact]
    public void O_que_uma_versao_anterior_gravou_nao_se_perde()
    {
        using var folder = new TempFolder();
        var file = Path.Combine(folder.Path, "desktop.json");
        File.WriteAllText(file, """{"GameId":7,"Stream":{"Wide":false,"Layout":{"Places":{"game":[1,2,3,4]}}},"Hunting":{"7":3},"Obs":{"ProtectedPassword":"x"}}""");
        var settings = new Settings(folder.Path);
        settings.TogglePin(7, 1);
        using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal("""{"Wide":false,"Layout":{"Places":{"game":[1,2,3,4]}}}""", saved.RootElement.GetProperty("Stream").GetRawText());
        Assert.Equal((3, "x"), (saved.RootElement.GetProperty("Hunting").GetProperty("7").GetInt32(), saved.RootElement.GetProperty("Obs").GetProperty("ProtectedPassword").GetString()));
        Assert.Equal((7, 1), (new Settings(folder.Path).Data.GameId, new Settings(folder.Path).PinsOf(7).Single()));
    }

    [Fact]
    public void Larguras_absurdas_voltam_a_um_limite()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), """{"ListSplit":7,"CommentsWidth":-5}""");
        var data = new Settings(folder.Path).Data;
        Assert.Equal((0.9, 200.0), (data.ListSplit, data.CommentsWidth));
    }

    [Fact]
    public void Chave_de_outro_computador_pede_login_de_novo()
    {
        using var folder = new TempFolder();
        foreach (var key in new[] { "não é base64", Convert.ToBase64String(new byte[64]) })
        {
            var settings = new Settings(folder.Path) { Data = { Username = "jogador", ProtectedKey = key } };
            Assert.Null(settings.Key);
        }
    }

    [Fact]
    public async Task Lista_fica_guardada_uma_semana_e_a_de_formato_antigo_e_refeita()
    {
        using var folder = new TempFolder();
        var settings = new Settings(folder.Path);
        var file = Path.Combine(folder.Path, "desktop_games_1.json");
        var fetches = 0;
        Task<List<GameEntry>> Load() => settings.CachedAsync("games_1", () =>
        {
            fetches++;
            return Task.FromResult(new List<GameEntry> { new(7, "Jogo", "/Images/1.png", 30) });
        });
        Assert.Equal(await Load(), await Load());
        Assert.Equal(1, fetches);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-8));
        await Load();
        Assert.Equal(2, fetches);
        File.WriteAllText(file, """[{"Id":7,"Title":"Jogo","Detail":"30 conquistas","Icon":""}]""");
        Assert.Equal(30, (await Load())[0].Total);
        Assert.Equal(3, fetches);
    }

    [Fact]
    public async Task Falha_ao_buscar_lista_nao_guarda_nada()
    {
        using var folder = new TempFolder();
        var settings = new Settings(folder.Path);
        await Assert.ThrowsAsync<ApiException>(() => settings.CachedAsync<GameEntry>("x", () => throw new ApiException(ApiErrorKind.Network, "errNetwork")));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Sync_reordena_sem_recriar()
    {
        var list = new ObservableCollection<string> { "a", "b", "c", "d" };
        MainViewModel.Sync(list, ["d", "x", "b", "a"]);
        Assert.Equal(["d", "x", "b", "a"], list);
    }
}
