using System.Globalization;

namespace CasualNoMore;

/// <summary>
/// Todos os jogos do usuário atual, em lista, estante ou linha do tempo. A lista é a mesma consulta do perfil; ordenar e filtrar não consultam nada, e as
/// conquistas de um jogo são uma consulta quando a pessoa o abre.
/// </summary>
public sealed class CollectionViewModel : IDisposable
{
    /// <summary>Até quantas imagens ficam na memória com a aba fechada: voltar a ela não as faz piscar.</summary>
    const int MostKept = 400;
    readonly Watcher _watcher;
    readonly GameLibrary _library;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly Func<DateTime> _now;
    readonly Dictionary<string, LazyImage> _pictures = [];
    readonly Dictionary<int, Game> _details = [];
    readonly Dictionary<int, ApiException> _failed = [];
    readonly HashSet<int> _asking = [];
    IReadOnlyList<GameProgress>? _from;
    List<Collected> _all = [];
    int _turn, _opened;
    bool _open;
    string _find = "", _console = "";
    Standing? _standing;

    /// <param name="clock">Os testes passam outro relógio.</param>
    public CollectionViewModel(Watcher watcher, GameLibrary library, Settings settings, ImageCache images, Func<DateTime>? clock = null)
    {
        (_watcher, _library, _settings, _images, _now) = (watcher, library, settings, images, clock ?? (() => DateTime.UtcNow));
        library.Changed += Refresh;
        watcher.Changed += Refresh; // o jogo na tela mudou
        watcher.Switched += Forget;
        watcher.Unlocked += Unlocked;
    }

    public void Dispose()
    {
        _library.Changed -= Refresh;
        _watcher.Changed -= Refresh;
        _watcher.Switched -= Forget;
        _watcher.Unlocked -= Unlocked;
    }

    /// <summary>Algo que a tela mostra mudou.</summary>
    public event Action? Changed;
    /// <summary>A aba fechou, e as imagens dela saíram da memória: a tela não pode continuar com elas.</summary>
    public event Action? Released;

    public CollectionOptions Options => _settings.Data.Collection;
    public int CurrentGame => _settings.Data.GameId;
    public DateTime Now => _now();

    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value) return;
            _open = value;
            if (!value) { Release(); return; }
            Refresh();
            _ = _library.LoadAsync();
        }
    }

    // ---------- os jogos ----------

    /// <summary>Se a lista já chegou alguma vez.</summary>
    public bool IsReady => _library.Games != null;
    public bool IsLoading => _library.IsLoading;
    public ApiException? Error => _library.Error;
    public DateTime? UpdatedAt => _library.UpdatedAt;

    /// <summary>Todos, menos os que as opções escondem.</summary>
    public IReadOnlyList<Collected> Available { get; private set; } = [];
    /// <summary>Os que passam pelos filtros, na ordem escolhida.</summary>
    public IReadOnlyList<Collected> Shown { get; private set; } = [];
    /// <summary>Os consoles, com quantos jogos cada um tem.</summary>
    public IReadOnlyList<(string Name, int Count)> Consoles { get; private set; } = [];
    /// <summary>Os jogos que foram um marco, com o número de cada um.</summary>
    public IReadOnlyList<(int Number, Collected Game)> Marks { get; private set; } = [];
    public IReadOnlyList<(int Year, int Count)> Years { get; private set; } = [];

    /// <summary>Quantos há em cada situação, entre os que passam pela busca e pelo console; null = todas.</summary>
    public int CountOf(Standing? standing) => _found.Count(g => standing == null || g.Standing == standing);
    List<Collected> _found = [];

    /// <summary>Muda quando a pessoa pede outra ordem ou outro filtro: a lista volta ao começo.</summary>
    public int Turn { get; private set; }

    public string Find { get => _find; set => Filter(ref _find, value); }
    /// <summary>Vazio = todos.</summary>
    public string Console { get => _console; set => Filter(ref _console, value); }
    /// <summary>null = todas.</summary>
    public Standing? Standing { get => _standing; set => Filter(ref _standing, value); }

    void Filter<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Turn++;
        Refresh();
    }

    public void ClearFilters()
    {
        (_find, _console, _standing) = ("", "", null);
        Turn++;
        Refresh();
    }

    /// <summary>A mesma ordem de novo inverte.</summary>
    public void SortBy(string order)
    {
        (Options.Down, Options.Order) = (Options.Order == order ? !Options.Down : CollectionOrder.StartsDown(order), order);
        Rearrange();
    }

    /// <summary>A ordem, os grupos ou o jeito de ver mudou: guarda e volta ao começo.</summary>
    public void Rearrange()
    {
        Turn++;
        Save();
    }

    /// <summary>Uma opção mudou.</summary>
    public void Save()
    {
        _settings.Save();
        Refresh();
    }

    void Refresh()
    {
        if (!_open) return; // ao abrir, refaz tudo
        if (!ReferenceEquals(_from, _library.Games))
            _all = ((_from = _library.Games) ?? []).Where(Collected.Counts).DistinctBy(g => g.Id).Select(g => new Collected(g)).ToList();
        Available = Options.Subsets ? _all : _all.Where(g => !g.IsSubset).ToList();
        Consoles = Available.GroupBy(g => g.Console).Select(g => (g.Key, g.Count())).OrderBy(c => c.Key, StringComparer.Create(Lang.Culture, true)).ToList();
        if (_console != "" && IsReady && Consoles.All(c => c.Name != _console)) _console = ""; // a lista mudou, e não há mais nenhum dele
        (Marks, Years) = (CollectionOrder.Marks(Available), CollectionOrder.Years(Available));
        var text = _find.Trim();
        _found = Available.Where(g => (_console == "" || g.Console == _console)
            && Lang.Culture.CompareInfo.IndexOf(g.Game.Title, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
        Shown = CollectionOrder.Sort(_found.Where(g => _standing == null || g.Standing == _standing), Options.Order, Options.Down);
        Changed?.Invoke();
    }

    /// <summary>A mesma imagem para o mesmo endereço: refazer a tela não a faz piscar.</summary>
    public LazyImage Picture(string path)
    {
        if (_pictures.TryGetValue(path, out var image)) return image;
        _pictures[path] = image = new(_images);
        image.SetPath(path);
        return image;
    }

    /// <summary>Uma coleção de milhares de jogos, vista inteira, deixaria todas as imagens na memória.</summary>
    void Release()
    {
        if (_pictures.Count <= MostKept) return;
        _images.Forget(_pictures.Keys);
        _pictures.Clear();
        Released?.Invoke();
    }

    void Forget()
    {
        _turn++;
        _details.Clear();
        _failed.Clear();
        _asking.Clear();
        _opened = 0;
        ClearFilters();
        if (_open) _ = _library.LoadAsync();
    }

    void Unlocked(IReadOnlyList<Achievement> unlocked)
    {
        _details.Remove(CurrentGame); // o que chegou aqui já está velho
        if (_open) _ = _library.LoadAsync();
    }

    /// <summary>A pessoa pediu para atualizar: a lista e o jogo aberto.</summary>
    public Task RefreshAsync()
    {
        _details.Clear();
        _failed.Clear();
        return Task.WhenAll(_library.LoadAsync(true), FetchAsync());
    }

    // ---------- as conquistas de um jogo ----------

    /// <summary>O jogo com as conquistas à vista, ou 0.</summary>
    public int Opened
    {
        get => _opened;
        set
        {
            if (_opened == value) return;
            _opened = value;
            _failed.Remove(value); // abrir de novo tenta de novo
            Refresh();
            _ = FetchAsync();
        }
    }

    /// <summary>null enquanto não chega. O jogo que o app acompanha já está aqui, e em dia.</summary>
    public Game? DetailsOf(int game) => _watcher.Game is { } now && now.Id == game ? now : _details.GetValueOrDefault(game);
    public ApiException? ErrorOf(int game) => _failed.GetValueOrDefault(game);

    /// <summary>Busca as do jogo aberto, se elas ainda não vieram.</summary>
    public async Task FetchAsync()
    {
        var (turn, id) = (_turn, _opened);
        if (id == 0 || DetailsOf(id) != null || !_asking.Add(id)) return;
        if (_failed.Remove(id)) Refresh();
        try
        {
            if (_watcher.MustWait()) throw new ApiException(ApiErrorKind.RateLimit, "errLimit");
            var game = await _watcher.Api.GameAsync(id);
            if (turn == _turn) _details[id] = game;
        }
        catch (ApiException e) { if (turn == _turn) _failed[id] = e; }
        if (turn != _turn) return;
        _asking.Remove(id);
        Refresh();
    }
}
