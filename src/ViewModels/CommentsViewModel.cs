using System.Collections.ObjectModel;

namespace CasualNoMore;

/// <summary>Um comentário na tela.</summary>
public sealed class CommentItem
{
    public CommentItem(Comment comment, ImageCache images)
    {
        (User, Text) = (comment.User, comment.Text);
        Date = comment.Submitted is { } at ? Lang.T("dateTime", at.ToLocalTime()) : "";
        Picture = new(images);
        Picture.SetPath(comment.PicturePath);
    }

    public string User { get; }
    public string Text { get; }
    public string Date { get; }
    public LazyImage Picture { get; }
}

/// <summary>
/// Comentários dos jogadores na conquista escolhida, mais novos primeiro, em páginas de 10 (como no app mobile).
/// Os já carregados ficam na memória até fechar o app ou clicar em atualizar.
/// </summary>
public sealed class CommentsViewModel(Watcher watcher, ImageCache images) : Observable
{
    public const int PageSize = 10;
    readonly Dictionary<int, List<Comment>> _loaded = [];
    readonly HashSet<int> _loading = [];
    List<Comment>? _comments;
    ApiException? _error;
    int _page;

    public AchievementItem? Selected { get; private set; }
    public ObservableCollection<CommentItem> Items { get; } = [];
    public event Action? PageShown;

    public bool IsOpen => Selected != null;
    public bool IsLoading => Selected is { } s && _loading.Contains(s.Id);
    public bool HasError => _error != null && !IsLoading;
    int PageCount => Math.Max(1, ((_comments?.Count ?? 0) + PageSize - 1) / PageSize);
    public bool HasPages => PageCount > 1;
    public bool CanGoBack => _page > 0;
    public bool CanGoForward => _page < PageCount - 1;
    public string PageText => Lang.T("pageOf", _page + 1, PageCount);
    public string CountText => _comments == null ? "" : _comments.Count == 1 ? Lang.T("commentOne") : Lang.T("commentMany", _comments.Count);
    public string Hint => IsLoading && _comments == null ? Lang.T("loadingComments")
        : HasError ? _error!.Message
        : _comments is { Count: 0 } ? Lang.T("noComments") : "";

    public Task OpenAsync(AchievementItem item)
    {
        if (Selected == item) return Task.CompletedTask;
        Select(item);
        return _comments == null ? LoadAsync(item.Id) : Task.CompletedTask;
    }

    public void Close() => Select(null);

    /// <summary>Busca de novo os comentários da conquista aberta.</summary>
    public Task ReloadAsync() => Selected is { } s ? LoadAsync(s.Id) : Task.CompletedTask;

    public void GoBack() => ShowPage(_page - 1);
    public void GoForward() => ShowPage(_page + 1);

    /// <summary>Refaz os textos no idioma atual.</summary>
    public void Relabel()
    {
        if (IsOpen) ShowPage(_page);
    }

    void Select(AchievementItem? item)
    {
        Selected?.SetSelected(false);
        Selected = item;
        item?.SetSelected(true);
        _error = null;
        _comments = item == null ? null : _loaded.GetValueOrDefault(item.Id);
        ShowPage(0);
    }

    async Task LoadAsync(int id)
    {
        if (!_loading.Add(id)) return;
        Raise("");
        ApiException? error = null;
        try
        {
            // se o site pediu para esperar, não insiste
            if (watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            _loaded[id] = (await watcher.Api.CommentsAsync(id)).Where(c => !c.IsAutomatic).ToList();
        }
        catch (ApiException e) { error = e; }
        finally { _loading.Remove(id); }
        if (Selected?.Id != id) return; // já escolheram outra
        _error = error;
        _comments = _loaded.GetValueOrDefault(id);
        ShowPage(0);
    }

    void ShowPage(int page)
    {
        _page = Math.Clamp(page, 0, PageCount - 1);
        Items.Clear();
        foreach (var comment in (_comments ?? []).Skip(_page * PageSize).Take(PageSize)) Items.Add(new(comment, images));
        Raise("");
        PageShown?.Invoke();
    }
}
