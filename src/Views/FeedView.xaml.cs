using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// O Mural: as conquistas de quem a pessoa segue, da mais nova para a mais antiga, por dia e por pessoa. Com lugar, as pessoas ficam ao lado; numa janela
/// estreita, um botão as mostra no lugar do mural.
/// </summary>
public partial class FeedView : UserControl
{
    const double DrawerWidth = 380, PeopleWidth = 290, Gap = 14;
    static readonly Size Least = new(480, 345); // o que esta aba precisa em 100%: a menor janela que ela aceita, sem a barra e o rodapé

    public abstract class Row(string key) : Observable
    {
        public string Key => key;
        public virtual bool CanOpen => false;
        public virtual string Spoken => "";
    }

    public sealed class DayRow(string key) : Row(key)
    {
        string _text = "";
        public string Text { get => _text; set => Set(ref _text, value); }
        public override string Spoken => Text;
    }

    public sealed class PersonRow(string key, string name, bool me, LazyImage picture) : Row(key)
    {
        public string Name => name;
        public bool IsMe => me;
        public LazyImage Picture => picture;
        public override string Spoken => name;
    }

    /// <summary>Uma conquista. O mesmo objeto enquanto ela estiver no mural: só o que muda é redesenhado.</summary>
    public sealed class UnlockRow(FeedUnlock unlock, LazyImage badge, LazyImage game) : Row(unlock.Key)
    {
        public FeedUnlock Unlock => unlock;
        public string Title => unlock.Title;
        public bool Hardcore => unlock.Hardcore;
        public LazyImage Badge => badge;
        public LazyImage GamePicture => game;
        public string Game { get; } = About(new(unlock.GameId, unlock.Game, "", unlock.Console, 0, 0));
        public string Description { get; private set; } = "";
        public string Points { get; private set; } = "";
        public string Time { get; private set; } = "";
        public bool Last { get; private set; }
        public bool IsOpen { get; private set; }
        public bool IsCurrent { get; private set; }
        public override bool CanOpen => true;
        public override string Spoken => _spoken;
        string _spoken = "";

        /// <summary>O jogo, as marcas do título e o console, como em Quero jogar.</summary>
        static string About(WantedGame game) => string.Join(" · ", ((string[])[game.Name, .. game.Tags, game.ShortConsole]).Where(t => t != ""));

        public void Update(string who, bool text, bool last, bool open, bool current)
        {
            var points = unlock.Points == 1 ? Lang.T("feedPoint") : Lang.T("points", unlock.Points);
            var time = unlock.At.ToLocalTime().ToString("t", Lang.Culture);
            var now = (text ? unlock.Description : "", points, time, last, open, current, Lang.T("feedSpoken", who, unlock.Title, unlock.Game, time));
            if (now == (Description, Points, Time, Last, IsOpen, IsCurrent, _spoken)) return;
            (Description, Points, Time, Last, IsOpen, IsCurrent, _spoken) = now;
            Raise("");
        }
    }

    public sealed class EndRow() : Row("end")
    {
        string _text = "", _button = "";
        public string Text { get => _text; set => Set(ref _text, value); }
        public string Button { get => _button; set => Set(ref _button, value); }
    }

    public sealed record PersonLine(FeedPerson Person, string Count, bool IsShown, LazyImage Picture)
    {
        public string Name => Person.Name;
        public bool IsMe => Person.IsMe;
    }

    FeedViewModel _feed = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    readonly Dictionary<string, Row> _known = [];
    readonly EndRow _end = new();
    ObservableCollection<Row> _rows = [];
    DispatcherOperation? _refit;
    bool _people; // numa janela estreita, as pessoas estão no lugar do mural
    int _fits; // até quantos por cento cabem na janela
    string _opened = "", _options = "";

    FeedOptions Options => _feed.Options;
    public Action? OptionsClosed { get; set; }
    /// <summary>Os testes trocam: abrir o navegador apareceria na tela da pessoa.</summary>
    internal Action<string> OpenSite = address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    public FeedView() => InitializeComponent();

    internal void Attach(FeedViewModel feed, MainViewModel model)
    {
        (_feed, _model) = (feed, model);
        Rows.ItemsSource = _rows;
        feed.Changed += Refresh;
        Theme.Changed += Refit;
        feed.Progressed += ShowState;
        model.Refreshed += Refresh; // o jogo na tela ou o idioma mudou
        IsVisibleChanged += (_, _) => { if (IsVisible) Refit(); else { Drawer.Visibility = Visibility.Collapsed; _people = false; } };
        SizeChanged += Room_SizeChanged;
        SizeOption.Least = FeedOptions.LeastZoom;
        SizeOption.Picked += percent => { Options.Zoom = percent; _feed.Save(); Refit(); };
    }

    internal void Detach()
    {
        _feed.Changed -= Refresh;
        Theme.Changed -= Refit;
        _feed.Progressed -= ShowState;
        _model.Refreshed -= Refresh;
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    ScrollViewer? Scroll => Rows.Template?.FindName("Scroll", Rows) as ScrollViewer;

    void Room_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    /// <summary>As medidas novas só valem depois desta passada.</summary>
    void Refit()
    {
        if (_feed == null || _refit?.Status is DispatcherOperationStatus.Pending) return;
        _refit = Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Loaded);
    }

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _feed == null || ActualWidth < 1) return; // ao abrir, atualiza tudo
        Arrange();
        ShowPeople();
        ShowRows();
        ShowState();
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
        var width = free / zoom;
        Page.Margin = width < 800 ? new(16, 14, 16, 14) : new(20, 16, 20, 16);
        var beside = width - Page.Margin.Left * 2 >= 820;
        if (beside) _people = false;
        PeopleButton.Visibility = Show(!beside);
        PeopleArea.Visibility = Show(beside || _people);
        Wall.Visibility = Show(beside || !_people);
        DockPanel.SetDock(PeopleArea, beside ? Dock.Right : Dock.Top);
        (PeopleArea.Width, PeopleArea.Margin) = beside ? (PeopleWidth, new(Gap, 0, 0, 0)) : (double.NaN, new Thickness());
        // sozinha na página, vai até embaixo
        PeopleArea.Height = _people ? Math.Max(120, ActualHeight / zoom - Page.Margin.Top * 2 - PeopleButton.Height - PeopleButton.Margin.Bottom) : double.NaN;
    }

    void ShowPeople()
    {
        var (all, shown) = (_feed.People, _feed.Shown);
        var words = shown.Count == all.Count ? Lang.T("feedAll") : shown.Count == 0 ? Lang.T("feedNobody") : shown.Count == 1 ? shown[0].Name : Lang.T("feedSome", shown.Count, all.Count);
        PeopleText.Text = _people ? Lang.T("feedBack") : Lang.T("feedPeopleAre", words);
        PeopleCount.Text = shown.Count == all.Count ? all.Count.ToString("N0", Lang.Culture) : Lang.T("feedSome", shown.Count, all.Count);
        (ShowAll.IsEnabled, HideAll.IsEnabled) = (shown.Count < all.Count, shown.Count > 0);
        if (!PeopleArea.IsVisible && PeopleArea.Visibility != Visibility.Visible) return;
        var lines = all.Select(p => new PersonLine(p, _feed.IsHidden(p) || _feed.Following == null ? "" : _feed.CountOf(p) is var n && n == 1 ? Lang.T("feedOne") : Lang.T("feedMany", n), !_feed.IsHidden(p), _feed.Picture(PictureOf(p)))).ToList();
        if (PeopleList.ItemsSource is not List<PersonLine> before || !before.SequenceEqual(lines)) PeopleList.ItemsSource = lines;
    }

    static string PictureOf(FeedPerson person) => $"/UserPic/{person.Name}.png";

    void ShowRows()
    {
        var target = new List<Row>(_feed.Lines.Count + 1);
        foreach (var line in _feed.Lines)
        {
            var person = _feed.Find(line.Person);
            if (!_known.TryGetValue(line.Key, out var row))
                _known[line.Key] = row = line switch
                {
                    { IsDay: true } => new DayRow(line.Key),
                    { Unlock: { } one } => new UnlockRow(one, _feed.Picture($"/Badge/{one.Badge}.png"), _feed.Picture(one.GameIcon)),
                    _ => new PersonRow(line.Key, person?.Name ?? "", person?.IsMe == true, _feed.Picture(person == null ? "" : PictureOf(person))),
                };
            if (row is DayRow day) day.Text = Day(line.At);
            if (row is UnlockRow unlock) unlock.Update(person?.Name ?? "", Options.Text, line.Last, _opened == line.Key, unlock.Unlock.GameId == _feed.CurrentGame);
            target.Add(row);
        }
        if (target.Count > 0) target.Add(_end);
        var top = Scroll is null or { VerticalOffset: < 1 };
        if (!_rows.SequenceEqual(target))
        {
            var (anchor, at) = top ? (null, 0) : FirstSeen(target);
            Put(target);
            UpdateLayout();
            // quem está no alto quer ver o que chegou; quem desceu continua no mesmo lugar
            if (top) Scroll?.ScrollToTop(); else if (anchor != null) Hold(anchor, at);
        }
        if (_known.Count > 2 * target.Count + 500) foreach (var gone in _known.Keys.Except(target.Select(r => r.Key)).ToList()) _known.Remove(gone);
    }

    double? PlaceOf(Row row) => Rows.ItemContainerGenerator.ContainerFromItem(row) is ListBoxItem { IsVisible: true } box && Rows.IsAncestorOf(box) ? box.TransformToAncestor(Rows).Transform(new()).Y : null;

    /// <summary>A primeira linha à vista que vai continuar na lista, e onde ela está.</summary>
    (Row? Row, double At) FirstSeen(List<Row> target)
    {
        var keep = target.ToHashSet();
        return _rows.Where(keep.Contains).Select(r => (Row: (Row?)r, At: PlaceOf(r))).Where(r => r.At >= 0).Select(r => (r.Row, r.At!.Value)).FirstOrDefault();
    }

    /// <summary>Volta a linha para onde ela estava: a lista calcula a altura das que não aparecem, e erra um pouco.</summary>
    void Hold(Row row, double at)
    {
        if (PlaceOf(row) == null) { Rows.ScrollIntoView(row); UpdateLayout(); }
        for (var i = 0; i < 3 && PlaceOf(row) is { } now && Math.Abs(now - at) >= 1 && Scroll is { } scroll; i++)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + now - at);
            UpdateLayout();
        }
    }

    /// <summary>Muda só o que mudou, para não perder o lugar da rolagem. As que ficam nunca trocam de ordem.</summary>
    void Put(List<Row> target)
    {
        var keep = target.ToHashSet();
        if (_rows.Count == 0 || target.Count - _rows.Count(keep.Contains) > 400) { Rows.ItemsSource = _rows = new(target); return; }
        for (var i = _rows.Count - 1; i >= 0; i--) if (!keep.Contains(_rows[i])) _rows.RemoveAt(i);
        for (var i = 0; i < target.Count; i++) if (i >= _rows.Count || _rows[i] != target[i]) _rows.Insert(i, target[i]);
    }

    /// <summary>"Hoje", "Ontem" ou a data, com o ano se for outro.</summary>
    string Day(DateTime day)
    {
        var today = _feed.Now.ToLocalTime().Date;
        return day == today ? Lang.T("feedToday") : day == today.AddDays(-1) ? Lang.T("feedYesterday") : Lang.T(day.Year == today.Year ? "feedDay" : "feedDayYear", day);
    }

    /// <summary>O andamento, os erros e o que dizer quando não há nada na lista.</summary>
    void ShowState()
    {
        if (!IsVisible || ActualWidth < 1) return;
        var (rows, wait) = (_feed.Lines.Count > 0, (int)Math.Ceiling(_feed.Wait.TotalSeconds));
        var limited = wait > 0 ? Lang.T("wantLimited", wait) : "";

        // uma pessoa só é tão rápida que o aviso piscaria
        var (title, text) = _people ? ("", "")
            : _feed is { IsRunning: true, IsOlder: false } && (_feed.Total > 2 || wait > 0) ? (Lang.T("feedFetching", _feed.Done, _feed.Total), limited)
            : _feed.IsRunning ? ("", "")
            : _feed.Error is { } list && _feed.Following != null ? (Lang.T("feedFailed"), list.Message)
            : _feed.Stopped is { } stopped && (!_feed.IsOlder || !rows) && rows ? (Lang.T("feedFailed"), stopped.Message)
            : _feed.Skipped is { Count: > 0 } skipped && !_feed.IsOlder ? (Lang.T("feedSkipped"), string.Join(", ", skipped.Take(5)) + (skipped.Count > 5 ? "..." : ""))
            : ("", "");
        var running = _feed.IsRunning;
        (Strip.Visibility, StripTitle.Text, StripText.Text, StripText.Visibility, StripGo.Visibility, StripBar.Visibility) = (Show(title != ""), title, text, Show(text != ""), Show(!running), Show(running));
        (StripDone.Width, StripRest.Width) = (new(_feed.Done, GridUnitType.Star), new(Math.Max(0, _feed.Total - _feed.Done), GridUnitType.Star));

        // o fim da lista
        var failed = _feed is { IsRunning: false, IsOlder: true, Stopped: not null };
        (_end.Text, _end.Button) = _feed is { IsRunning: true, IsOlder: true } ? (limited != "" ? limited : Lang.T("feedFetchingOlder", _feed.Done, _feed.Total), "")
            : _feed.IsRunning ? ("", "")
            : _feed.IsOver ? (Lang.T("feedEnd"), "")
            : failed ? (Lang.T("feedOlderFailed") + " " + _feed.Stopped!.Message, Lang.T("retry")) : ("", Lang.T("feedOlder"));

        Since.Text = _feed.Following == null || _feed.Since is not { } since ? "" : string.Join(" · ", new[] { Lang.T("feedSince", since.ToLocalTime()),
            _feed.UpdatedAt is { } at ? Lang.T("feedUpdated", at.ToLocalTime().ToString("t", Lang.Culture)) : "" }.Where(t => t != ""));
        Header.Visibility = Show(Since.Text != "");
        Update.Show(_feed.IsRefreshing);

        var (heading, about, button) = _feed switch
        {
            { Following: null, Error: { } error } => (error.Message, "", "retry"),
            { Following: null } => (Lang.T("loadingProfile"), "", ""),
            _ when rows => ("", "", ""),
            { Shown.Count: 0 } => (Lang.T("feedNobodyTitle"), Lang.T("feedNobodyText"), "feedShowAll"),
            { IsRunning: true } => (Lang.T("loadingProfile"), limited != "" ? limited : _feed.IsOlder ? Lang.T("feedFetchingOlder", _feed.Done, _feed.Total) : "", ""),
            { Stopped: { } error } => (error.Message, "", "retry"),
            { Following.Count: 0 } => (Lang.T("feedAlone"), Lang.T("feedAloneText"), "wantOpenSite"),
            _ => (Lang.T("feedEmpty"), "", _feed.IsOver ? "" : "feedOlder"),
        };
        MessageArea.Visibility = Show(heading != "");
        Rows.Visibility = Show(heading == "");
        (MessageTitle.Text, MessageText.Text, MessageText.Visibility, MessageButton.Visibility, MessageButton.Tag) = (heading, about, Show(about != ""), Show(button != ""), button);
        MessageButton.Content = button != "" ? Lang.T(button) : null;
        if (heading != "") ToTop.Visibility = Visibility.Hidden;
    }

    void Message_Click(object sender, RoutedEventArgs e)
    {
        switch (MessageButton.Tag)
        {
            case "retry": _feed.Retry(); break;
            case "feedShowAll": _feed.Show(_feed.People, true); break;
            case "feedOlder": _feed.LoadOlder(); break;
            case "wantOpenSite": OpenSite(ApiClient.SiteUrl); break;
        }
    }

    // ---------- rolar ----------

    void Rows_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_feed == null) return;
        ToTop.Visibility = e.VerticalOffset > 700 ? Visibility.Visible : Visibility.Hidden;
        // chegou perto do fim descendo: a lista que encolheu por um filtro não conta
        if (e.VerticalChange > 0 && e.VerticalOffset + e.ViewportHeight > e.ExtentHeight - 300
            && _feed is { IsRunning: false, IsLoading: false, IsOver: false, Stopped: null, Error: null }) _feed.LoadOlder();
    }

    void Update_Click(object sender, RoutedEventArgs e) => _ = _feed.RefreshAsync();
    void ToTop_Click(object sender, RoutedEventArgs e) => Scroll?.ScrollToTop();

    /// <summary>Mais antigas, ou de novo o que falhou.</summary>
    void More_Click(object sender, RoutedEventArgs e)
    {
        if (sender != StripGo && _feed.Stopped == null) _feed.LoadOlder(); else _feed.Retry();
    }

    // ---------- pessoas ----------

    void People_Click(object sender, RoutedEventArgs e)
    {
        _people = !_people;
        Refresh();
    }

    void Person_Click(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        _feed.Show([((PersonLine)box.DataContext).Person], box.IsChecked == true);
    }

    void ShowAll_Click(object sender, RoutedEventArgs e) => _feed.Show(_feed.People, true);
    void HideAll_Click(object sender, RoutedEventArgs e) => _feed.Show(_feed.People, false);

    // ---------- uma conquista ----------

    static UnlockRow RowAt(object sender) => (UnlockRow)((FrameworkElement)sender).DataContext;

    void Row_Click(object sender, MouseButtonEventArgs e) => Toggle(RowAt(sender));

    void Rows_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || e.OriginalSource is not ListBoxItem { DataContext: UnlockRow row }) return;
        Toggle(row);
        e.Handled = true;
    }

    /// <summary>Abre embaixo dela o que dá para fazer.</summary>
    void Toggle(UnlockRow row)
    {
        _opened = _opened == row.Key ? "" : row.Key;
        ShowRows();
        if (_opened == "") return;
        UpdateLayout();
        Rows.ScrollIntoView(row);
    }

    async void Track_Click(object sender, RoutedEventArgs e) => await _model.TrackAsync(RowAt(sender).Unlock.GameId);
    void Site_Click(object sender, RoutedEventArgs e) => OpenSite($"{ApiClient.SiteUrl}/achievement/{RowAt(sender).Unlock.Id}");

    // ---------- opções ----------

    void ShowOptions()
    {
        SizeOption.Show(Options.Zoom, _fits);
        var state = $"{Lang.Current} {Options.Text} {Options.Softcore} {Options.Auto}";
        if (state == _options) return; // não refaz à toa: a pessoa pode estar com o mouse numa delas
        _options = state;
        var focus = (Keyboard.FocusedElement as FrameworkElement)?.Name;
        OptionList.Children.Clear();
        void Add(string text, string? help, bool on, Action<bool> set) => OptionList.Children.Add(OptionLine.Switch(text, help, on, v => { set(v); _feed.Save(); }));
        Add("feedText", null, Options.Text, v => Options.Text = v);
        Add("feedSoftcore", null, Options.Softcore, v => Options.Softcore = v);
        Add("feedAuto", "feedAutoHelp", Options.Auto, v => Options.Auto = v);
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
        else if (_people) { _people = false; Refresh(); }
        else if (_opened != "") { _opened = ""; Refresh(); }
        else return false;
        return true;
    }
}
