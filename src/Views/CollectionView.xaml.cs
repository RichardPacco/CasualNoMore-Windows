using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// A Coleção: todos os jogos da pessoa, em lista, com um por linha; em estante, só os ícones; ou em linha do tempo, mês a mês. As três mostram os mesmos
/// jogos, com os mesmos filtros.
/// </summary>
public partial class CollectionView : UserControl
{
    const double DrawerWidth = 380, SideWidth = 290 + 14, RailWidth = 112 + 18, MonthWidth = 142 + 14, BarRoom = 20, TileStep = 68, BlockGap = 24, CardLeast = 290;
    static readonly Size Least = new(480, 345); // o que esta aba precisa em 100%: a menor janela que ela aceita, sem a barra e o rodapé

    public sealed record Fact(string Value, string Label, string Help = "");
    public sealed record Badge(LazyImage Picture, string Title, string Description, string When, bool Unlocked)
    {
        /// <summary>O mesmo que a dica mostra, para o leitor de tela.</summary>
        public string Tip => string.Join("\n", new[] { Title, Description, When }.Where(t => t != ""));
    }
    /// <summary>O que há dentro de um jogo aberto.</summary>
    public sealed record Card(IReadOnlyList<Fact> Facts, IReadOnlyList<Badge> Badges, string Message, bool CanRetry);
    public sealed record MarkLine(string Number, string Name, string When, LazyImage Picture);
    public sealed record YearLine(int Year, string Text, string Spoken, GridLength Done, GridLength Rest, bool IsHere = false);

    public abstract class Row(string key) : Observable
    {
        public string Key => key;
        public virtual bool CanOpen => false;
        public virtual string Spoken => "";
    }

    /// <summary>Um jogo. O mesmo objeto enquanto ele estiver na coleção, em qualquer das visões: só o que muda é redesenhado.</summary>
    public sealed class Item(int id) : Row("game" + id)
    {
        public int Id => id;
        public string Name { get; private set; } = "";
        public string Title { get; private set; } = "";
        public string Tag { get; private set; } = "";
        public string Console { get; private set; } = "";
        public string About { get; private set; } = "";
        public LazyImage? Picture { get; private set; }
        public Standing Standing { get; private set; }
        public string State { get; private set; } = "";
        public string Count { get; private set; } = "";
        /// <summary>As que o set ganhou depois de masterizado.</summary>
        public string Added { get; private set; } = "";
        public bool IsWhole { get; private set; }
        public GridLength Done { get; private set; }
        public GridLength Rest { get; private set; }
        public string When { get; private set; } = "";
        /// <summary>Na Linha do tempo, que já diz o mês e mostra a situação na borda.</summary>
        public string Line { get; private set; } = "";
        public string Mark { get; private set; } = "";
        public string MarkTip { get; private set; } = "";
        public bool IsWide { get; private set; }
        public bool IsCurrent { get; private set; }
        public bool IsPicked { get; private set; }
        public Card? Details { get; private set; }
        public bool IsOpen => Details != null;
        public override bool CanOpen => true;
        public override string Spoken => string.Join(", ", new[] { Title, State, Count, When }.Where(t => t != ""));
        public string Summary => string.Join(" · ", new[] { State, Count, When }.Where(t => t != ""));
        public string Place => string.Join(" · ", new[] { Tag, Console }.Where(t => t != ""));
        public string TrackName => $"{Lang.T("track")}: {Name}";
        public string SiteName => $"{Lang.T("viewSite")}: {Name}";

        public void Update(Collected game, LazyImage picture, string when, string line, int mark, bool wide, bool current, bool picked, Card? details)
        {
            var g = game.Game;
            var tag = string.Join(" · ", game.Tags);
            var state = Lang.T(game.Standing switch { Standing.Mastered => "colIsMastered", Standing.Beaten => "colIsBeaten", _ => "colPlaying" });
            var count = g.Total == 0 ? "" : g.Left > 0 ? Lang.T("colCount", g.Earned, g.Total) : g.Total == 1 ? Lang.T("wantSetOne") : Lang.T("colWhole", g.Total);
            var added = game.Standing != Standing.Mastered || g.Left == 0 ? "" : g.Left == 1 ? Lang.T("colAddedOne") : Lang.T("colAdded", g.Left);
            var about = wide ? game.Console : string.Join(" · ", new[] { game.Console, when }.Where(t => t != ""));
            var (number, tip) = mark == 0 ? ("", "") : (Lang.T("rank", mark), Lang.T("colMark", mark));
            // comparar o texto da situação basta para saber se o idioma mudou
            var now = (game.Name, g.Title, tag, game.Console, about, picture, game.Standing, state, count, added, g.Left == 0, g.Earned, g.Left, when, line, number, wide, current, picked, details);
            if (now == (Name, Title, Tag, Console, About, Picture, Standing, State, Count, Added, IsWhole, (int)Done.Value, (int)Rest.Value, When, Line, Mark, IsWide, IsCurrent, IsPicked, Details)) return;
            (Name, Title, Tag, Console, About, Picture, Standing, State, Count, Added, IsWhole, When, Line, Mark, MarkTip, IsWide, IsCurrent, IsPicked, Details)
                = (game.Name, g.Title, tag, game.Console, about, picture, game.Standing, state, count, added, g.Left == 0, when, line, number, tip, wide, current, picked, details);
            (Done, Rest) = (new(g.Earned, GridUnitType.Star), new(g.Left, GridUnitType.Star));
            Raise("");
        }
    }

    /// <summary>Uma prateleira, ou um pedaço dela, com quantos jogos ela tem ao todo.</summary>
    public sealed record Block(string Title, string Count, IReadOnlyList<Item> Items);
    public sealed class ShelfRow(string key, IReadOnlyList<Block> blocks) : Row(key) { public IReadOnlyList<Block> Blocks => blocks; }

    public sealed class MonthRow(string key, int? year, bool first, bool above, int columns, IReadOnlyList<Item> items) : Row(key)
    {
        string _title = "", _text = "";
        public int? Year => year;
        /// <summary>A primeira linha do mês, com o nome dele.</summary>
        public bool IsFirst => first;
        /// <summary>O mês em cima dos jogos, e não ao lado.</summary>
        public bool IsAbove => above;
        public int Columns => columns;
        public IReadOnlyList<Item> Items => items;
        public string Title { get => _title; set => Set(ref _title, value); }
        public string Text { get => _text; set => Set(ref _text, value); }
    }

    CollectionViewModel _games = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    readonly Dictionary<int, Item> _items = [];
    readonly Dictionary<int, (object Of, Card Card)> _cards = [];
    readonly TextBlock _ruler = new() { FontSize = 14, FontWeight = FontWeights.SemiBold };
    Dictionary<string, Row> _known = [];
    List<Row> _rows = [];
    DispatcherOperation? _refit;
    bool _filling, _wide, _tight, _up, _alone; // com pouca altura, o escolhido fica no lugar dos jogos
    int _hovered, _picked, _turn, _here; // com o mouse em cima, o escolhido, a última ordem pedida e o ano à vista
    double _room, _tall, _tools; // a largura para as linhas, a altura da página e a dos filtros, nas medidas de 100%
    int _fits; // até quantos por cento cabem na janela
    string _options = "";
    double? _kept; // onde a rolagem estava quando as linhas foram soltas

    CollectionOptions Options => _games.Options;
    bool IsList => Options.View == CollectionOptions.List;
    bool IsShelf => Options.View == CollectionOptions.Shelf;
    public Action? OptionsClosed { get; set; }
    public Action? ChooseRequested { get; set; }
    /// <summary>Os testes trocam: abrir o navegador apareceria na tela da pessoa.</summary>
    internal Action<string> OpenSite = address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    public CollectionView() => InitializeComponent();

    internal void Attach(CollectionViewModel games, MainViewModel model)
    {
        (_games, _model) = (games, model);
        games.Changed += Refresh;
        Theme.Changed += Refit;
        games.Released += Release;
        Lang.Changed += Refresh;
        IsVisibleChanged += (_, _) => { if (IsVisible) Refit(); else { Drawer.Visibility = Visibility.Collapsed; _hovered = 0; } };
        SizeChanged += Room_SizeChanged;
        SizeOption.Least = CollectionOptions.LeastZoom;
        SizeOption.Picked += percent => { Options.Zoom = percent; _games.Save(); Refit(); };
    }

    internal void Detach()
    {
        _games.Changed -= Refresh;
        Theme.Changed -= Refit;
        _games.Released -= Release;
        Lang.Changed -= Refresh;
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    ScrollViewer? Scroll => Rows.Template?.FindName("Scroll", Rows) as ScrollViewer;

    void Room_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    /// <summary>As medidas novas só valem depois desta passada.</summary>
    void Refit()
    {
        if (_games == null || _refit?.Status is DispatcherOperationStatus.Pending) return;
        _refit = Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Loaded);
    }

    /// <summary>Solta tudo o que tem imagem. Ao abrir de novo, a lista volta para o mesmo lugar.</summary>
    void Release()
    {
        _kept = Scroll?.VerticalOffset;
        (_known, _rows) = ([], []);
        _items.Clear();
        _cards.Clear();
        (Rows.ItemsSource, MarkList.ItemsSource, PickedGame.Content, PickedActions.Content, PickedDetails.Content) = (null, null, null, null, null);
    }

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _games == null || ActualWidth < 1) return; // ao abrir, atualiza tudo
        if (_picked != 0 && _games.Shown.All(g => g.Id != _picked)) _picked = 0;
        _filling = true;
        try
        {
            Arrange();
            ShowTools();
            ShowRows();
            ShowSide();
            ShowMessage();
            MeasureRoom();
            ShowPicked();
        }
        finally { _filling = false; }
        if (Drawer.IsVisible) ShowOptions();
    }

    void Arrange()
    {
        var over = ActualWidth < 1000; // sem lugar para as opções ao lado: por cima
        Grid.SetColumn(Drawer, over ? 0 : 1);
        Drawer.Width = Math.Min(DrawerWidth, ActualWidth);
        // as opções ficam fora do tamanho: elas não saem do lugar enquanto a pessoa experimenta
        var free = ActualWidth - (Drawer.IsVisible && !over ? DrawerWidth : 0);
        var most = Math.Max(1, Math.Min(free / Least.Width, ActualHeight / Least.Height));
        var zoom = Math.Min(Options.Zoom / 100.0, most);
        (Zoom.ScaleX, Zoom.ScaleY, _fits) = (zoom, zoom, (int)(most * 100));
        TipSize.SetScale(Page, zoom);
        var narrow = free / zoom < 800;
        Page.Margin = narrow ? new(16, 14, 16, 14) : new(20, 16, 20, 16);
        var room = free / zoom - Page.Margin.Left * 2;
        _tall = ActualHeight / zoom - Page.Margin.Top * 2;

        var any = _games.Shown.Count > 0;
        var side = IsList && any && room >= 760 + SideWidth && (Options.Marks && _games.Marks.Count > 0 || Options.Years && _games.Years.Count > 0);
        var rail = Options.View == CollectionOptions.Timeline && room >= 760 && RailYears().Count > 1;
        (Side.Visibility, Rail.Visibility) = (Show(side), Show(rail));
        _room = room - (side ? SideWidth : 0) - (rail ? RailWidth : 0);
        _wide = _room >= 740;
        if (IsList) Table.SetResourceReference(BackgroundProperty, "TableBack"); else Table.Background = null;

        // sem lugar para tudo numa linha, a busca sobe para o lado do jeito de ver; estreita, o Atualizar é o da barra do alto
        (_tight, _up) = (narrow, room < 1250);
        Grid.SetRow(FindArea, _up ? 0 : 1);
        Grid.SetColumn(FindArea, _up ? 1 : 0);
        (FindArea.Margin, FindArea.MaxWidth, FindArea.HorizontalAlignment) = (new(0, 0, narrow ? 0 : 10, 10), _up && !narrow ? 260 : double.PositiveInfinity, HorizontalAlignment.Stretch);
        Grid.SetColumn(Filters, _up ? 0 : 1);
        Grid.SetColumnSpan(Filters, _up ? 3 : 2);
        Panel host = _up ? Filters : Toolbar;
        if (SetArea.Parent is Panel before && before != host) { before.Children.Remove(SetArea); host.Children.Add(SetArea); }
        (SetWide.Visibility, SetTight.Visibility) = (Show(!narrow), Show(narrow));
    }

    // ---------- filtros e ordem ----------

    static readonly (Standing? Standing, string Text)[] Standings = [(null, "colAll"), (Standing.Playing, "colPlaying"), (Standing.Beaten, "colBeaten"), (Standing.Mastered, "masteredGames")];

    void ShowTools()
    {
        Toolbar.Visibility = Show(_games.IsReady && _games.Available.Count > 0);
        if (ViewChoices.Children.Count == 0)
        {
            foreach (var view in CollectionOptions.Views)
            {
                var choice = new RadioButton { Name = "View_" + view, GroupName = "CollectionView", Style = (Style)FindResource("Segment"), Tag = view };
                choice.SetResourceReference(ContentProperty, "T_col_" + view);
                choice.Click += (_, _) => { if (Options.View != view) Look(view); };
                ViewChoices.Children.Add(choice);
            }
            foreach (var (standing, text) in Standings)
            {
                var choice = new RadioButton { Name = "Only_" + text, GroupName = "CollectionStanding", Style = (Style)FindResource("Segment"), Tag = standing };
                choice.Click += (_, _) => _games.Standing = standing;
                StandingChoices.Children.Add(choice);
            }
            foreach (var order in CollectionOrder.Sets)
            {
                var choice = new RadioButton { Name = "Set_" + order, GroupName = "CollectionSet", Style = (Style)FindResource("Segment"), Tag = order };
                choice.SetResourceReference(ContentProperty, "T_colSet_" + order);
                choice.SetResourceReference(ToolTipProperty, "T_colSetTip_" + order);
                choice.Click += (_, _) => SortSets(order);
                SetChoices.Children.Add(choice);
            }
        }
        foreach (RadioButton choice in ViewChoices.Children) choice.IsChecked = (string)choice.Tag == Options.View;
        foreach (RadioButton choice in SetChoices.Children) choice.IsChecked = (string)choice.Tag == Options.SetOrder;
        foreach (var box in new[] { SetBox, BackSetBox }) WantView.Fill(box, CollectionOrder.Sets.Select(o => new WantView.Choice(o, Lang.T("colSet_" + o))), Options.SetOrder);
        foreach (var (choice, (standing, text)) in StandingChoices.Children.Cast<RadioButton>().Zip(Standings))
        {
            choice.IsChecked = _games.Standing == standing;
            var words = $"{Lang.T(text)} {_games.CountOf(standing).ToString("N0", Lang.Culture)}";
            if (choice.Content as string != words) choice.Content = words;
        }
        if (FindBox.Text != _games.Find) FindBox.Text = _games.Find;
        FindHint.Visibility = Show(FindBox.Text == "");
        WantView.Fill(ConsoleBox, _games.Consoles.Select(c => new WantView.Choice(c.Name, $"{c.Name} ({c.Count})")).Prepend(new("", Lang.T("wantAllConsoles"))), _games.Console);
        GroupBox.Visibility = Show(IsShelf);
        WantView.Fill(GroupBox, CollectionOrder.Groups.Select(g => new WantView.Choice(g, Lang.T("colGroup_" + g))), Options.Group);
        // a Linha do tempo só tem a ordem do tempo
        var timeline = Options.View == CollectionOptions.Timeline;
        SortBox.Visibility = Show(!timeline);
        WantView.Fill(SortBox, CollectionOrder.All.Select(o => new WantView.Choice(o, Lang.T("colSort_" + o))), Options.Order);
        SortTurn.Content = timeline ? Lang.T(Options.Oldest ? "colOldest" : "colNewest") + (Options.Oldest ? "  ↑" : "  ↓") : Options.Down ? "↓" : "↑";

        var stale = _games is { IsLoading: false, Error: { } error, IsReady: true } ? error : null;
        UpdateNote.Text = stale != null ? Lang.T("refreshFailed", stale.Message) : !_games.IsLoading && _games.UpdatedAt is { } at ? Lang.T("refreshedAt", at.ToLocalTime().ToString("t", Lang.Culture)) : "";
        UpdateNote.SetResourceReference(TextBlock.ForegroundProperty, stale != null ? "Gold" : "Dim");
        Update.Show(_games.IsLoading);
        // o que deu errado aparece em qualquer janela: sem lugar no alto, numa linha própria
        var below = stale != null;
        (UpdateArea.Visibility, Update.Visibility) = (Show(!_tight || below), Show(!_tight)); // estreita, o botão é o da barra do alto
        Grid.SetRow(UpdateArea, below ? 2 : 0);
        Grid.SetColumn(UpdateArea, below ? 0 : 2);
        Grid.SetColumnSpan(UpdateArea, below ? 3 : 1);
    }

    /// <summary>O jogo aberto continua aberto na outra visão.</summary>
    void Look(string view)
    {
        if (_games.Opened != 0) _picked = _games.Opened;
        (Options.View, _hovered) = (view, 0);
        _games.Rearrange();
    }

    void Find_Changed(object sender, TextChangedEventArgs e) { if (!_filling && _games != null) _games.Find = FindBox.Text; }
    void Console_Changed(object sender, SelectionChangedEventArgs e) { if (!_filling && ConsoleBox.SelectedItem is WantView.Choice choice) _games.Console = choice.Value; }
    void Sort_Changed(object sender, SelectionChangedEventArgs e) { if (!_filling && SortBox.SelectedItem is WantView.Choice choice && choice.Value != Options.Order) _games.SortBy(choice.Value); }
    void Group_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || GroupBox.SelectedItem is not WantView.Choice choice || choice.Value == Options.Group) return;
        Options.Group = choice.Value;
        _games.Rearrange();
    }
    void SortTurn_Click(object sender, RoutedEventArgs e)
    {
        if (Options.View != CollectionOptions.Timeline) { _games.SortBy(Options.Order); return; }
        Options.Oldest = !Options.Oldest;
        _games.Rearrange();
    }
    void Set_Changed(object sender, SelectionChangedEventArgs e) { if (!_filling && ((ComboBox)sender).SelectedItem is WantView.Choice choice) SortSets(choice.Value); }

    void SortSets(string order)
    {
        if (Options.SetOrder == order) return;
        Options.SetOrder = order;
        _games.Save();
    }

    void Update_Click(object sender, RoutedEventArgs e) => _ = _games.RefreshAsync();

    // ---------- as linhas ----------

    string Day(DateTime? at)
    {
        if (at?.ToLocalTime().Date is not { } day) return "";
        var today = _games.Now.ToLocalTime().Date;
        return day == today ? Lang.T("colToday") : day == today.AddDays(-1) ? Lang.T("yesterday") : Lang.T(day.Year == today.Year ? "colDay" : "colDayYear", day);
    }

    void ShowRows()
    {
        var marks = _games.Marks.ToDictionary(m => m.Game.Id, m => m.Number);
        foreach (var game in _games.Shown)
        {
            if (!_items.TryGetValue(game.Id, out var item)) _items[game.Id] = item = new(game.Id);
            var when = Day(IsList ? game.Last : game.At);
            var line = game.Standing == Standing.Mastered ? when : string.Join(", ", new[] { game.Standing == Standing.Beaten ? Lang.T("colIsBeaten") : Lang.T("colCount", game.Game.Earned, game.Game.Total), when }.Where(t => t != ""));
            item.Update(game, _games.Picture(game.Game.Icon), when, line, marks.GetValueOrDefault(game.Id), _wide, game.Id == _games.CurrentGame, !IsList && _picked == game.Id,
                _games.Opened == game.Id ? CardOf(game) : null);
        }
        List<Row> rows = IsList ? [.. _games.Shown.Select(g => _items[g.Id])] : IsShelf ? Shelves() : Months();
        _known = rows.ToDictionary(r => r.Key);

        var top = _turn != _games.Turn;
        _turn = _games.Turn;
        // volta ao começo antes de trocar as linhas: depois, a lista se ancora no que estava à vista e para um pouco abaixo
        if (top) { Scroll?.ScrollToTop(); UpdateLayout(); }
        if (!_rows.SequenceEqual(rows))
        {
            var at = top ? 0 : _kept ?? Scroll?.VerticalOffset ?? 0;
            _kept = null;
            Rows.ItemsSource = _rows = rows;
            UpdateLayout();
            Scroll?.ScrollToVerticalOffset(at);
        }
        ShowRail();
    }

    /// <summary>A mesma linha, se ela não mudou: só assim a tela não a refaz.</summary>
    T Same<T>(string key, Func<string, T> make) where T : Row => _known.GetValueOrDefault(key) as T ?? make(key);

    double WidthOf(string text)
    {
        _ruler.Text = text;
        _ruler.FontFamily = FontFamily;
        _ruler.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        return _ruler.DesiredSize.Width;
    }

    /// <summary>As prateleiras. As pequenas dividem uma linha, e uma grande ocupa quantas precisar.</summary>
    List<Row> Shelves()
    {
        var width = _room - BarRoom;
        var fit = Math.Max(1, (int)(width / TileStep));
        var (rows, line, used) = (new List<Row>(), new List<Block>(), 0.0);
        void End()
        {
            if (line.Count == 0) return;
            var blocks = line;
            rows.Add(Same($"shelf {Lang.Current} {string.Join(" ", blocks.Select(b => $"{b.Title}:{b.Count}:{string.Join(",", b.Items.Select(i => i.Id))}"))}", key => new ShelfRow(key, blocks)));
            (line, used) = ([], 0);
        }
        var left = CollectionOrder.Shelves(_games.Shown, Options.Group).Select(s => (Title: s.Title == "" && Options.Group == CollectionOrder.ByYear ? Lang.T("colNoDate") : s.Title, s.Games)).ToList();
        while (left.Count > 0)
        {
            double Need((string Title, List<Collected> Games) shelf) => Math.Max(Math.Min(shelf.Games.Count, fit) * TileStep, shelf.Title == "" ? 0 : 12 + WidthOf($"{shelf.Title}  {shelf.Games.Count:N0}"));
            // por console, o lugar que sobra vai para a próxima que couber; por ano, a ordem é a do tempo
            var next = line.Count == 0 ? 0 : left.FindIndex(s => s.Games.Count <= fit && used + BlockGap + Need(s) <= width);
            if (next < 0 || next > 0 && Options.Group == CollectionOrder.ByYear) { End(); continue; }
            var (title, games) = left[next];
            left.RemoveAt(next);
            var items = games.Select(g => _items[g.Id]).ToList();
            var count = games.Count.ToString("N0", Lang.Culture);
            if (items.Count <= fit)
            {
                used += (line.Count > 0 ? BlockGap : 0) + Need((title, games));
                line.Add(new(title, title == "" ? "" : count, items));
                continue;
            }
            foreach (var (part, i) in items.Chunk(fit).Select((p, i) => (p, i))) { line.Add(new(i == 0 ? title : "", i == 0 && title != "" ? count : "", part)); End(); }
        }
        End();
        return rows;
    }

    List<Row> Months()
    {
        var above = !_wide;
        var columns = Math.Max(1, (int)((_room - BarRoom - (above ? 0 : MonthWidth)) / CardLeast));
        var rows = new List<Row>();
        foreach (var month in CollectionOrder.Months(_games.Shown, Options.Oldest))
        {
            var items = month.Games.Select(g => _items[g.Id]).ToList();
            var mastered = month.Games.Count(g => g.Standing == Standing.Mastered);
            var title = month.Start is { } start ? Lang.T(start.Year == _games.Now.ToLocalTime().Year ? "colMonth" : "colMonthYear", start) : Lang.T(month.IsPlaying ? "colPlaying" : "colNoDate");
            title = char.ToUpper(title[0], Lang.Culture) + title[1..];
            var text = month.Start == null ? Lang.T(items.Count == 1 ? "wantCountOne" : "wantCount", items.Count)
                : mastered == 0 ? Lang.T("colMonthNone") : Lang.T(mastered == 1 ? "colMonthOne" : "colMonthMany", mastered);
            foreach (var (part, i) in items.Chunk(columns).Select((p, i) => (p, i)))
            {
                var row = Same($"month {month.Start?.Ticks} {month.IsPlaying} {i} {above} {columns} {string.Join(",", part.Select(p => p.Id))}", key => new MonthRow(key, month.Start?.Year, i == 0, above, columns, part));
                (row.Title, row.Text) = i == 0 ? (title, text) : ("", "");
                rows.Add(row);
            }
        }
        return rows;
    }

    // ---------- ao lado ----------

    void ShowSide()
    {
        if (Side.Visibility != Visibility.Visible) return;
        MarksArea.Visibility = Show(Options.Marks && _games.Marks.Count > 0);
        YearsArea.Visibility = Show(Options.Years && _games.Years.Count > 0);
        static void Put<T>(ItemsControl list, List<T> lines) { if (list.ItemsSource is not List<T> before || !before.SequenceEqual(lines)) list.ItemsSource = lines; }
        Put(MarkList, _games.Marks.Select(m => new MarkLine(Lang.T("rank", m.Number), m.Game.Name, Day(m.Game.At), _games.Picture(m.Game.Game.Icon))).ToList());
        var most = _games.Years.Count == 0 ? 0 : _games.Years.Max(y => y.Count);
        Put(YearList, _games.Years.Select(y => new YearLine(y.Year, y.Count.ToString("N0", Lang.Culture), $"{y.Year}: {y.Count}", new(y.Count, GridUnitType.Star), new(most - y.Count, GridUnitType.Star))).ToList());
    }

    /// <summary>Os anos com algum jogo terminado, na ordem da linha.</summary>
    List<(int Year, int Count)> RailYears()
    {
        var years = _games.Shown.Where(g => g.Standing != Standing.Playing && g.Year != null).GroupBy(g => g.Year!.Value).Select(g => (Year: g.Key, Count: g.Count()));
        return (Options.Oldest ? years.OrderBy(y => y.Year) : years.OrderByDescending(y => y.Year)).ToList();
    }

    /// <summary>Os anos, com o que está à vista marcado.</summary>
    void ShowRail()
    {
        if (Rail.Visibility != Visibility.Visible) return;
        _here = _rows.OfType<MonthRow>().Where(r => r.Year != null).FirstOrDefault(r => PlaceOf(r) is { } at && at.Bottom > 30)?.Year ?? _here;
        var years = RailYears();
        if (years.All(y => y.Year != _here)) _here = years.Count > 0 ? years[0].Year : 0;
        var lines = years.Select(y => new YearLine(y.Year, y.Count.ToString("N0", Lang.Culture), $"{y.Year}: {Lang.T(y.Count == 1 ? "wantCountOne" : "wantCount", y.Count)}", default, default, y.Year == _here)).ToList();
        if (RailList.ItemsSource is not List<YearLine> before || !before.SequenceEqual(lines)) RailList.ItemsSource = lines;
    }

    Rect? PlaceOf(Row row) => Rows.ItemContainerGenerator.ContainerFromItem(row) is ListBoxItem { IsVisible: true } box && Rows.IsAncestorOf(box) ? box.TransformToAncestor(Rows).TransformBounds(new(box.RenderSize)) : null;

    void Rows_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_games != null && e.VerticalChange != 0) ShowRail();
    }

    void Year_Click(object sender, RoutedEventArgs e)
    {
        var year = ((YearLine)((FrameworkElement)sender).DataContext).Year;
        if (_rows.OfType<MonthRow>().FirstOrDefault(r => r.Year == year) is not { } row) return;
        Rows.ScrollIntoView(row);
        UpdateLayout();
        // a lista calcula a altura das que não aparecem, e erra um pouco
        for (var i = 0; i < 4 && PlaceOf(row) is { } at && Math.Abs(at.Top) >= 1 && Scroll is { } scroll; i++)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + at.Top);
            UpdateLayout();
        }
        _here = year; // no fim da linha, ele pode não chegar ao alto
        ShowRail();
    }

    // ---------- um jogo ----------

    static int IdOf(object sender) => ((Item)((FrameworkElement)sender).DataContext).Id;

    /// <summary>O que há dentro do jogo. Só é refeito se algo mudou: são dezenas de imagens.</summary>
    Card CardOf(Collected game)
    {
        var (details, error) = (_games.DetailsOf(game.Id), _games.ErrorOf(game.Id));
        object of = (details, details?.NumUnlocked, error, Options.SetOrder, Lang.Current);
        if (_cards.TryGetValue(game.Id, out var last) && last.Of.Equals(of)) return last.Card;
        var card = details == null ? new Card([], [], error?.Message ?? Lang.T("loadingProfile"), error != null) : new(FactsOf(details), BadgesOf(details), "", false);
        _cards.Clear(); // só um fica aberto
        _cards[game.Id] = (of, card);
        return card;
    }

    static List<Fact> FactsOf(Game game)
    {
        var facts = new List<Fact>();
        if (game.Played > TimeSpan.Zero) facts.Add(new(PlayViewModel.Span(game.Played), Lang.T("colPlayed"), Lang.T("colPlayedHelp")));
        var mine = game.Achievements.Values.Where(a => a.Unlocked).ToList();
        if (mine.Count == 0) return facts;
        if (Mastery.From(game) is { } mastery) facts.Add(new(mastery.DaysText, Lang.T("colSpan")));
        else facts.Add(new(Lang.T("colDayYear", mine.Min(a => a.EarnedHardcore!.Value).ToLocalTime()), Lang.T("colFirst")));
        double Share(Achievement a) => AchievementItem.Share(Math.Max(a.NumAwarded, a.NumAwardedHardcore), game.Players);
        var rarest = mine.OrderBy(Share).ThenBy(a => a.Order).First();
        facts.Add(new(AchievementItem.Format(Share(rarest)), Lang.T("colRarest", rarest.Title)));
        return facts;
    }

    List<Badge> BadgesOf(Game game) => CollectionOrder.SortSet(game.Achievements.Values, Options.SetOrder)
        .Select(a => new Badge(_games.Picture(a.BadgePath), a.Title, a.Description, a.EarnedHardcore is { } at ? Lang.T("unlockedAt", at.ToLocalTime()) : Lang.T("locked"), a.Unlocked)).ToList();

    void DetailsRetry_Click(object sender, RoutedEventArgs e) => _ = _games.FetchAsync();
    async void Track_Click(object sender, RoutedEventArgs e) => await _model.TrackAsync(IdOf(sender));
    void Site_Click(object sender, RoutedEventArgs e) => OpenSite($"{ApiClient.SiteUrl}/game/{IdOf(sender)}");

    // na Lista, um clique abre o jogo embaixo da linha

    void Row_Click(object sender, MouseButtonEventArgs e) => Toggle((Item)((FrameworkElement)sender).DataContext);

    void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || e.OriginalSource is not ListBoxItem { DataContext: Item item }) return;
        Toggle(item);
        e.Handled = true;
    }

    void Toggle(Item item)
    {
        _games.Opened = _games.Opened == item.Id ? 0 : item.Id;
        if (_games.Opened == 0) return;
        UpdateLayout();
        Rows.ScrollIntoView(item);
    }

    // na Estante e na Linha do tempo, ele aparece embaixo da página

    void Tile_Enter(object sender, RoutedEventArgs e) => Hover(IdOf(sender));
    void Rows_MouseLeave(object sender, MouseEventArgs e) => Hover(0);

    void Hover(int id)
    {
        if (_hovered == id || !IsShelf) return;
        _hovered = id;
        ShowPicked();
    }

    void Tile_Click(object sender, RoutedEventArgs e)
    {
        var id = IdOf(sender);
        if (_games.Opened != 0) _games.Opened = id; // com as conquistas à vista, passa para as deste
        _picked = id;
        Refresh();
    }

    void Back_Click(object sender, RoutedEventArgs e)
    {
        (_picked, _games.Opened) = (0, 0);
        Refresh();
    }

    void PickedOpen_Click(object sender, RoutedEventArgs e)
    {
        if (PickedGame.Content is not Item item) return;
        _picked = item.Id;
        _games.Opened = _games.Opened == item.Id ? 0 : item.Id;
        Refresh();
    }

    bool Beside => _room >= 900;
    double HeadHeight => Beside ? 84 : 132;
    bool _low; // o jogo escolhido e a estante não cabem juntos

    /// <summary>Quanto sobra para os jogos, com os filtros e o escolhido à vista.</summary>
    void MeasureRoom()
    {
        if (Toolbar.Visibility == Visibility.Visible) { UpdateLayout(); if (Toolbar.IsVisible) _tools = Toolbar.ActualHeight + Toolbar.Margin.Bottom; }
        _low = _tall - _tools - 12 - HeadHeight < 170;
    }

    void ShowPicked()
    {
        var open = _picked != 0 && _games.Opened == _picked;
        // com as conquistas à vista, passar o mouse em outro não troca: a página mudaria de tamanho embaixo do mouse
        var id = !open && !_low && IsShelf && _hovered != 0 && _games.Shown.Any(g => g.Id == _hovered) ? _hovered : _picked;
        var item = !IsList && id != 0 ? _items.GetValueOrDefault(id) : null;
        PickedArea.Visibility = Show(!IsList && _games.Shown.Count > 0 && (IsShelf && !_low || item != null));
        _alone = _low && item != null;
        BackRow.Visibility = Show(_alone);
        if (_alone) (Toolbar.Visibility, Table.Visibility, Rail.Visibility) = (Visibility.Collapsed, Visibility.Collapsed, Visibility.Collapsed); else Table.Visibility = Visibility.Visible;
        DockPanel.SetDock(PickedArea, _alone ? Dock.Top : Dock.Bottom);
        PickedArea.Margin = new(0, _alone ? 0 : 12, 0, 0);
        if (PickedArea.Visibility != Visibility.Visible) { PickedDetails.Content = null; return; }
        (PickedHint.Visibility, PickedGame.Visibility, PickedButtons.Visibility) = (Show(item == null), Show(item != null), item != null ? Visibility.Visible : Visibility.Hidden);
        (PickedGame.Content, PickedActions.Content) = (item, item);
        PickedOpen.Content = Lang.T(open ? "colHideSet" : "colShowSet");
        // a altura não muda com o jogo: senão, a estante andaria embaixo do mouse. Sem lugar ao lado, os botões descem
        Grid.SetRow(PickedButtons, Beside ? 0 : 1);
        Grid.SetColumn(PickedButtons, Beside ? 1 : 0);
        PickedButtons.Margin = Beside ? new(14, 0, 0, 0) : new(0, 0, 0, 12);
        PickedHead.Height = HeadHeight;
        PickedMore.Visibility = Show(open);
        PickedMore.MaxHeight = _alone ? Math.Max(90, _tall - HeadHeight - 46 - 12) : Math.Min(_tall * 0.36, _tall - _tools - HeadHeight - 12 - 12 - 110);
        PickedDetails.Content = open ? item?.Details : null;
    }

    // ---------- sem jogos para mostrar ----------

    void ShowMessage()
    {
        var (title, text, button) = _games switch
        {
            { Shown.Count: > 0 } => ("", "", ""),
            { IsReady: false, Error: { } error, IsLoading: false } => (error.Message, "", "retry"),
            { IsReady: false } => (Lang.T("loadingProfile"), "", ""),
            { Available.Count: 0 } => (Lang.T("noGamesYet"), Lang.T("noGamesYetText"), "chooseGame"),
            _ => (Lang.T("wantNoMatch"), "", "wantClear"),
        };
        MessageArea.Visibility = Show(title != "");
        Rows.Visibility = Show(title == "");
        (MessageTitle.Text, MessageText.Text, MessageText.Visibility, MessageButton.Visibility, MessageButton.Tag) = (title, text, Show(text != ""), Show(button != ""), button);
        MessageButton.Content = button != "" ? Lang.T(button) : null;
    }

    void Message_Click(object sender, RoutedEventArgs e)
    {
        switch (MessageButton.Tag)
        {
            case "retry": _ = _games.RefreshAsync(); break;
            case "chooseGame": ChooseRequested?.Invoke(); break;
            case "wantClear": _games.ClearFilters(); break;
        }
    }

    // ---------- opções ----------

    void ShowOptions()
    {
        SizeOption.Show(Options.Zoom, _fits);
        var state = $"{Lang.Current} {Options.Marks} {Options.Years} {Options.Subsets}";
        if (state == _options) return; // não refaz à toa: a pessoa pode estar com o mouse numa delas
        _options = state;
        var focus = (Keyboard.FocusedElement as FrameworkElement)?.Name;
        OptionList.Children.Clear();
        void Add(string text, string? help, bool on, Action<bool> set) => OptionList.Children.Add(OptionLine.Switch(text, help, on, v => { set(v); _games.Save(); }));
        Add("colMarks", "colSideHelp", Options.Marks, v => Options.Marks = v);
        Add("colYears", "colSideHelp", Options.Years, v => Options.Years = v);
        Add("wantSubsets", "wantSubsetsHelp", Options.Subsets, v => Options.Subsets = v);
        if (!string.IsNullOrEmpty(focus)) (LogicalTreeHelper.FindLogicalNode(OptionList, focus) as FrameworkElement)?.Focus();
    }

    internal void ToggleOptions()
    {
        Drawer.Visibility = Show(!Drawer.IsVisible);
        _options = "";
        Refresh();
        Refit(); // a página ficou mais larga ou mais estreita
        if (Drawer.IsVisible) CloseOptions.Focus(); else OptionsClosed?.Invoke();
    }

    void CloseOptions_Click(object sender, RoutedEventArgs e) => ToggleOptions();

    /// <summary>Esc fecha o que está por cima. Falso se não havia nada.</summary>
    internal bool CloseTop()
    {
        if (Drawer.IsVisible) ToggleOptions();
        else if (_games.Find != "") _games.Find = "";
        else if (_games.Opened != 0 && (IsList || _games.Opened == _picked)) _games.Opened = 0;
        else if (!IsList && _picked != 0) { _picked = 0; Refresh(); }
        else return false;
        return true;
    }
}
