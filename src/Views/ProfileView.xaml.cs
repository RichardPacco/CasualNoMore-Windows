using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// O perfil, no meio da janela, entre a barra e o rodapé de sempre. A parte principal é "Perto de terminar": o que jogar agora.
/// Numa janela larga, tudo cabe sem rolar e o que sobra vira mais linhas; numa estreita, uma coluna só, que rola.
/// </summary>
public partial class ProfileView : UserControl
{
    const double Gap = 14, GameHeight = 58, LatestHeight = 54, IconWidth = 76, SideWidth = 420, CardEdges = 26 + 36, Narrow = 1000;
    const int NarrowRows = 5;

    /// <summary>Um jogo na lista ou na estante.</summary>
    public sealed record GameRow(int Id, string Title, string Console, string Left, string Count, GridLength Done, GridLength Rest, LazyImage Picture, bool IsCurrent, string Tip)
    {
        public string FollowName => $"{Lang.T("track")}: {Title}";
    }
    public sealed record LatestRow(string Title, string About, string Points, LazyImage Picture);

    ProfileViewModel _profile = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    Settings _settings = null!;
    DispatcherOperation? _refit;
    bool _everyMastered;

    ProfileOptions Options => _settings.Data.Profile;
    public Action? ChooseRequested { get; set; }
    /// <summary>A pessoa vai digitar: a janela precisa do teclado, que durante o jogo fica com o emulador.</summary>
    public Action? KeyboardRequested { get; set; }
    public Action? OptionsClosed { get; set; }
    public Action? RefreshRequested { get; set; }

    public ProfileView() => InitializeComponent();

    internal void Attach(ProfileViewModel profile, MainViewModel model, Settings settings)
    {
        (_profile, _model, _settings) = (profile, model, settings);
        profile.Changed += Refresh;
        Theme.Changed += Refit;
        Map.DayChanged += day => DayText.Text = day != "" ? day : Lang.T("hoverDay");
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { Scroll.ScrollToTop(); _everyMastered = false; Refresh(); }
            else { CloseSwitch(); Drawer.Visibility = Visibility.Collapsed; }
        };
        PreviewMouseDown += (_, e) => { if (IsTyping && !SwitchArea.IsMouseOver && !SwitchOpen.IsMouseOver) CloseSwitch(); };
    }

    internal void Detach()
    {
        _profile.Changed -= Refresh;
        Theme.Changed -= Refit;
    }

    /// <summary>Quantos jogos numa situação.</summary>
    public sealed record Tally(Standing Standing, string Name, string Count);

    /// <summary>No tema do site, as bordas e a linha embaixo de cada título ocupam um pouco da altura.</summary>
    static double Lines => Skin.Now.IsSite ? 9 : 0;

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    bool IsNarrow => ActualWidth < Narrow;

    void Room_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    /// <summary>As medidas novas só valem depois desta passada.</summary>
    void Refit()
    {
        if (_profile == null || _refit?.Status is DispatcherOperationStatus.Pending) return;
        _refit = Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Loaded);
    }

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _profile == null || Scroll.ActualHeight < 1) return; // ao abrir, atualiza tudo
        var user = _profile.User;
        (Motto.Text, Motto.Visibility) = (user?.Motto ?? "", Show(user is { Motto: not "" }));
        (Since.Text, Since.Visibility) = (user?.Since is { } since ? Lang.T("memberSince", since.ToLocalTime()) : "", Show(user?.Since != null));
        ShowUpdate();
        ShowNumbers();
        Arrange();
        var empty = _profile.Games is { Count: 0 };
        (Body.Visibility, NoGames.Visibility) = (Show(!empty), Show(empty));
        ShowSwitch();
        Page.MinHeight = Math.Max(0, Scroll.ViewportHeight - Page.Margin.Top - Page.Margin.Bottom);
        ShowShelf();
        ShowActivity();
        UpdateLayout();
        // o que sobra da altura vira mais linhas; numa coluna só, um tanto fixo, e a página rola
        var room = Page.MinHeight - Identity.ActualHeight - Gap - CardEdges - Lines;
        int Rows(double height, Border other, int least) => IsNarrow ? NarrowRows : Math.Max(least, (int)((room - (other.IsVisible ? other.ActualHeight + Gap : 0)) / height));
        ShowNear(Rows(GameHeight, ShelfArea, Drawer.IsVisible ? 2 : 3));
        ShowLatest(Rows(LatestHeight, ActivityArea, Drawer.IsVisible ? 1 : 2));
        if (Drawer.IsVisible) ShowOptions();
    }

    /// <summary>De quando são os dados, ou por que não deu para atualizar.</summary>
    void ShowUpdate()
    {
        Update.Show(_profile.IsLoading);
        var stale = _profile.Stale;
        UpdateNote.Text = stale != null ? Lang.T("refreshFailed", stale.Message) : !_profile.IsLoading && _profile.UpdatedAt is { } at ? Lang.T("refreshedAt", at.ToLocalTime().ToString("t", Lang.Culture)) : "";
        UpdateNote.SetResourceReference(TextBlock.ForegroundProperty, stale != null ? "Gold" : "Dim");
    }

    void Update_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();

    void ShowNumbers()
    {
        Numbers.Children.Clear();
        Numbers.Visibility = Show(Options.Numbers);
        if (_profile.User is not { } user) return;
        void Add(string value, string unit, string? icon = null, string? help = null, bool gold = false)
        {
            var number = new StackPanel { Orientation = Orientation.Horizontal };
            if (icon != null)
            {
                var glyph = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = (Geometry)FindResource(icon), Width = 19, Height = 17, Margin = new(0, 0, 8, 0) };
                glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, gold ? "Trophy" : "Soft");
                number.Children.Add(glyph);
            }
            var figure = new TextBlock { Text = value, FontSize = 26 };
            figure.SetResourceReference(TextBlock.FontFamilyProperty, "Display");
            figure.SetResourceReference(TextBlock.FontWeightProperty, "HeadWeight");
            figure.SetResourceReference(TextBlock.ForegroundProperty, "FigureInk");
            number.Children.Add(figure);
            var words = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 2, 0, 0) };
            var name = new TextBlock { Text = unit, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            name.SetResourceReference(TextBlock.ForegroundProperty, "Soft");
            words.Children.Add(name);
            if (help != null) words.Children.Add(new HelpTip { Text = Lang.T(help) });
            Numbers.Children.Add(new StackPanel { Children = { number, words }, Margin = new(0, 0, IsNarrow ? 26 : 32, 0) });
        }
        Add(user.Points.ToString("N0", Lang.Culture), Lang.T(user.Points == 1 ? "unitPoint" : "unitPoints"));
        if (user.Rank > 0) Add(Lang.T("rank", user.Rank), Lang.T("rankOf", user.Ranked));
        if (_profile.Games == null || !Options.Near && !Options.Mastered) return; // vêm da lista de jogos: sem ela, não se inventa um zero
        var mastered = _profile.Mastered.Count();
        Add(mastered.ToString("N0", Lang.Culture), Lang.T(mastered == 1 ? "unitMasteredOne" : "unitMastered"), "CrownIcon", gold: true);
        Add(_profile.BeatenCount.ToString("N0", Lang.Culture), Lang.T(_profile.BeatenCount == 1 ? "unitBeatenOne" : "unitBeaten"), "FlagIcon", "beatenHelp");
    }

    /// <summary>Uma ou duas colunas, e o que está ligado divide o espaço.</summary>
    void Arrange()
    {
        var narrow = IsNarrow;
        static GridLength Star() => new(1, GridUnitType.Star);
        (NearArea.Visibility, ShelfArea.Visibility, ActivityArea.Visibility, LatestArea.Visibility) = (Show(Options.Near), Show(Options.Mastered), Show(Options.Activity), Show(Options.Latest));
        var (left, right) = (Options.Near || Options.Mastered, Options.Activity || Options.Latest);
        (LeftSide.Visibility, RightSide.Visibility) = (Show(left), Show(right));
        Grid.SetColumn(RightSide, narrow ? 0 : 1);
        Grid.SetRow(RightSide, narrow ? 1 : 0);
        LeftColumn.Width = narrow || left ? Star() : new(0);
        RightColumn.Width = narrow ? new(0) : left ? GridLength.Auto : Star();
        RightSide.Width = narrow || !left ? double.NaN : Drawer.IsVisible ? 380 : SideWidth;
        RightSide.Margin = !left ? new(0) : narrow ? new(0, Gap, 0, 0) : new(Gap, 0, 0, 0);
        FirstRow.Height = narrow ? GridLength.Auto : Star();
        // sem a lista ao lado, a estante e a atividade não esticam: ficam no alto
        NearRow.Height = narrow || !Options.Near ? GridLength.Auto : Star();
        ShelfRow.Height = GridLength.Auto;
        LatestLine.Height = narrow || !Options.Latest ? GridLength.Auto : Star();
        ShelfArea.Margin = new(0, Options.Near ? Gap : 0, 0, 0);
        LatestArea.Margin = new(0, Options.Activity ? Gap : 0, 0, 0);

        // quem é: numa janela estreita, os números descem para uma linha própria
        var low = ActualWidth < 1120 || Drawer.IsVisible && ActualWidth < 1500;
        Grid.SetRow(Numbers, low ? 1 : 0);
        Grid.SetColumn(Numbers, low ? 0 : 1);
        Grid.SetColumnSpan(Numbers, low ? 3 : 1);
        Numbers.Margin = new(0, low ? 14 : 0, 0, 0);
        var picture = narrow ? 66 : 84;
        (Avatar.Width, Avatar.Height, Avatar.CornerRadius, AvatarPicture.CornerRadius) = (picture, picture, new(Skin.Now.IsSite ? 2 : picture / 2), new(Skin.Now.IsSite ? 2 : picture / 2));
        Page.Margin = narrow ? new(16, 14, 16, 14) : new(20, 16, 20, 16);
        // as opções: ao lado ou, sem lugar para as duas coisas, por cima
        Grid.SetColumn(Drawer, narrow ? 0 : 1);
        Drawer.Width = Math.Min(380, ActualWidth);
    }

    void Say(TextBlock note, Button retry, bool ready, ApiException? error, bool any, string none)
    {
        note.Text = error != null && !ready ? error.Message : !ready ? Lang.T("loadingProfile") : any ? "" : Lang.T(none);
        retry.Visibility = Show(error != null && !ready && !_profile.IsLoading);
    }

    GameRow Row(GameProgress g)
    {
        var date = g.AwardAt ?? g.Last;
        return new(g.Id, g.Title, g.Console, g.Left == 1 ? Lang.T("leftOne") : Lang.T("left", g.Left), $"{g.Earned}/{g.Total}", new(g.Earned, GridUnitType.Star), new(Math.Max(0, g.Left), GridUnitType.Star),
            _profile.Picture(g.Icon), g.Id == _profile.CurrentGame, $"{g.Title}\n{g.Console}" + (date is { } at ? "\n" + Lang.T("masteredOn", at.ToLocalTime()) : ""));
    }

    void ShowNear(int rows)
    {
        var near = _profile.Near.Take(rows).Select(Row).ToList();
        Say(NearNote, NearRetry, _profile.Games != null, _profile.GamesError, near.Count > 0, "noNear");
        Near.ItemsSource = near;
    }

    void ShowShelf()
    {
        var mastered = _profile.Mastered.ToList();
        Say(ShelfNote, ShelfRetry, _profile.Games != null, _profile.GamesError, mastered.Count > 0, "noMastered");
        ShelfRetry.Visibility = Show(ShelfRetry.Visibility == Visibility.Visible && !Options.Near); // uma vez só: é a mesma consulta
        var width = (IsNarrow || !RightSide.IsVisible ? Body.ActualWidth : Body.ActualWidth - RightSide.Width - Gap) - 36;
        var fits = Math.Max(1, (int)((width + 12) / IconWidth));
        ShelfCount.Text = _profile.Games == null ? "" : mastered.Count.ToString("N0", Lang.Culture);
        Standings.Content = !Skin.Now.IsSite || _profile.Games is not { } games ? null : new[] { (Standing.Playing, "colPlaying"), (Standing.Beaten, "colBeaten"), (Standing.Mastered, "masteredGames") }
            .Select(s => new Tally(s.Item1, Lang.T(s.Item2), games.Count(g => Collected.Counts(g) && new Collected(g).Standing == s.Item1).ToString("N0", Lang.Culture))).ToList();
        ShelfAll.Visibility = Show(mastered.Count > fits);
        ShelfAll.Content = Lang.T(_everyMastered ? "showLess" : "showAll");
        Shelf.ItemsSource = mastered.Take(_everyMastered ? int.MaxValue : fits).Select(Row).ToList();
    }

    void ShowActivity()
    {
        ActivityWeeks.Text = Lang.T("weeks", ProfileViewModel.Weeks);
        Say(ActivityNote, ActivityRetry, _profile.Earned != null, _profile.EarnedError, true, "noRecent");
        ActivityRoom.Visibility = Show(_profile.Earned != null);
        if (_profile.Earned == null) return;
        Map.Show(_profile.FirstDay, _profile.Days);
        if (!Map.IsMouseOver) DayText.Text = Lang.T("hoverDay");
        Legend.Children.Clear();
        TextBlock Word(string key) { var word = new TextBlock { Text = Lang.T(key), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; word.SetResourceReference(TextBlock.ForegroundProperty, "Dim"); return word; }
        Legend.Children.Add(Word("less"));
        foreach (var tone in Map.Tones) Legend.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new(3), Background = tone, Margin = new(4, 0, 0, 0) });
        var more = Word("more");
        more.Margin = new(4, 0, 0, 0);
        Legend.Children.Add(more);
    }

    void ShowLatest(int rows)
    {
        var latest = (_profile.Earned ?? []).Take(rows).Select(u => new LatestRow(u.Title, $"{u.Game}, {Ago(u.At)}", "+" + u.Points, _profile.Picture($"/Badge/{u.Badge}.png"))).ToList();
        Say(LatestNote, LatestRetry, _profile.Earned != null, _profile.EarnedError, latest.Count > 0, "noRecent");
        LatestRetry.Visibility = Show(LatestRetry.Visibility == Visibility.Visible && !Options.Activity);
        Latest.ItemsSource = latest;
    }

    string Ago(DateTime at)
    {
        var (gone, day, today) = (_profile.Now - at, DateOnly.FromDateTime(at.ToLocalTime()), DateOnly.FromDateTime(_profile.Now.ToLocalTime()));
        return gone < TimeSpan.FromMinutes(1) ? Lang.T("agoNow") : gone < TimeSpan.FromHours(1) ? Lang.T("agoMinutes", (int)gone.TotalMinutes)
            : day == today ? Lang.T("agoHours", (int)gone.TotalHours) : day == today.AddDays(-1) ? Lang.T("yesterday") : Lang.T("shortDate", at.ToLocalTime());
    }

    // ---------- botões ----------

    async void Follow_Click(object sender, RoutedEventArgs e) => await _model.TrackAsync(((GameRow)((FrameworkElement)sender).DataContext).Id);
    async void Retry_Click(object sender, RoutedEventArgs e) => await _profile.LoadAsync();
    void Choose_Click(object sender, RoutedEventArgs e) => ChooseRequested?.Invoke();
    void ShelfAll_Click(object sender, RoutedEventArgs e) { _everyMastered = !_everyMastered; Refresh(); }

    /// <summary>Os testes trocam: abrir o navegador apareceria na tela da pessoa.</summary>
    internal Action<string> OpenSite = address => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
    void Site_Click(object sender, RoutedEventArgs e) => OpenSite($"{ApiClient.SiteUrl}/user/{Uri.EscapeDataString(_model.UserName)}");

    // ---------- trocar usuário ----------

    internal bool IsTyping => SwitchArea.IsVisible;

    void SwitchOpen_Click(object sender, RoutedEventArgs e) { if (IsTyping) CloseSwitch(); else OpenSwitch(); }

    internal void OpenSwitch()
    {
        _profile.ClearMessage();
        UserBox.Text = _settings.Data.Username;
        SwitchArea.Visibility = Visibility.Visible;
        ShowSwitch();
        KeyboardRequested?.Invoke();
        UserBox.Focus();
        UserBox.SelectAll();
    }

    void CloseSwitch() => SwitchArea.Visibility = Visibility.Collapsed;

    void ShowSwitch()
    {
        SwitchArea.Width = Math.Min(400, Math.Max(240, Page.ActualWidth - 28));
        UserBox.IsEnabled = !_profile.IsSwitching;
        SwitchButton.IsEnabled = !_profile.IsSwitching && _profile.CanSwitchTo(UserBox.Text);
        UserMessage.Text = _profile.Message();
    }

    void User_Changed(object sender, TextChangedEventArgs e) { if (_profile != null) ShowSwitch(); }

    void User_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || !SwitchButton.IsEnabled) return;
        e.Handled = true;
        _ = SwitchAsync();
    }

    async void Switch_Click(object sender, RoutedEventArgs e) => await SwitchAsync();

    /// <summary>Fechar antes da resposta é desistir.</summary>
    internal async Task SwitchAsync()
    {
        if (await _profile.SwitchAsync(UserBox.Text, () => IsTyping)) CloseSwitch();
        else if (IsTyping) UserBox.Focus();
    }

    // ---------- opções ----------

    (string Text, string Help, Func<bool> Get, Action<bool> Set)[] Appears =>
    [
        ("profileNumbers", "profileNumbersHelp", () => Options.Numbers, v => Options.Numbers = v), ("nearDone", "gamesCost", () => Options.Near, v => Options.Near = v),
        ("masteredGames", "gamesCost", () => Options.Mastered, v => Options.Mastered = v), ("activity", "earnedCost", () => Options.Activity, v => Options.Activity = v),
        ("latest", "earnedCost", () => Options.Latest, v => Options.Latest = v),
    ];

    void ShowOptions()
    {
        OptionList.Children.Clear();
        foreach (var option in Appears) OptionList.Children.Add(OptionLine.Switch(option.Text, option.Help, option.Get(), on => { option.Set(on); _profile.Save(); }));
    }

    internal void ToggleOptions()
    {
        Drawer.Visibility = Show(!Drawer.IsVisible);
        Refresh();
        Refit(); // a página ficou mais larga ou mais estreita
        if (Drawer.IsVisible) CloseOptions.Focus(); else OptionsClosed?.Invoke();
    }

    void CloseOptions_Click(object sender, RoutedEventArgs e) => ToggleOptions();

    /// <summary>Esc fecha o que está por cima. Falso se não havia nada.</summary>
    internal bool CloseTop()
    {
        if (IsTyping) CloseSwitch(); else if (Drawer.IsVisible) ToggleOptions(); else return false;
        return true;
    }
}
