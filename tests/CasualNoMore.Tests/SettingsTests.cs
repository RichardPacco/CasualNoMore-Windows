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
    [InlineData("{quebrado", 15)]
    [InlineData("{\"UnlockSeconds\":0,\"Pins\":null}", 5)]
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
    public void Sync_reordena_sem_recriar()
    {
        var list = new ObservableCollection<string> { "a", "b", "c", "d" };
        MainViewModel.Sync(list, ["d", "x", "b", "a"]);
        Assert.Equal(["d", "x", "b", "a"], list);
    }
}
