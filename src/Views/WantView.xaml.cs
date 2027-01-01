using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// A lista Quero jogar: o que começar depois. Com lugar, uma tabela que compara os jogos lado a lado, com a ficha do escolhido; numa janela estreita,
/// uma linha por jogo com o dado da ordem escolhida, e a ficha abre embaixo dele.
/// </summary>
public partial class WantView : UserControl
{
    const double Gap = 14, CardWidth = 300, DrawerWidth = 380, NameRoom = 250, ChevronRoom = 26, Edge = 16, TableLeast = 760, MetricWidth = 132;
    static readonly Size Least = new(480, 345); // o que esta aba precisa em 100%: a menor janela que ela aceita, sem a barra e o rodapé
    static readonly Dictionary<string, double> Widths = new()
    {
        [WantOrder.Mastery] = 96, [WantOrder.Beat] = 90, [WantOrder.Points] = 70, [WantOrder.Rate] = 82, [WantOrder.Retro] = 102, [WantOrder.Missable] = 86, [WantOrder.Rarest] = 84,
        [WantOrder.Players] = 88, [WantOrder.Achievements] = 100, [WantOrder.Ratio] = 114, [WantOrder.Console] = 200,
    };

    public enum Look { Plain, Dim, Strong, Danger }
    public sealed record Cell(string Value, string Note, double Width, Look Look) { public string? Tip => Width >= 200 ? Value : null; }
    public sealed record Fact(string Label, string Value, string Note = "", bool Danger = false);
    public sealed record Choice(string Value, string Text);

    /// <param name="Inline">Na ficha que abre embaixo do jogo, que tem outro fundo.</param>
    public sealed record HashLine(string Name, string Md5, string Source, bool Inline);
    /// <summary>Os arquivos que o set aceita. More é o botão que mostra os outros, quando são muitos.</summary>
    public sealed record HashCard(string Count, IReadOnlyList<HashLine> Lines, string Message, bool CanRetry, string More);

    /// <summary>A ficha de um jogo.</summary>
    /// <param name="Hashes">null com eles desligados, ou num jogo que ainda não tem set.</param>
    public sealed record Card(int Id, string Name, string About, LazyImage Picture, Fact Mastery, Fact Beat, IReadOnlyList<Fact> Facts, HashCard? Hashes, bool IsCurrent, string When, bool CanUpdate)
    {
        public IReadOnlyList<Fact> All => [Mastery, Beat, .. Facts];
        public string TrackName => $"{Lang.T("track")}: {Name}";
    }

    /// <summary>Um jogo na lista. O mesmo objeto enquanto ele estiver nela: só o que muda é redesenhado.</summary>
    public sealed class Row(int id) : Observable
    {
        public int Id => id;
        public string Name { get; private set; } = "";
        public string Title { get; private set; } = "";
        public string About { get; private set; } = "";
        public string Missable { get; private set; } = "";
        public LazyImage? Picture { get; private set; }
        public IReadOnlyList<Cell> Cells { get; private set; } = [];
        public double Height { get; private set; }
        public double IconSize { get; private set; }
        public double NameWidth { get; private set; }
        /// <summary>A ficha abre embaixo do jogo.</summary>
        public bool Opens { get; private set; }
        public Card? Details { get; private set; }
        public bool IsOpen => Details != null;
        public bool IsPicked { get; private set; }

        public void Update(WantEntry entry, string about, string missable, LazyImage picture, IReadOnlyList<Cell> cells, bool table, double nameWidth, bool opens, Card? details, bool picked)
        {
            var same = Cells.SequenceEqual(cells);
            var now = (entry.Game.Name, entry.Game.Title, about, missable, picture, table ? 52.0 : 62.0, table ? 36.0 : 44.0, nameWidth, opens, details, picked);
            if (same && now == (Name, Title, About, Missable, Picture, Height, IconSize, NameWidth, Opens, Details, IsPicked)) return;
            (Name, Title, About, Missable, Picture, Height, IconSize, NameWidth, Opens, Details, IsPicked) = now;
            if (!same) Cells = cells;
            Raise("");
        }
    }

    WantViewModel _want = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    readonly Dictionary<int, Row> _known = [];
    List<Row> _rows = [];
    DispatcherOperation? _refit;
    bool _filling, _table;
    int _chosen, _picked, _opened, _turn; // o que a pessoa escolheu, o da ficha (sem escolha, o primeiro) e o que está aberto na lista
    double _bar, _width; // a barra de rolagem e a largura da aba, nas medidas de 100%
    int _fits; // até quantos por cento cabem na janela
    string _options = "", _hidden = "";
    List<string> _columns = [];

    WantOptions Options => _want.Options;
    /// <summary>Trocar de usuário fica no perfil.</summary>
    public Action? SwitchRequested { get; set; }
    public Action? OptionsClosed { get; set; }
    /// <summary>Os testes trocam: abrir o navegador apareceria na tela da pessoa.</summary>
    internal Action<string> OpenSite = address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
    /// <summary>Um número de 0 até o limite. Os testes trocam.</summary>
    internal Func<int, int> Draw = Random.Shared.Next;

    public WantView() => InitializeComponent();

    internal void Attach(WantViewModel want, MainViewModel model)
    {
        (_want, _model) = (want, model);
        want.Changed += Refresh;
        Theme.Changed += Refit;
        want.Progressed += ShowStrip;
        Lang.Changed += Refresh;
        IsVisibleChanged += (_, _) => { if (IsVisible) Refit(); else Drawer.Visibility = Visibility.Collapsed; };
        SizeChanged += Room_SizeChanged;
        SizeOption.Least = WantOptions.LeastZoom;
        SizeOption.Picked += percent => { Options.Zoom = percent; _want.Save(); Refit(); };
    }

    internal void Detach()
    {
        _want.Changed -= Refresh;
        Theme.Changed -= Refit;
        _want.Progressed -= ShowStrip;
        Lang.Changed -= Refresh;
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    ScrollViewer? Scroll => Rows.Template?.FindName("Scroll", Rows) as ScrollViewer;

    void Room_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    /// <summary>As medidas novas só valem depois desta passada.</summary>
    void Refit()
    {
        if (_want == null || _refit?.Status is DispatcherOperationStatus.Pending) return;
        _refit = Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Loaded);
    }

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _want == null || ActualWidth < 1) return; // ao abrir, atualiza tudo
        _filling = true;
        try
        {
            Arrange();
            ShowFilters();
            ShowHeader();
            ShowRows();
            ShowMessage();
        }
        finally { _filling = false; }
        ShowStrip();
        if (Drawer.IsVisible) ShowOptions();
    }

    /// <summary>Tabela ou lista, a ficha ao lado ou embaixo, e as colunas que cabem.</summary>
    void Arrange()
    {
        var over = ActualWidth < 1000; // sem lugar para as opções ao lado: por cima
        Grid.SetColumn(Drawer, over ? 0 : 1);
        Drawer.Width = Math.Min(DrawerWidth, ActualWidth);
        // as opções ficam fora do tamanho: elas não saem do lugar enquanto a pessoa experimenta
        var free = ActualWidth - (Drawer.IsVisible && !over ? DrawerWidth : 0);
        var most = Math.Max(1, Math.Min(free / Least.Width, ActualHeight / Least.Height));
        var zoom = Math.Min(Options.Zoom / 100.0, most);
        (Zoom.ScaleX, Zoom.ScaleY, _width, _fits) = (zoom, zoom, free / zoom, (int)(most * 100));
        TipSize.SetScale(Page, zoom);
        var narrow = _width < 800;
        Page.Margin = narrow ? new(16, 14, 16, 14) : new(20, 16, 20, 16);
        var room = _width - Page.Margin.Left * 2;
        _table = room >= TableLeast;
        var wanted = WantOrder.All.Where(c => Widths.ContainsKey(c) && Options.Columns.Contains(c)).ToList();
        // a ficha só fica ao lado se sobrar lugar para comparar os jogos: as colunas escolhidas ou, se forem muitas, o tanto que vem de fábrica
        var least = NameRoom + Edge + Math.Min(wanted.Sum(c => Widths[c]), WantOptions.DefaultColumns.Sum(c => Widths[c]));
        var beside = Options.Card && _table && _want.Shown.Count > 0 && room - CardWidth - Gap >= least;
        Side.Visibility = Show(beside);
        var left = room - NameRoom - Edge - (beside ? CardWidth + Gap : ChevronRoom);
        _columns = [];
        foreach (var column in wanted)
            if (Widths[column] <= left) { _columns.Add(column); left -= Widths[column]; }
        _hidden = _table ? string.Join(", ", wanted.Except(_columns).Select(c => Lang.T("want_" + c))) : "";
        // os botões da direita ficam só com o ícone quando o nome empurraria os filtros para outra linha
        var words = room >= 1290;
        UpdateAllText.Visibility = SurpriseText.Visibility = Show(words);
        if (words) Surprise.ClearValue(ToolTipProperty); else Surprise.SetResourceReference(ToolTipProperty, "T_wantSurprise");
        // estreita: a busca e os botões numa linha, e os filtros na de baixo
        Grid.SetRow(Filters, narrow ? 1 : 0);
        Grid.SetColumn(Filters, narrow ? 0 : 1);
        Grid.SetColumnSpan(Filters, narrow ? 3 : 1);
        FindColumn.Width = narrow ? new(1, GridUnitType.Star) : new(210);
        FilterColumn.Width = narrow ? new(0) : new(1, GridUnitType.Star);
        ShowBar();
    }

    /// <summary>O título de cada coluna fica em cima dela também com a barra de rolagem à vista.</summary>
    void ShowBar()
    {
        HeaderRoom.Margin = new(0, 0, _bar + Edge, 0);
        Heads.Margin = new(0, 0, _table && !Side.IsVisible && Side.Visibility != Visibility.Visible ? ChevronRoom - 1 : 0, 0);
    }

    void Rows_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        var bar = Scroll is { ActualWidth: > 0 } scroll ? Math.Max(0, scroll.ActualWidth - scroll.ViewportWidth) : 0;
        if (Math.Abs(bar - _bar) < 0.5) return;
        _bar = bar;
        ShowBar();
    }

    void ShowFilters()
    {
        Toolbar.Visibility = Show(_want.Games is { Count: > 0 });
        if (FindBox.Text != _want.Find) FindBox.Text = _want.Find;
        FindHint.Visibility = Show(FindBox.Text == "");
        NoMissable.IsChecked = _want.NoMissable;
        if (LimitChoices.Tag as string != Lang.Current)
        {
            LimitChoices.Children.Clear();
            foreach (var limit in WantViewModel.Limits)
            {
                var choice = new RadioButton { Name = "Limit_" + limit, GroupName = "WantLimit", Style = (Style)FindResource("Segment"), Content = limit == 0 ? Lang.T("wantAny") : Lang.T("wantUpTo", limit), Tag = limit };
                choice.Click += (_, _) => _want.Limit = limit;
                LimitChoices.Children.Add(choice);
            }
            LimitChoices.Tag = Lang.Current;
        }
        foreach (RadioButton choice in LimitChoices.Children) choice.IsChecked = (int)choice.Tag == _want.Limit;
        Fill(ConsoleBox, _want.Consoles.Select(c => new Choice(c.Name, $"{c.Name} ({c.Count})")).Prepend(new("", Lang.T("wantAllConsoles"))), _want.Console);
        Surprise.IsEnabled = _want.Shown.Count > 0;
        ShowUpdateAll();
    }

    /// <summary>Refaz as opções só se mudaram: a lista pode estar aberta.</summary>
    internal static void Fill(ComboBox box, IEnumerable<Choice> choices, string value)
    {
        var all = choices.ToList();
        if (box.ItemsSource is not List<Choice> before || !before.SequenceEqual(all)) box.ItemsSource = all;
        box.SelectedItem = all.Find(c => c.Value == value);
    }

    void ShowUpdateAll()
    {
        var count = _want.Known.Total;
        UpdateAll.IsEnabled = count > 0 && !_want.Fetcher.IsRunning;
        UpdateAll.ToolTip = _want.Fetcher.IsRunning ? Lang.T("wantUpdatingAll") : Lang.T("wantUpdateAllTip", count, Minutes(count));
    }

    static int Minutes(int games) => Math.Max(1, (int)Math.Ceiling(games * StatsFetcher.Pace.TotalMinutes));

    string CountText => _want.IsFiltered ? Lang.T("wantCountOf", _want.Shown.Count, _want.Available.Count) : Lang.T(_want.Available.Count == 1 ? "wantCountOne" : "wantCount", _want.Available.Count);

    void ShowHeader()
    {
        Header.Visibility = Show(_want.Shown.Count > 0);
        (ColumnHeads.Visibility, SortArea.Visibility) = (Show(_table), Show(!_table));
        Count.Text = SortCount.Text = CountText;
        if (_table)
        {
            if (!Heads.Children.OfType<Button>().Select(b => (string)b.Tag).SequenceEqual(_columns))
            {
                Heads.Children.Clear();
                foreach (var column in _columns)
                {
                    var head = new Button { Name = "Head_" + column, Style = (Style)FindResource("ColumnHead"), Tag = column, Width = Widths[column], HorizontalContentAlignment = HorizontalAlignment.Right };
                    head.Click += Head_Click;
                    Heads.Children.Add(head);
                }
            }
            foreach (var head in Heads.Children.OfType<Button>().Prepend(Head_name))
            {
                var (column, active) = ((string)head.Tag, Options.Order == (string)head.Tag);
                head.Content = Lang.T("wantHead_" + column) + (active ? Options.Down ? " ↓" : " ↑" : "");
                head.FontWeight = active ? FontWeights.Bold : FontWeights.Medium;
                if (active) head.SetResourceReference(ForegroundProperty, "ColumnOn"); else head.ClearValue(ForegroundProperty);
                AutomationProperties.SetName(head, Lang.T("wantSortBy", Lang.T("want_" + column)));
            }
            return;
        }
        Fill(SortBox, WantOrder.All.Select(o => new Choice(o, Lang.T("want_" + o))), Options.Order);
        SortTurn.Content = Options.Down ? "↓" : "↑";
        SortTurn.ToolTip = Lang.T("wantTurn");
        AutomationProperties.SetName(SortTurn, Lang.T("wantTurn"));
    }

    void ShowRows()
    {
        var beside = Side.Visibility == Visibility.Visible;
        _picked = (_want.Shown.FirstOrDefault(e => e.Game.Id == _chosen) ?? _want.Shown.FirstOrDefault())?.Game.Id ?? 0;
        var (shown, chosen) = beside ? (_picked, _picked == _chosen) : (_want.Shown.Any(e => e.Game.Id == _opened) ? _opened : 0, true);
        _want.Show(shown, chosen);
        var rows = new List<Row>(_want.Shown.Count);
        foreach (var entry in _want.Shown)
        {
            var id = entry.Game.Id;
            if (!_known.TryGetValue(id, out var row)) _known[id] = row = new(id);
            var missable = !_table && entry.Stats?.Missable is > 0 and var many ? Lang.T(many == 1 ? "wantMissableOne" : "wantMissableMany", many) : "";
            // numa linha com a etiqueta de perdíveis, o nome deixa espaço para ela
            var name = _table ? double.PositiveInfinity : Math.Max(90, _width - 32 - 44 - 30 - MetricWidth - ChevronRoom - Edge - 14 - (missable != "" ? 98 : 0));
            row.Update(entry, About(entry.Game), missable, _want.Picture(entry.Game.Icon), _table ? _columns.Select(c => CellOf(entry, c)).ToList() : [Metric(entry)], _table, name,
                !beside, !beside && _opened == id ? CardOf(entry) : null, beside && _picked == id);
            rows.Add(row);
        }
        if (beside && _want.Shown.FirstOrDefault(e => e.Game.Id == _picked) is { } picked)
        {
            var other = SideContent.Content is not Card { Id: var last } || last != _picked;
            SideContent.Content = CardOf(picked);
            if (other) FindScroll(SideContent)?.ScrollToTop(); // a ficha anterior podia estar rolada até os hashes
        }
        var top = _turn != _want.Turn;
        _turn = _want.Turn;
        // volta ao começo antes de trocar as linhas: depois, a lista se ancora no jogo que estava à vista e para um pouco abaixo do primeiro
        if (top) { Scroll?.ScrollToTop(); UpdateLayout(); }
        if (!_rows.SequenceEqual(rows))
        {
            var at = Scroll?.VerticalOffset ?? 0;
            Rows.ItemsSource = _rows = rows;
            UpdateLayout();
            Scroll?.ScrollToVerticalOffset(at);
        }
        Rows.SelectedItem = rows.Find(r => r.Id == _picked);
    }

    static string About(WantedGame g) => string.Join(" · ", [.. g.Tags, g.ShortConsole, g.Achievements == 0 ? Lang.T("wantNoSet") : Lang.T(g.Achievements == 1 ? "wantSetOne" : "wantSet", g.Achievements).Replace(' ', '\u00A0')]); // o número não se separa da palavra

    /// <summary>Sem o dado: "..." se ele ainda vai chegar, e um traço se o site não o tem.</summary>
    string Missing(WantEntry e) => e.Stats == null && e.Game.Achievements > 0 && _want.Fetcher.IsRunning ? "..." : "–";

    static string Few(WantEntry e, string column) => column == WantOrder.Mastery && e.FewMastery || column == WantOrder.Beat && e.FewBeat ? Lang.T("wantFew") : "";

    Cell CellOf(WantEntry e, string column)
    {
        var text = WantViewModel.Text(e, column);
        var note = column == WantOrder.Retro && !_columns.Contains(WantOrder.Ratio) ? WantViewModel.Text(e, WantOrder.Ratio) ?? "" : Few(e, column);
        var look = text == null || column == WantOrder.Missable && e.Stats?.Missable == 0 ? Look.Dim : column == WantOrder.Missable ? Look.Danger : Look.Plain;
        return new(text ?? Missing(e), note, Widths[column], look);
    }

    /// <summary>Numa janela estreita, o dado da ordem escolhida; pelo nome ou pelo console, o tempo de mastery.</summary>
    Cell Metric(WantEntry e)
    {
        var column = Options.Order is WantOrder.Name or WantOrder.Console ? WantOrder.Mastery : Options.Order;
        var text = WantViewModel.Text(e, column);
        var note = text == null ? Lang.T("wantHead_" + column) : Few(e, column) is { Length: > 0 } few ? few
            : column == WantOrder.Mastery && WantViewModel.Text(e, WantOrder.Rate) is { } rate ? Lang.T("wantPerHour", rate) : Lang.T("wantHead_" + column);
        return new(text ?? Missing(e), note, MetricWidth, text == null ? Look.Dim : Look.Strong);
    }

    Card CardOf(WantEntry e)
    {
        Fact Of(string column, string label) => new(Lang.T(label), WantViewModel.Text(e, column) ?? Missing(e), Few(e, column), column == WantOrder.Missable && e.Stats?.Missable > 0);
        var updating = _want.Updating == e.Game.Id;
        var when = _want.NoteOf(e.Game.Id) is { Length: > 0 } note ? note : e.Game.Achievements == 0 ? Lang.T("wantNoSetYet") : e.Stats is not { } stats ? Lang.T("wantNoData") : When(stats.At);
        return new(e.Game.Id, e.Game.Name, About(e.Game), _want.Picture(e.Game.Icon), Of(WantOrder.Mastery, "wantToMaster"), Of(WantOrder.Beat, "wantToBeat"),
            new[] { WantOrder.Achievements, WantOrder.Points, WantOrder.Rate, WantOrder.Retro, WantOrder.Ratio, WantOrder.Players, WantOrder.Rarest, WantOrder.Missable }.Select(c => Of(c, "want_" + c)).ToList(),
            Options.Hashes && e.Game.Achievements > 0 ? HashesOf(e.Game.Id) : null, e.Game.Id == _want.CurrentGame, when, !updating && _want.Updating == 0 && e.Game.Achievements > 0);
    }

    // ---------- os hashes ----------

    /// <summary>Quantos aparecem antes do "Mostrar os outros".</summary>
    const int FewHashes = 4;
    int _allHashes; // o jogo que mostra todos

    HashCard HashesOf(int game)
    {
        if (_want.HashesErrorOf(game) is { } error) return new("", [], error.Message, true, "");
        if (_want.HashesOf(game) is not { } files) return new("", [], Lang.T(_want.WantsHashes(game) || _want.Updating == game ? "hashLoading" : "hashClick"), false, "");
        if (files.Count == 0) return new("", [], Lang.T("hashNone"), false, "");
        var rest = _allHashes == game || files.Count <= FewHashes + 1 ? 0 : files.Count - FewHashes; // para esconder um só, não vale o botão
        return new(files.Count.ToString("N0", Lang.Culture), files.Take(files.Count - rest).Select(f => new HashLine(f.Name != "" ? f.Name : Lang.T("hashNoName"), f.Md5, f.Source, Side.Visibility != Visibility.Visible)).ToList(),
            "", false, rest > 0 ? Lang.T("hashMore", rest) : "");
    }

    void MoreHashes_Click(object sender, RoutedEventArgs e) { _allHashes = CardAt(sender).Id; Refresh(); }
    async void RetryHashes_Click(object sender, RoutedEventArgs e) => await _want.AskHashesAsync(CardAt(sender).Id);

    static ScrollViewer? FindScroll(DependencyObject at)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(at); i++)
            if (System.Windows.Media.VisualTreeHelper.GetChild(at, i) is var child && (child as ScrollViewer ?? FindScroll(child)) is { } found) return found;
        return null;
    }

    string When(DateTime at) => at.ToLocalTime().Date == _want.Now.ToLocalTime().Date ? Lang.T("wantDataToday") : Lang.T("wantDataOf", at.ToLocalTime());

    void ShowMessage()
    {
        var (title, text, button) = _want switch
        {
            { Shown.Count: > 0 } => ("", "", ""),
            { IsPrivate: true } => (Lang.T("wantPrivate", _model.UserName), Lang.T("wantPrivateText"), "changeUser"),
            { Error: { } error, Games: null } => (error.Message, "", "retry"),
            { Games: null } => (Lang.T("loadingProfile"), "", ""),
            { Games.Count: 0 } => (Lang.T("wantEmpty"), Lang.T("wantEmptyText"), "wantOpenSite"),
            { Available.Count: 0 } => (Lang.T("wantAllHidden"), Lang.T("wantAllHiddenText"), ""),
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
            case "changeUser": SwitchRequested?.Invoke(); break;
            case "retry": _ = _want.LoadAsync(true); break;
            case "wantOpenSite": OpenSite(ApiClient.SiteUrl); break;
            case "wantClear": _want.ClearFilters(); break;
        }
    }

    // ---------- a busca dos dados ----------

    void ShowStrip()
    {
        if (!IsVisible) return;
        ShowUpdateAll();
        var (fetcher, (have, total)) = (_want.Fetcher, _want.Known);
        var left = fetcher.Total - fetcher.Done;
        // o texto, o que dá para fazer e se há andamento
        var (title, text, go) = _want.Games is not { Count: > 0 } ? ("", "", "")
            : fetcher.IsHeld ? (Lang.T("wantHeld", fetcher.Done, fetcher.Total), Lang.T("wantHeldText"), "wantInsist")
            : fetcher.Wait > TimeSpan.Zero ? (Lang.T("wantFetching", fetcher.Done, fetcher.Total), Lang.T("wantLimited", (int)Math.Ceiling(fetcher.Wait.TotalSeconds)), "")
            : fetcher.IsRunning ? (Lang.T("wantFetching", fetcher.Done, fetcher.Total), Lang.T("wantFetchingText", Minutes(left)), "")
            : fetcher.Error is { } error ? (Lang.T("wantStopped", fetcher.Done, fetcher.Total), error.Message, "wantContinue")
            : have < total ? (Lang.T("wantPartial", have, total), Lang.T("wantPartialText"), "wantFetchRest")
            : _want.Error is { } failed ? (Lang.T("wantListFailed"), failed.Message, "retry") : ("", "", "");
        Strip.Visibility = Show(title != "");
        (StripTitle.Text, StripText.Text, StripGo.Visibility, StripGo.Tag, StripStop.Visibility, StripBar.Visibility) = (title, text, Show(go != ""), go, Show(fetcher.IsRunning), Show(fetcher.IsRunning));
        StripGo.Content = go != "" ? Lang.T(go) : null;
        (StripDone.Width, StripRest.Width) = (new(fetcher.Done, GridUnitType.Star), new(Math.Max(0, left), GridUnitType.Star));
    }

    void StripGo_Click(object sender, RoutedEventArgs e)
    {
        switch (StripGo.Tag)
        {
            case "wantInsist": _want.Insist(); break;
            case "wantContinue": _want.Continue(); break;
            case "wantFetchRest": _want.FetchMissing(true); break;
            case "retry": _ = _want.LoadAsync(true); break;
        }
        Refresh();
    }

    void StripStop_Click(object sender, RoutedEventArgs e) => _want.Stop();
    void UpdateAll_Click(object sender, RoutedEventArgs e) { _want.UpdateAll(); Refresh(); }
    async void UpdateOne_Click(object sender, RoutedEventArgs e) => await _want.UpdateAsync(CardAt(sender).Id);

    // ---------- filtros e ordem ----------

    void Find_Changed(object sender, TextChangedEventArgs e) { if (!_filling && _want != null) _want.Find = FindBox.Text; }
    void Console_Changed(object sender, SelectionChangedEventArgs e) { if (!_filling && ConsoleBox.SelectedItem is Choice choice) _want.Console = choice.Value; }
    void Sort_Changed(object sender, SelectionChangedEventArgs e) { if (!_filling && SortBox.SelectedItem is Choice choice && choice.Value != Options.Order) _want.SortBy(choice.Value); }
    void SortTurn_Click(object sender, RoutedEventArgs e) => _want.SortBy(Options.Order);
    void NoMissable_Click(object sender, RoutedEventArgs e) => _want.NoMissable = NoMissable.IsChecked == true;
    void Head_Click(object sender, RoutedEventArgs e) => _want.SortBy((string)((Button)sender).Tag);

    // ---------- escolher um jogo ----------

    static Card CardAt(object sender) => (Card)((FrameworkElement)sender).DataContext;

    void Rows_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || Rows.SelectedItem is not Row row || row.Id == _picked) return;
        _chosen = row.Id;
        Refresh();
    }

    void Row_Click(object sender, MouseButtonEventArgs e) => Toggle((Row)((FrameworkElement)sender).DataContext);

    void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || e.OriginalSource is not ListBoxItem { DataContext: Row row }) return;
        Toggle(row);
        e.Handled = true;
    }

    /// <summary>Com a ficha embaixo, abre e fecha a do jogo; ao lado, ela já mostra o escolhido.</summary>
    void Toggle(Row row)
    {
        _chosen = row.Id;
        if (!row.Opens) return;
        _opened = _opened == row.Id ? 0 : row.Id;
        Refresh();
        if (_opened == row.Id) Bring(row);
    }

    void Bring(Row row)
    {
        UpdateLayout();
        Rows.ScrollIntoView(row);
    }

    /// <summary>Um jogo qualquer entre os que estão na lista, sem repetir o que já está escolhido.</summary>
    void Surprise_Click(object sender, RoutedEventArgs e)
    {
        var others = _rows.Where(r => r.Id != _picked || _rows.Count == 1).ToList();
        if (others.Count == 0) return;
        var row = others[Draw(others.Count)];
        _chosen = _opened = row.Id;
        Refresh();
        Bring(row);
    }

    async void Track_Click(object sender, RoutedEventArgs e) => await _model.TrackAsync(CardAt(sender).Id);
    void Site_Click(object sender, RoutedEventArgs e) => OpenSite($"{ApiClient.SiteUrl}/game/{CardAt(sender).Id}");

    // ---------- opções ----------

    void ShowOptions()
    {
        SizeOption.Show(Options.Zoom, _fits);
        var (have, total) = _want.Known;
        var about = total == 0 ? "" : have < total ? Lang.T("wantPartial", have, total) : _want.Oldest is { } oldest ? Lang.T("wantSaved", total, oldest.ToLocalTime()) : "";
        var state = $"{Lang.Current} {string.Join(",", Options.Columns.Order())} {Options.Card} {Options.Hacks} {Options.Subsets} {Options.Empty} {Options.Auto} {Options.Hashes} {_hidden} {about}";
        if (state == _options) return; // não refaz à toa: a pessoa pode estar com o mouse numa delas
        _options = state;
        var (focus, at) = ((Keyboard.FocusedElement as FrameworkElement)?.Name, OptionsScroll.VerticalOffset);
        OptionList.Children.Clear();
        void Add(string text, string? help, bool on, Action<bool> set) => OptionList.Children.Add(OptionLine.Switch(text, help, on, v => { set(v); _want.Save(); }));
        void Head(string text, string? help = null)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 22, 0, 6), Children = { new TextBlock { Style = (Style)FindResource("Head"), FontSize = 16, Text = Lang.T(text) } } };
            if (help != null) line.Children.Add(new HelpTip { Text = Lang.T(help) });
            OptionList.Children.Add(line);
        }
        void Say(string text) => OptionList.Children.Add(new TextBlock { Style = (Style)FindResource("Small"), Text = text, Margin = new(0, 10, 0, 0) });

        foreach (var column in WantOrder.All.Where(Widths.ContainsKey))
            Add("want_" + column, Lang.Has("wantHelp_" + column) ? "wantHelp_" + column : null, Options.Columns.Contains(column), on => { if (on) Options.Columns.Add(column); else Options.Columns.Remove(column); });
        if (_hidden != "") Say(Lang.T("wantHidden", _hidden));
        Head("wantGames");
        Add("wantHacks", null, Options.Hacks, v => Options.Hacks = v);
        Add("wantSubsets", "wantSubsetsHelp", Options.Subsets, v => Options.Subsets = v);
        Add("wantWithoutSet", null, Options.Empty, v => Options.Empty = v);
        Head("wantCardHead");
        Add("wantCard", "wantCardHelp", Options.Card, v => Options.Card = v);
        Add("hashes", "hashesCost", Options.Hashes, v => Options.Hashes = v);
        Head("wantFetch", "wantFetchHelp");
        var choices = new UniformGrid { Rows = 1, Margin = new(0, 0, -6, 0) };
        foreach (var auto in new[] { true, false })
        {
            var choice = new RadioButton { Name = auto ? "Fetch_auto" : "Fetch_ask", GroupName = "WantFetch", Style = (Style)FindResource("Choice"), Content = Lang.T(auto ? "wantAuto" : "wantAsk"), IsChecked = Options.Auto == auto };
            choice.Click += (_, _) => { Options.Auto = auto; if (!auto) _want.Stop(); _want.Save(); };
            choices.Children.Add(choice);
        }
        OptionList.Children.Add(choices);
        if (about != "") Say(about);
        UpdateLayout();
        OptionsScroll.ScrollToVerticalOffset(at);
        if (!string.IsNullOrEmpty(focus)) (FindIn(OptionList, focus) as FrameworkElement)?.Focus();
    }

    static object? FindIn(DependencyObject root, string name) => LogicalTreeHelper.FindLogicalNode(root, name);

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
        else if (_want.Find != "") _want.Find = "";
        else if (_opened != 0 && Side.Visibility != Visibility.Visible) { _opened = 0; Refresh(); }
        else return false;
        return true;
    }
}
