using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CasualNoMore;

public partial class GameWindow : Window
{
    readonly ConsoleEntry _recent = new(0, Lang.T("recentGames"));
    readonly ApiClient _api;
    readonly Settings _settings;
    readonly ImageCache _images;
    List<Row> _rows = [];

    public int GameId { get; private set; }

    public sealed class Row(GameEntry game, ImageCache images)
    {
        public GameEntry Game => game;
        public string Detail => game.Console is { } console
            ? $"{console} · {Lang.T("achievements", game.Done, game.Total)}" : Lang.T("total", game.Total);
        public LazyImage Icon { get; } = Create(game, images);

        static LazyImage Create(GameEntry game, ImageCache images)
        {
            var icon = new LazyImage(images);
            icon.SetPath(game.Icon);
            return icon;
        }
    }

    public GameWindow(ApiClient api, Settings settings, ImageCache images)
    {
        (_api, _settings, _images) = (api, settings, images);
        InitializeComponent();
        Theme.Attach(this);
        OnScreen.Keep(this);
        SourceBox.ItemsSource = new[] { _recent };
        SourceBox.SelectedIndex = 0; // dispara a primeira carga
        Loaded += async (_, _) => await LoadConsolesAsync();
    }

    internal async Task LoadConsolesAsync()
    {
        try
        {
            var consoles = await _settings.CachedAsync("consoles", _api.ConsolesAsync);
            var selected = SourceBox.SelectedItem;
            SourceBox.ItemsSource = consoles.Prepend(_recent).ToList();
            SourceBox.SelectedItem = selected;
        }
        catch (ApiException e) { Message.Text = e.Message; }
    }

    async void Source_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (SourceBox.SelectedItem is ConsoleEntry source && !ReferenceEquals(source, _loaded)) await LoadGamesAsync(source);
    }

    ConsoleEntry? _loaded;

    internal async Task LoadGamesAsync(ConsoleEntry source)
    {
        _loaded = source;
        _rows = [];
        Games.ItemsSource = null;
        Message.Text = Lang.T("loadingGames");
        try
        {
            var games = source.Id == 0 ? await _api.RecentGamesAsync()
                : await _settings.CachedAsync($"games_{source.Id}", () => _api.GameListAsync(source.Id));
            if (_loaded != source) return; // já escolheram outra origem
            _rows = games.Select(g => new Row(g, _images)).ToList();
            Message.Text = _rows.Count == 0 ? Lang.T("noGames") : "";
            Search();
        }
        catch (ApiException e)
        {
            if (_loaded == source) { _loaded = null; Message.Text = e.Message; }
        }
    }

    void Search_Changed(object sender, TextChangedEventArgs e) => Search();

    void Search() => Games.ItemsSource = _rows.Where(r => r.Game.Title.Contains(SearchBox.Text.Trim(),
        StringComparison.CurrentCultureIgnoreCase)).ToList();

    void Ok_Click(object sender, RoutedEventArgs e) => Accept();

    void Games_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(Games, d) != null) Accept();
    }

    void Accept()
    {
        if (Games.SelectedItem is not Row row) { Message.Text = Lang.T("selectGame"); return; }
        GameId = row.Game.Id;
        DialogResult = true;
    }
}
