using System.Net;
using CasualNoMore;

namespace CasualNoMore.Tests;

[Collection("Idioma")]
public sealed class CommentsTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakeSite _site = new();
    readonly FakeTime _time = new();
    readonly Watcher _watcher;
    readonly MainViewModel _model;

    CommentsViewModel Comments => _model.Comments;
    int Requests => _site.CommentQueries.Count;

    public CommentsTests()
    {
        Lang.Use("pt");
        var settings = new Settings(_folder.Path);
        _watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, _site), settings.Data, _time);
        _model = new MainViewModel(_watcher, settings, new ImageCache(Path.Combine(_folder.Path, "img"), _site));
    }

    public void Dispose()
    {
        _model.Detach();
        _folder.Dispose();
    }

    [Fact]
    public async Task Mostra_paginas_de_dez_sem_os_automaticos()
    {
        _site.Comments[2] = [FakeSite.Comment("Server", "editou"), .. Enumerable.Range(1, 23).Select(i => FakeSite.Comment($"p{i}", $" texto {i} "))];
        await _watcher.TickAsync();
        await Comments.OpenAsync(_model.Rows[0]);
        Assert.Equal("?t=2&i=2&c=500&o=0&sort=-submitted", _site.CommentQueries.Single());
        Assert.Equal(("23 comentários", "Página 1 de 3", 10), (Comments.CountText, Comments.PageText, Comments.Items.Count));
        Assert.Equal(("p1", "texto 1"), (Comments.Items[0].User, Comments.Items[0].Text));
        Assert.StartsWith("31/07/2024", Comments.Items[0].Date);
        Assert.False(Comments.CanGoBack);
        Comments.GoForward();
        Comments.GoForward();
        Comments.GoForward(); // não passa do fim
        Assert.Equal(("Página 3 de 3", 3, false, true), (Comments.PageText, Comments.Items.Count, Comments.CanGoForward, Comments.CanGoBack));
        Lang.Use("en");
        Assert.Equal(("23 comments", "Page 3 of 3"), (Comments.CountText, Comments.PageText));
        Assert.StartsWith("Jul 31, 2024", Comments.Items[0].Date);
    }

    [Fact]
    public async Task Busca_todas_as_paginas_do_site_quando_passa_de_500()
    {
        _site.Comments[2] = Enumerable.Range(1, 501).Select(i => FakeSite.Comment("p", $"{i}")).ToList();
        Assert.Equal(501, (await _watcher.Api.CommentsAsync(2)).Count);
        Assert.Equal(2, Requests);
    }

    [Fact]
    public async Task Marca_a_escolhida_e_guarda_os_ja_carregados()
    {
        await _watcher.TickAsync();
        var (first, second) = (_model.Rows[0], _model.Rows[1]);
        await Comments.OpenAsync(first);
        Assert.Equal("Nenhum comentário ainda.", Comments.Hint);
        await Comments.OpenAsync(second);
        Assert.Equal((false, true), (first.IsSelected, second.IsSelected));
        await Comments.OpenAsync(first);
        Assert.Equal(2, Requests); // o primeiro veio da memória
        _site.Comments[first.Id] = [FakeSite.Comment("novo", "oi")];
        await Comments.ReloadAsync();
        Assert.Equal((3, "1 comentário"), (Requests, Comments.CountText));
        Comments.Close();
        Assert.Equal((false, false), (Comments.IsOpen, first.IsSelected));
    }

    [Fact]
    public async Task Erro_permite_tentar_de_novo()
    {
        await _watcher.TickAsync();
        _site.Offline = true;
        await Comments.OpenAsync(_model.Rows[0]);
        Assert.True(Comments.HasError);
        Assert.Equal("Sem conexão com o RetroAchievements.", Comments.Hint);
        _site.Offline = false;
        _site.Comments[2] = [FakeSite.Comment("a", "b")];
        await Comments.ReloadAsync();
        Assert.Equal((false, "", 1), (Comments.HasError, Comments.Hint, Comments.Items.Count));
    }

    [Fact]
    public async Task Respeita_a_espera_pedida_pelo_site()
    {
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.TooManyRequests;
        _time.Advance(15);
        await _watcher.TickAsync();
        _site.Status = HttpStatusCode.OK;
        await Comments.OpenAsync(_model.Rows[0]);
        Assert.True(Comments.HasError);
        Assert.Equal(0, Requests);
    }

    [Fact]
    public async Task Trocar_de_jogo_fecha()
    {
        await _watcher.TickAsync();
        await Comments.OpenAsync(_model.Rows[0]);
        await _watcher.WatchAsync(2);
        Assert.False(Comments.IsOpen);
    }

    [Fact]
    public async Task Atualizacao_da_lista_mantem_os_comentarios_abertos()
    {
        _site.Comments[2] = [FakeSite.Comment("a", "b")];
        await _watcher.TickAsync();
        await Comments.OpenAsync(_model.Rows[0]);
        _site.Games[1][1]["DateEarnedHardcore"] = "2024-05-02 10:00:00";
        await _watcher.RefreshAsync();
        Assert.True(Comments.IsOpen && Comments.Selected!.Unlocked && Comments.Items.Count == 1);
    }
}
