using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// A tela Jogando, feita para a segunda tela: vista de longe e de relance. O tamanho das coisas é o que a pessoa escolheu, e o que sobra na janela vira
/// mais conquistas na fila. Numa janela pequena, fica só a conquista em foco. Nenhum texto é cortado: se faltar espaço, a letra diminui.
/// </summary>
public partial class PlayView : UserControl
{
    internal enum Shape { Wide, Tall, Small }

    PlayViewModel _play = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    Settings _settings = null!;
    readonly DispatcherTimer _momentTimer = new();
    readonly Queue<PlayViewModel.Moment> _moments = new();
    PlayViewModel.Moment? _held; // a que acabou de sair, enquanto está no lugar principal
    bool _ahead, _leaving; // a que estava em foco abriu esta leva; a do quadro está saindo dele
    int _heldGame, _step;
    /// <summary>Os testes olham com calma.</summary>
    internal static double Pace = 1;
    ImageSource? _art;
    string _queued = "", _fitted = "", _talked = "";
    readonly SizeSlider _size = new() { Name = "SizeOption", Least = PlayOptions.LeastZoom, Margin = new(0, 0, 0, 4) }; // o mesmo sempre: refeito, soltaria o mouse de quem arrasta
    int _fits; // até quantos por cento cabem na janela
    bool _full;
    int _columns = 1; // da fila
    double _page = 1; // quanto ampliar o que ocupa a tela toda
    long _moved;

    PlayOptions Options => _settings.Data.Play;
    internal Shape Form { get; private set; }

    // o que é da janela
    public Action? ChooseRequested { get; set; }
    public Action? ListRequested { get; set; }
    public Action? FullRequested { get; set; }
    public Action<AchievementItem>? CommentsRequested { get; set; }
    public Action? SettingsRequested { get; set; }
    /// <summary>Escurecer a barra do alto junto com esta tela.</summary>
    public Action<bool>? ShadeRequested { get; set; }
    public Action? OptionsClosed { get; set; }

    public PlayView() => InitializeComponent();

    internal void Attach(PlayViewModel play, MainViewModel model, Settings settings)
    {
        (_play, _model, _settings) = (play, model, settings);
        play.Changed += Refresh;
        play.Unlocked += Celebrate;
        play.Art.PropertyChanged += Art_Changed;
        Theme.Changed += Restyle;
        _momentTimer.Tick += (_, _) => NextMoment();
        _size.LayoutTransform = new ScaleTransform(1.4, 1.4); // como os outros controles deste painel
        _size.Picked += Resize;
        IsVisibleChanged += (_, _) => { if (IsVisible) Refresh(); else { DropMoments(); ShadeRequested?.Invoke(false); } };
        ShowFull(false);
    }

    /// <summary>A janela fechou.</summary>
    public void Detach()
    {
        _momentTimer.Stop();
        _play.Changed -= Refresh;
        _play.Unlocked -= Celebrate;
        _play.Art.PropertyChanged -= Art_Changed;
        Theme.Changed -= Restyle;
    }

    /// <summary>A letra, os cantos e as bordas podem ter mudado: tudo é medido de novo.</summary>
    void Restyle()
    {
        Arrange();
        Refresh();
        Rest.Restyle();
        Refit(all: true);
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    // ---------- tamanho ----------

    bool _small;

    /// <summary>A janela não comporta a barra do alto e mais do que a conquista. Quem sabe é a janela: aqui, o tamanho já depende de a barra estar à vista.</summary>
    internal bool Small
    {
        get => _small;
        set
        {
            if (_small == value) return;
            _small = value;
            if (_play == null) return;
            Arrange();
            Refit(all: true);
        }
    }

    static bool IsTall(double width, double height) => height > width * 1.05;
    static double PageOf(double width, double height) => IsTall(width, height) ? Math.Min(width / 1080, height / 1640) : Math.Min(width / 1920, height / 840);

    /// <param name="height">O que sobra entre a barra e o rodapé.</param>
    internal static bool IsSmall(double width, double height) => PageOf(width, height) < (IsTall(width, height) ? 0.42 : 0.52);

    void Room_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_play == null) return;
        Arrange();
        Refresh();
        // as medidas novas só valem depois desta passada: ajusta a fila e a letra de novo com elas
        Refit(all: true);
    }

    DispatcherOperation? _refit;
    bool _refitAll;

    void Refit(bool all = false)
    {
        _refitAll |= all;
        if (_refit?.Status is DispatcherOperationStatus.Pending) return;
        _refit = Dispatcher.InvokeAsync(() =>
        {
            if (_refitAll) _queued = _fitted = _talked = "";
            _refitAll = false;
            Refresh();
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Altura a partir da qual a sessão cabe embaixo da conquista, e a fila fica com a lateral inteira.</summary>
    const double Roomy = 1000;
    /// <summary>A altura de uma linha da fila com o título numa linha só.</summary>
    const double RowHeight = 120;

    /// <summary>
    /// Escolhe o formato pela janela, e quanto ampliar pelo tamanho que a pessoa escolheu: a mesma letra em qualquer janela, e só menor se não couber.
    /// O que ocupa a tela toda, como a conquista que acabou de sair, acompanha a janela.
    /// </summary>
    void Arrange()
    {
        var (w, h) = (Room.ActualWidth, Room.ActualHeight);
        if (w < 1 || h < 1) return;
        Form = Small ? Shape.Small : IsTall(w, h) ? Shape.Tall : Shape.Wide;
        _page = Small ? Math.Min(w / 760, h / 430) : PageOf(w, h);
        var size = Form == Shape.Small ? Options.Scale * 1.6 : Options.Scale; // as medidas do formato pequeno são menores
        var most = Form switch { Shape.Small => _page, Shape.Tall => Math.Min(w / 1000, h / 1400), _ => Math.Min(w / 1600, h / 772) };
        var zoom = Math.Min(size, most);
        _fits = (int)(Options.Zoom * most / size);
        (Zoom.ScaleX, Zoom.ScaleY) = (zoom, zoom);
        TipSize.SetScale(Stage, Math.Min(Options.Zoom, _fits) / 100.0);
        TipSize.SetScale(Drawer, 1); // as opções não mudam de tamanho
        (Stage.Width, Stage.Height) = (w / zoom, h / zoom);
        OverZoom.ScaleX = OverZoom.ScaleY = _page / zoom;
        MomentZoom.ScaleX = MomentZoom.ScaleY = RestZoom.ScaleX = RestZoom.ScaleY = 1 / zoom; // a tela do set se mede pelo espaço que tem
        // as opções não mudam de lugar enquanto a pessoa experimenta os tamanhos
        var drawer = Math.Min(w / 760, Math.Clamp(h / 1330, 0.65, 0.85));
        DrawerZoom.ScaleX = DrawerZoom.ScaleY = drawer / zoom;
        DrawerPanel.Width = Math.Min(760, w / drawer);

        var small = Form == Shape.Small;
        Body.Margin = new(small ? 0 : 28);
        foreach (var border in new[] { FocusArea, ArtBack, ArtShade }) border.CornerRadius = new(small ? 0 : Skin.Now.IsSite ? 8 : 24);
        WarnBar.Padding = small ? new(30, 10, 30, 10) : new(44, 20, 44, 20);

        var stacked = Form == Shape.Tall;
        OverBody.Margin = small ? new(34, 26, 34, 26) : stacked ? new(80, 110, 80, 80) : new(120, 96, 120, 96);
        _queued = _fitted = _talked = "";
    }

    /// <summary>As medidas da conquista em foco. Com os comentários embaixo, ela fica menor: o ícone e os textos sempre lado a lado.</summary>
    void Compose()
    {
        var (small, stacked) = (Form == Shape.Small, Form == Shape.Tall && !_talk);
        Grid.SetColumn(Words, stacked ? 0 : 1);
        Grid.SetRow(Words, stacked ? 1 : 0);
        Grid.SetColumnSpan(Words, stacked ? 2 : 1);
        Words.Margin = stacked ? new(0, 36, 0, 0) : new(small ? 24 : _talk ? 34 : 44, 0, 0, 0);
        FocusBody.Margin = small ? new(30, 22, 30, 22) : _talk ? new(36, 26, 36, 26) : new(44, 40, 44, 40);
        Subject.Margin = new(0, small ? 6 : _talk ? 12 : 20, 0, small ? 6 : _talk ? 24 : 20);
        var (height, size, side, gap) = small ? (46, 19, 18, 10) : _talk ? (52, 21, 22, 14) : (64, 24, 28, 16);
        foreach (var button in WarnButtons.Children.OfType<Button>()) (button.Height, button.FontSize, button.Padding, button.Margin) = (height, size, new(side, 0, side, 0), new(0, 0, gap, 0));
        foreach (var button in new[] { SkipButton, UndoButton }) (button.Height, button.FontSize, button.Padding) = (height, size, new(side, 0, side, 0));
        FocusLine.MinHeight = small ? 0 : height;
        FocusLabel.FontSize = small ? 21 : _talk ? 25 : 28;
        FocusTurn.FontSize = small ? 18 : 22;
        WarnButtons.Margin = new(0, small ? 12 : _talk ? 16 : 24, 0, 0);
    }

    bool _now, _talk; // a conquista de agora e os comentários dela estão à vista

    /// <summary>O que está ligado divide o espaço: sem a lateral, a conquista fica com tudo, e vice-versa.</summary>
    void Divide()
    {
        var focus = _now || _talk;
        var (wide, tall) = (Form == Shape.Wide, Form == Shape.Tall);
        var queue = Form != Shape.Small && Options.Queue && Going;
        var latest = Form != Shape.Small && Options.Latest && Latest.HasItems && (wide || Stage.Height >= 1980);
        var session = Form != Shape.Small && Options.Session && _play.Session.Start != null;
        var (side, under) = (queue || latest, wide && focus && Stage.Height >= Roomy);
        (QueueArea.Visibility, LatestArea.Visibility, SessionArea.Visibility, Side.Visibility, Main.Visibility) = (Show(queue), Show(latest), Show(session), Show(side), Show(focus));
        (FocusArea.Visibility, CommentsArea.Visibility) = (Show(_now), Show(_talk));

        static void Place(UIElement e, int column, int row, int rows = 1) { Grid.SetColumn(e, column); Grid.SetRow(e, row); Grid.SetRowSpan(e, rows); }
        static GridLength Star(double part = 1) => new(part, GridUnitType.Star);
        Place(Main, 0, 0, wide && !under ? 2 : 1);
        Place(Side, wide ? 1 : 0, wide ? 0 : 1, under ? 2 : 1);
        Place(SessionArea, wide && !under ? 1 : 0, wide ? 1 : 2);
        FocusColumn.Width = focus || !wide ? Star() : new(0);
        SideColumn.Width = wide && !focus ? Star() : GridLength.Auto;
        Side.Width = wide && focus ? SideWidth(_columns) : double.NaN;
        SessionArea.Width = wide && focus && !under ? SideWidth(_columns) : double.NaN;
        // sem a fila, o resto não fica solto no meio
        var loose = wide && !under && !queue;
        FocusRow.Height = tall && !focus ? new(0) : loose ? GridLength.Auto : Star(tall && queue ? 1.35 : 1);
        FocusRow.MaxHeight = tall && queue ? 1040 : double.PositiveInfinity; // em pé, o que a conquista não usa vai para a fila
        // a conquista ocupa só o que precisa, e os comentários ficam com o resto
        (NowRow.Height, TalkRow.Height) = _talk ? (GridLength.Auto, Star()) : (Star(), GridLength.Auto);
        SideRow.Height = loose || tall && queue ? Star() : GridLength.Auto;
        Side.VerticalAlignment = queue ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        SessionArea.VerticalAlignment = loose ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        const double gap = 28;
        CommentsArea.Margin = new(0, _now ? gap : 0, 0, 0);
        Side.Margin = !focus ? new(0) : tall ? new(0, gap, 0, 0) : new(gap, 0, 0, 0);
        LatestArea.Margin = new(0, queue ? gap : 0, 0, 0);
        SessionArea.Margin = under ? new(0, gap, 0, 0) : new(wide && focus ? gap : 0, side || tall && focus ? gap : 0, 0, 0);
    }

    double SideWidth(int columns) => columns == 1 ? Math.Clamp(Stage.Width * 0.34, 500, 600) : 600 * columns;

    /// <summary>Quantas colunas a fila pode ter: ao lado, até perto de metade da tela.</summary>
    int MostColumns() => Math.Max(1, (int)(Form == Shape.Wide && Main.Visibility == Visibility.Visible ? Stage.Width * 0.52 / 600 : (Stage.Width - 120) / 580));

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _play == null) return; // ao abrir, atualiza tudo
        if (double.IsNaN(Stage.Width)) Arrange();
        if (double.IsNaN(Stage.Width)) return; // a janela ainda não tem tamanho: quando tiver, chama de novo
        if ((_held != null || _moments.Count > 0 || Moment.IsVisible) && _play.Game?.Id != _heldGame) DropMoments(); // já é outro jogo
        var (state, small) = (_play.State, Form == Shape.Small);
        var about = Card;
        ShowTop();
        ShowArt();
        Over.Visibility = Show(state == PlayState.Over);
        if (state == PlayState.Over) ShowOver();
        ShadeRequested?.Invoke(state == PlayState.Over && Options.Dim);

        // as que ainda vão aparecer no quadro só entram aqui depois dele
        var latest = _model.Earned.Where(i => i != _held?.Item && _moments.All(m => m.Item != i)).Take(3).Select(i => new PlayViewModel.Row(i, "+" + i.Model.Points, false)).ToList();
        if (Latest.ItemsSource is not List<PlayViewModel.Row> shown || !shown.SequenceEqual(latest)) Latest.ItemsSource = latest;
        var warn = _play.IsWarning && about != null && _held == null;
        (_now, _talk) = (Options.Focus || warn || about == null || _held != null || small, Options.Comments && Going && !small);
        Divide();
        Compose();
        WarnBar.Visibility = WarnButtons.Visibility = Show(warn);
        FocusArea.BorderThickness = new(warn && !small ? 4 : 0);
        (FocusBody.Visibility, Nothing.Visibility, Rest.Visibility) = (Show(about != null), Show(about == null), Visibility.Collapsed);
        if (about != null) ShowFocus(about, warn); else ShowNothing(state);

        CommentsTitle.Text = _now || about == null ? Lang.T("comments") : Lang.T("commentsOf", about.Title); // sem a conquista à vista, diz de qual são
        QueueTitle.Text = Lang.T(warn ? "otherMissables" : "upcoming");
        QueueTitle.SetResourceReference(ForegroundProperty, warn ? "Danger" : "HeadInk");
        SkippedButton.Visibility = Show(_play.SkippedCount > 0 && !warn);
        SkippedText.Text = Lang.T("skipped", _play.SkippedCount);
        QueueHelp.Text = Lang.T(_play.HasTimes && Options.Order == PlayOrder.ByTime ? "upcomingHelp" : "upcomingHelpPlain");
        ShowSession();
        ShowProgress();
        UpdateLayout();
        FitQueue();
        FitFocus(); // depois da fila, que pode ocupar mais ou menos da largura
        FitComments(); // no que a conquista deixou
        if (_talk) _play.LoadComments();
        if (Drawer.IsVisible) ShowOptions();
    }

    void ShowTop()
    {
        Top.Visibility = Show(Small && IsMouseOver);
        SmallSkip.Visibility = Show(CanSkip);
        SmallUndo.Visibility = Show(_play.CanUndo && _held == null);
        AutomationProperties.SetName(GameButton, $"{_model.GameTitle}. {Lang.T("chooseGame")}");
    }

    /// <summary>A conquista no lugar principal: a que acabou de sair ou a em foco.</summary>
    AchievementItem? Card => _held?.Item ?? (_play.State is PlayState.Focus or PlayState.Over ? _play.Focus : null);
    /// <summary>Há uma conquista no lugar principal, com a fila e os comentários em volta.</summary>
    bool Going => _held != null || _play.State == PlayState.Focus;

    /// <summary>Com o aviso, o botão é o de lá.</summary>
    bool CanSkip => _held == null && _play.State == PlayState.Focus && !_play.IsWarning;

    void ShowFocus(AchievementItem focus, bool warn)
    {
        var small = Form == Shape.Small;
        if (FocusBody.DataContext != focus) FocusBody.DataContext = focus;
        var (won, chosen) = (_held != null, _held == null && _play.IsChosen);
        FocusTop.Visibility = Show(won || !small && !warn);
        FocusLabel.Text = _held?.Heading ?? Lang.T(chosen ? "tryingNow" : "nearby");
        FocusLabel.SetResourceReference(ForegroundProperty, won || chosen ? "Gold" : "HeadInk");
        (FocusTurn.Text, FocusTurn.Visibility) = (_held?.Turn ?? "", Show(_held is { Turn: not "" }));
        FocusGlyph.Data = (Geometry)FindResource(won ? "TrophyIcon" : chosen ? "PinIcon" : "FlagIcon");
        FocusGlyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, won || chosen ? "Gold" : "Soft");
        SkipButton.Visibility = Show(CanSkip);
        UndoButton.Visibility = Show(_play.CanUndo && !won);
        MissableChip.Visibility = Show(focus.Missable);
        Chips.Visibility = Show(!(small && warn)); // o aviso já diz o principal
        Badge.Style = (Style)FindResource(focus.Unlocked ? "Won" : "Rare");
        // no tema do site, a barra e as duas taxas; os pontos já estão ao lado do título
        var site = Skin.Now.IsSite;
        RateChip.Padding = site ? new(0) : new(15, 7, 15, 7);
        if (site) RateChip.Background = null; else RateChip.ClearValue(Border.BackgroundProperty);
        FocusRate.Width = small ? 190 : 420; // pequena, a taxa cabe ao lado da barra
        RateChip.VerticalAlignment = site ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        PointsChip.Visibility = Show(!site || won);
        if (site) Fill(RateText, $"{focus.Rarity} {{0}}{(small ? "" : Lang.T("unlockRate", ""))}", ($"({focus.RarityHardcore})", "Ink"));
        else RateText.Text = small ? focus.Rarity : Lang.T("unlockRate", focus.Rarity);
        RateText.SetResourceReference(ForegroundProperty, "Rarity" + focus.Tier);
        PointsText.Text = won && focus.Unlocked ? Lang.T("pointsWon", focus.Model.Points) : Lang.T(focus.Model.Points == 1 ? "point" : "points", focus.Model.Points);

        var time = _play.TimeOf(focus);
        Timing.Visibility = Show(time != null && !(small && warn));
        if (time != null)
        {
            var typical = TimeSpan.FromSeconds(time.Seconds);
            // só com o tempo da pessoa dá para dizer onde ela está
            Fill(TimingText, Lang.T(_play.Played > TimeSpan.Zero && !small ? "timing" : "timingAlone"), (PlayViewModel.Span(typical), focus.Missable ? "Danger" : "Ink"), (PlayViewModel.Span(_play.Played), "Ink"));
            Track.Visibility = Show(!small && _play.Played > TimeSpan.Zero);
            TypicalMark.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, focus.Missable ? "Danger" : "PlayedMark");
            PlaceMark();
            var minutes = (int)Math.Round((typical - _play.Played).TotalMinutes);
            WarnText.Text = small ? "" : minutes >= 2 ? Lang.T("warnSoon", PlayViewModel.Span(TimeSpan.FromMinutes(minutes))) : Lang.T("warnNow");
        }
    }

    /// <summary>Um texto com os valores em destaque.</summary>
    static void Fill(TextBlock block, string text, params (string Value, string Color)[] values)
    {
        block.Inlines.Clear();
        foreach (var part in Regex.Split(text, @"(\{\d\})"))
        {
            if (part is not ['{', var n, '}']) { block.Inlines.Add(new Run(part)); continue; }
            var run = new Run(values[n - '0'].Value) { FontWeight = FontWeights.Bold };
            run.SetResourceReference(TextElement.ForegroundProperty, values[n - '0'].Color);
            block.Inlines.Add(run);
        }
    }

    void Track_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceMark();

    void PlaceMark()
    {
        if (Card is not { } focus || _play.TimeOf(focus) is not { } time) return;
        var most = Math.Max(1, Math.Max(time.Seconds, _play.Played.TotalSeconds) * 1.5);
        var width = Track.ActualWidth;
        PlayedBar.Width = Math.Max(12, width * _play.Played.TotalSeconds / most);
        TypicalMark.Margin = new(Math.Clamp(width * time.Seconds / most - 14, 0, Math.Max(0, width - 28)), 0, 0, 0);
    }

    void ShowNothing(PlayState state)
    {
        var game = _play.Game;
        var feat = state == PlayState.Mastered ? _play.Mastered : null;
        (Rest.Visibility, Nothing.Visibility) = (Show(feat != null), Show(feat == null));
        if (feat != null) { Rest.Show(feat, PlayViewModel.MasteryText(Mastery.From(game)!)); return; }
        var (title, text, button) = state switch
        {
            PlayState.NoGame => (Lang.T("noGame"), Lang.T("playPick"), "chooseGame"),
            PlayState.Loading => (Lang.T("loadingGame"), "", ""),
            _ when game is { Achievements.Count: 0 } => (Lang.T("noAchievements"), "", "chooseGame"),
            _ => (Lang.T("allSkipped"), "", "bringSkipped"),
        };
        (NothingTitle.Text, NothingText.Text) = (title, text);
        NothingText.Visibility = Show(text != "");
        NothingButton.Visibility = Show(button != "");
        if (button != "") NothingButton.Content = Lang.T(button);
        NothingButton.Tag = button;
        var small = Form == Shape.Small;
        (NothingTitle.FontSize, NothingText.FontSize) = small ? (34, 21) : (56, 30);
        Nothing.Margin = new(small ? 24 : 60);
        NothingButton.Margin = new(0, small ? 16 : 32, 0, 0);
    }

    void Nothing_Click(object sender, RoutedEventArgs e) { if ((string)NothingButton.Tag == "bringSkipped") _play.BringAllBack(); else ChooseRequested?.Invoke(); }

    void ShowSession()
    {
        var session = _play.Session;
        SessionTime.Text = PlayViewModel.Span(session.Length);
        (SessionCount.Text, SessionPoints.Text) = (session.Unlocks.Count.ToString(), "+" + session.Points);
        SessionCountUnit.Text = Lang.T(session.Unlocks.Count == 1 ? "unitAchievement" : "unitAchievements");
        SessionPointsUnit.Text = Lang.T(session.Points == 1 ? "unitPoint" : "unitPoints");
    }

    void ShowProgress()
    {
        var game = _play.Game;
        Bottom.Visibility = Show(Small && Options.Progress && game is { Achievements.Count: > 0 });
        DoneText.Text = $"{game?.NumUnlocked ?? 0}";
        TotalText.Text = Lang.T("ofTotal", game?.Achievements.Count ?? 0);
        PercentText.Text = _model.PercentText;
        GameBar.SetResourceReference(Border.BackgroundProperty, _model.Mastered ? "BarWon" : "BarFill");
        PlaceBar();
    }

    void GameTrack_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceBar();
    void PlaceBar() => GameBar.Width = GameTrack.ActualWidth * _model.Done / _model.Total;

    // ---------- nada cortado ----------

    /// <summary>A letra diminui até tudo caber.</summary>
    void FitFocus()
    {
        if (!FocusArea.IsVisible || FocusBody.Visibility != Visibility.Visible || FocusArea.ActualHeight < 1) return;
        // com os comentários embaixo, a altura é a que ela pedir, até este tanto; o aviso traz mais botões
        var most = _talk ? Main.ActualHeight * (WarnButtons.IsVisible ? 0.66 : 0.6) : FocusArea.ActualHeight;
        var key = $"{FocusArea.ActualWidth:0} {most:0} {_talk} {Form} {FocusTitle.Text}{FocusText.Text}{TimingText.IsVisible}{Track.IsVisible}{WarnButtons.IsVisible}{Lang.Current}{FocusTop.IsVisible}{FocusTurn.Text}";
        if (key == _fitted) return;
        var room = new Size(FocusArea.ActualWidth - 2 * FocusArea.BorderThickness.Left, most - 2 * FocusArea.BorderThickness.Top);
        var (badge, title, text, chip, timing) = Form == Shape.Small ? (112.0, 40.0, 23.0, 20.0, 20.0) : _talk ? (148, 50, 28, 22, 24) : Form == Shape.Tall ? (240, 80, 40, 28, 26) : (208, 68, 34, 25, 26);
        foreach (var by in new[] { 1, 0.9, 0.8, 0.7, 0.6, 0.5, 0.42, 0.35 })
        {
            (Badge.Width, Badge.Height) = (badge * by, badge * by);
            (Badge.CornerRadius, BadgeInner.CornerRadius, Badge.BorderThickness) = (Skin.Corner(badge * by, 0.16), Skin.Corner(badge * by, 0.13), new(Math.Max(3, badge * by / 34)));
            (FocusTitle.FontSize, FocusTitle.LineHeight, FocusText.FontSize) = (title * by, title * by * 1.1, text * Math.Max(by, _talk ? 0.7 : 0.55));
            foreach (var one in new[] { RateText, PointsText }.Concat(((StackPanel)MissableChip.Child).Children.OfType<TextBlock>())) one.FontSize = chip * Math.Max(by, 0.7);
            TimingText.FontSize = Form == Shape.Small ? timing : timing * Math.Max(by, 0.8);
            Remeasure(FocusBody, FocusTitle, FocusText, Badge, RateText, PointsText, (FrameworkElement)((StackPanel)MissableChip.Child).Children[1], TimingText);
            FocusBody.Measure(new(room.Width, double.PositiveInfinity));
            if (FocusBody.DesiredSize.Height <= room.Height) break;
        }
        _fitted = key;
        FocusArea.InvalidateMeasure();
        UpdateLayout();
    }

    /// <summary>Um comentário na tela. MaxHeight limita só o último, quando ele não cabe inteiro.</summary>
    public sealed record Line(string User, string Date, string Text, double MaxHeight);

    /// <summary>Tantos comentários quantos couberem, do mais novo para trás. O último pode terminar em "…"; "Ver todos" abre o resto.</summary>
    void FitComments()
    {
        if (!CommentsArea.IsVisible || CommentsRoom.ActualHeight < 1) return;
        var all = Card is { } card ? _play.CommentsOf(card) : null;
        CommentsHint.Text = all == null && _held != null ? "" : all == null ? Lang.T(_play.CommentsFailed ? "commentsFailed" : "loadingComments") : all.Count == 0 ? Lang.T("noComments") : "";
        AllComments.Visibility = Show(all is { Count: > 0 });
        var key = $"{CommentsRoom.ActualWidth:0} {CommentsRoom.ActualHeight:0} {Lang.Current} {Card?.Id} {all?.Count}";
        if (key == _talked) return;
        _talked = key;
        const double line = 35, rest = 50; // a altura de uma linha do texto, e a do nome com as margens
        var lined = (all ?? []).Take(2 * (int)(CommentsRoom.ActualHeight / (line + rest)) + 1)
            .Select(c => new Line(c.User, c.Submitted?.ToLocalTime().ToString("d", Lang.Culture) ?? "", Regex.Replace(c.Text, @"\s+", " "), double.PositiveInfinity)).ToList();
        Comments.ItemsSource = lined;
        UpdateLayout();
        if (Columns(Comments) is not { } panel) return;
        int Fit(int columns) { panel.Columns = columns; UpdateLayout(); return panel.Fits; }
        // numa área larga, duas colunas, se assim aparecerem mais: com um comentário comprido, não
        var one = Fit(1);
        if (one < lined.Count && CommentsRoom.ActualWidth > 1500 && Fit(2) <= one) Fit(1);
        if (panel.Fits == lined.Count) return;
        var lines = (int)((panel.Left - rest) / line);
        Comments.ItemsSource = lined.Take(panel.Fits).Concat(lines >= 1 ? [lined[panel.Fits] with { MaxHeight = lines * line }] : []).ToList();
        UpdateLayout();
    }

    /// <summary>O WPF guarda a medida de quem está no caminho, e não percebe que alguém de dentro mudou antes da próxima passada.</summary>
    static void Remeasure(FrameworkElement root, params FrameworkElement[] changed)
    {
        foreach (var one in changed)
            for (DependencyObject at = one; at is UIElement e; at = VisualTreeHelper.GetParent(at))
            {
                e.InvalidateMeasure();
                if (at == root) break;
            }
    }

    void Queue_SizeChanged(object sender, SizeChangedEventArgs e) => Refit();

    /// <summary>Tantas linhas quantas couberem inteiras. Se ainda faltar alguma e a janela for larga, a fila ganha mais uma coluna.</summary>
    void FitQueue()
    {
        if (!QueueArea.IsVisible || QueueRoom.ActualHeight < 1) return;
        var (all, most) = ((_held == null ? _play.Queue : _play.Rows(_ahead ? null : _play.Focus).Where(q => q.Item != _held.Item)).ToList(), MostColumns());
        QueueEmpty.Visibility = Show(all.Count == 0);
        string Key() => $"{QueueRoom.ActualWidth:0} {QueueRoom.ActualHeight:0} {most} {string.Join("|", all.Select(r => r.Item.Id + r.Item.Title + r.Text + r.Note))}";
        if (Key() == _queued) return;
        // uma descrição que não cabe nem sozinha: só os nomes, em vez de uma fila vazia
        if (!Fill(all) && all.Any(r => r.Text != "")) Fill(all.Select(r => r with { Text = "" }).ToList());
        UpdateLayout();
        _queued = Key();
    }

    /// <summary>Falso se nenhuma coube.</summary>
    bool Fill(List<PlayViewModel.Row> all)
    {
        var most = MostColumns();
        for (_columns = 1; ; _columns++)
        {
            Divide();
            var tried = all.Take(_columns * (int)(QueueRoom.ActualHeight / RowHeight) + 1).ToList(); // as outras nem chegam a baixar a imagem
            Queue.ItemsSource = tried;
            UpdateLayout();
            if (Columns(Queue) is not { } panel) return true;
            panel.Columns = _columns;
            UpdateLayout();
            if (panel.Fits < all.Count && _columns < most) continue;
            if (panel.Fits < tried.Count) Queue.ItemsSource = tried.Take(panel.Fits).ToList();
            return panel.Fits > 0;
        }
    }

    static ColumnsPanel? Columns(ItemsControl list)
    {
        DependencyObject at = list;
        while (at is not ColumnsPanel && VisualTreeHelper.GetChildrenCount(at) > 0) at = VisualTreeHelper.GetChild(at, 0);
        return at as ColumnsPanel;
    }

    // ---------- a imagem do jogo ----------

    void Art_Changed(object? sender, PropertyChangedEventArgs e) => ShowArt();

    void ShowArt()
    {
        ArtShade.Opacity = Theme.IsLight ? 0.93 : 0.88;
        if (_play.Art.Source is not { } source || !Options.Art) { _art = ArtBrush.ImageSource = MomentBrush.ImageSource = OverBrush.ImageSource = null; return; }
        if (source == _art) return;
        _art = source;
        ArtBrush.ImageSource = MomentBrush.ImageSource = OverBrush.ImageSource = Soften(source);
    }

    /// <summary>Poucos pontos, ampliados: um desfoque suave e barato, para o texto por cima continuar fácil de ler.</summary>
    static ImageSource Soften(ImageSource source)
    {
        var (w, h) = (20, Math.Max(1, (int)Math.Round(20 * source.Height / Math.Max(1, source.Width))));
        var drawing = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality);
        using (var d = drawing.RenderOpen()) d.DrawImage(source, new(0, 0, w, h));
        var small = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        small.Render(drawing);
        small.Freeze();
        return small;
    }

    // ---------- acabou de ganhar ----------

    /// <summary>
    /// Discreto: a conquista acende no próprio quadro, com uma linha dourada em volta, e depois dá lugar à próxima. Várias passam uma de cada vez,
    /// dentro da mesma linha. Só o set completo ocupa a tela.
    /// </summary>
    void Celebrate(IReadOnlyList<PlayViewModel.Moment> moments)
    {
        if (!IsVisible) return;
        var idle = _held == null && _moments.Count == 0 && !Moment.IsVisible;
        _heldGame = _play.Game?.Id ?? 0;
        foreach (var moment in moments) _moments.Enqueue(moment);
        if (idle) NextMoment();
    }

    /// <summary>Passa para a seguinte ou, se não houver, volta para a que está em foco.</summary>
    void NextMoment()
    {
        if (_leaving) return; // já está passando
        _momentTimer.Stop();
        if (Moment.IsVisible) CloseMastery();
        _moments.TryDequeue(out var next);
        if (next is { Item: null }) { ShowMastery(); return; }
        if (next == null && _held == null) return;
        var first = _held == null;
        if (first) _ahead = next!.Ahead;
        var stays = first ? next!.Ahead : (next?.Item ?? _play.Focus) == _held!.Item;
        Swap(next?.Item ?? _play.Focus, slide: !stays && Motion.On, () =>
        {
            _held = next;
            if (next == null) FadeRing();
            Refresh();
            if (first) DrawRing();
            if (next == null) return;
            _momentTimer.Interval = TimeSpan.FromSeconds((next.Turn == "" ? 3.6 : 2.6) * Pace);
            _momentTimer.Start();
        });
    }

    /// <summary>Uma sai pela esquerda, e a outra entra pela direita; a fila e as últimas andam junto.</summary>
    void Swap(AchievementItem? coming, bool slide, Action change)
    {
        if (!slide) { change(); return; }
        var step = ++_step;
        _leaving = true;
        if (coming != null && Container(Queue, coming) is { } row) Motion.Leave(row, -60, 200);
        Motion.Leave(CommentsRoom, 0, 200);
        Motion.Leave(FocusBody, -90, 220, () =>
        {
            if (step != _step) return; // foi interrompida
            _leaving = false;
            var (queue, latest) = (Places(Queue), Places(Latest));
            change();
            Motion.Enter(FocusBody, 90, 0, 600, fade: true);
            Motion.Enter(CommentsRoom, 0, 0, 500, fade: true);
            Follow(Queue, queue, 30);
            Follow(Latest, latest, -30);
        });
    }

    static IEnumerable<(PlayViewModel.Row Row, FrameworkElement Box)> Boxes(ItemsControl list) =>
        list.Items.OfType<PlayViewModel.Row>().Select((r, i) => (r, list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement)).Where(b => b.Item2 != null)!;
    static FrameworkElement? Container(ItemsControl list, AchievementItem item) => Boxes(list).FirstOrDefault(b => b.Row.Item == item).Box;
    static Dictionary<int, Point> Places(ItemsControl list) => Boxes(list).ToDictionary(b => b.Row.Item.Id, b => b.Box.TranslatePoint(default, list));

    /// <summary>As linhas vão de onde estavam para onde ficaram, e as novas aparecem.</summary>
    static void Follow(ItemsControl list, Dictionary<int, Point> before, double from)
    {
        foreach (var (row, box) in Boxes(list))
        {
            var now = box.TranslatePoint(default, list);
            if (!before.TryGetValue(row.Item.Id, out var old)) Motion.Enter(box, 0, from, 550, fade: true);
            else if (old != now) Motion.Enter(box, old.X - now.X, old.Y - now.Y, 550, fade: false);
        }
    }

    // a linha em volta

    double _ringLength; // em espessuras do traço, como o WPF conta

    void ShapeRing()
    {
        var (w, h, thick) = (FocusArea.ActualWidth, FocusArea.ActualHeight, Form == Shape.Small ? 7.0 : 6);
        if (w < 1 || h < 1) return;
        var (half, radius) = (thick / 2, Math.Max(0.5, FocusArea.CornerRadius.TopLeft - thick / 2));
        var (right, bottom, corner) = (w - half, h - half, new Size(radius, radius));
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            void Turn(double x, double y) => pen.ArcTo(new(x, y), corner, 0, false, SweepDirection.Clockwise, true, true);
            pen.BeginFigure(new(half + radius, half), false, false); // do alto, à esquerda, no sentido do relógio
            pen.LineTo(new(right - radius, half), true, true); Turn(right, half + radius);
            pen.LineTo(new(right, bottom - radius), true, true); Turn(right - radius, bottom);
            pen.LineTo(new(half + radius, bottom), true, true); Turn(half, bottom - radius);
            pen.LineTo(new(half, half + radius), true, true); Turn(half + radius, half);
        }
        shape.Freeze();
        (Ring.Data, Ring.StrokeThickness) = (shape, thick);
        _ringLength = (2 * (right - half + bottom - half - 4 * radius) + 2 * Math.PI * radius) / thick;
    }

    void DrawRing()
    {
        ShapeRing();
        Motion.Reset(Ring);
        Ring.Visibility = Visibility.Visible;
        if (!Motion.On) { WholeRing(); return; }
        Ring.StrokeDashArray = [_ringLength + 1, _ringLength + 1];
        var run = new DoubleAnimation(_ringLength + 1, 0, Motion.Ms(900)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        run.Completed += (_, _) => { if (Ring.StrokeDashOffset == 0) WholeRing(); };
        Ring.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, run);
    }

    void WholeRing()
    {
        Ring.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, null);
        Ring.ClearValue(System.Windows.Shapes.Shape.StrokeDashArrayProperty);
    }

    void FadeRing()
    {
        var step = _step;
        if (!Motion.On) Ring.Visibility = Visibility.Collapsed;
        else Motion.Leave(Ring, 0, 900, () => { if (step == _step && _held == null) Ring.Visibility = Visibility.Collapsed; });
    }

    void Focus_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!Ring.IsVisible) return;
        ShapeRing();
        WholeRing(); // a janela mudou no meio: a linha já aparece inteira
    }

    /// <summary>Um clique no quadro adianta para a próxima.</summary>
    void Focus_Click(object sender, MouseButtonEventArgs e) { if (_held != null) NextMoment(); }

    // o set completo

    void ShowMastery()
    {
        _held = null;
        Ring.Visibility = Visibility.Collapsed;
        Refresh();
        if (_play.Mastered is not { } feat) return;
        Moment.Visibility = Visibility.Visible;
        UpdateLayout();
        MomentScene.Show(feat, $"{feat.Badges.Count:N0} {Lang.T(feat.Badges.Count == 1 ? "unitAchievement" : "unitAchievements")} · {Lang.T(feat.Points == 1 ? "point" : "points", feat.Points)}", enter: true);
        if (Motion.On) Motion.Enter(Moment, 0, 0, 800, fade: true);
        _momentTimer.Interval = TimeSpan.FromSeconds(20 * Pace);
        _momentTimer.Start();
    }

    void CloseMastery()
    {
        Moment.Visibility = Visibility.Collapsed;
        MomentScene.Clear();
    }

    void Moment_Click(object sender, RoutedEventArgs e) => NextMoment();

    /// <summary>Esquece o que havia para comemorar.</summary>
    void DropMoments()
    {
        _step++;
        _moments.Clear();
        _momentTimer.Stop();
        (_held, _leaving) = (null, false);
        _queued = ""; // a linha que saía da fila volta inteira
        foreach (var one in new UIElement[] { FocusBody, CommentsRoom, Ring }) Motion.Reset(one);
        Ring.Visibility = Visibility.Collapsed;
        CloseMastery();
    }

    internal void CloseMoments()
    {
        DropMoments();
        Refresh();
    }

    // ---------- parou de jogar ----------

    void ShowOver()
    {
        var (session, game) = (_play.Session, _play.Game);
        OverIdle.Text = Lang.T("overIdle", PlayViewModel.Span(session.Idle));
        OverText.Text = Lang.T("overWhen", game?.Title ?? "", session.Start!.Value.ToLocalTime(), session.Last!.Value.ToLocalTime());
        // escura em qualquer tema: a ideia é a tela sumir do canto do olho
        Dimmer.Visibility = Show(Options.Dim);
        Over.Resources.Clear();
        if (Options.Dim && Theme.IsLight) foreach (var (name, color) in Theme.Dark()) Over.Resources[name] = Theme.Brush(color);
        var small = Form == Shape.Small;
        (OverIdle.FontSize, OverTitle.FontSize, OverText.FontSize, OverHint.FontSize) = small ? (19, 44, 21, 17) : (30, 88, 36, 28);
        OverHint.MaxWidth = small ? 330 : 560;
        OverNumbers.Margin = small ? new(0, 10, -20, 10) : new(0, 30, -40, 30);
        OverFoot.MinHeight = small ? 0 : 120;
        OverNumbers.Children.Clear();
        OverNumbers.Rows = Form == Shape.Tall ? 2 : 1;
        foreach (var (value, unit) in new[] { (PlayViewModel.Span(session.Length), Lang.T("playing")), (session.Unlocks.Count.ToString(), Lang.T(session.Unlocks.Count == 1 ? "unitAchievement" : "unitAchievements")),
                     ("+" + session.Points, Lang.T(session.Points == 1 ? "unitPoint" : "unitPoints")), (_model.PercentText, Lang.T("unitOfGame")) })
        {
            if (value == "") continue;
            var number = new TextBlock { Text = value, Style = (Style)FindResource("Number"), FontSize = small ? 36 : 74 };
            var name = new TextBlock { Text = unit, Style = (Style)FindResource("Unit"), FontSize = small ? 17 : 28, Margin = new(0, small ? 0 : 6, 0, 0) };
            var box = new Border { BorderThickness = new(0, small ? 2 : 3, 0, 0), Padding = new(0, small ? 8 : 20, 0, 0), Margin = new(0, 0, small ? 20 : 40, small ? 0 : 24), Child = new StackPanel { Children = { number, name } } };
            box.SetResourceReference(Border.BorderBrushProperty, "Line");
            OverNumbers.Children.Add(box);
        }
        OverBadges.Children.Clear();
        foreach (var item in session.Unlocks.AsEnumerable().Reverse().Select(a => _model.Find(a.Id)).OfType<AchievementItem>().Take(small ? 4 : 8))
        {
            var badge = new Border { Style = (Style)FindResource("Won"), Tag = item.Tier, Width = small ? 54 : 112, Height = small ? 54 : 112, CornerRadius = new(Skin.Now.IsSite ? 2 : small ? 9 : 18), BorderThickness = new(small ? 2 : 4), Margin = new(0, 0, small ? 10 : 22, 0), Child = new Border { CornerRadius = new(Skin.Now.IsSite ? 2 : small ? 7 : 14), Background = MasteryScene.Picture(item.Badge) } };
            AutomationProperties.SetName(badge, item.Title);
            OverBadges.Children.Add(badge);
        }
    }

    void Over_Click(object sender, RoutedEventArgs e) => _play.Return();

    // ---------- opções ----------

    /// <summary>O que liga e desliga, com o texto; o "?" explica o que não é óbvio.</summary>
    (string Text, string? Help, Func<bool> Get, Action<bool> Set)[] Appears =>
    [
        ("tryingNow", null, () => Options.Focus, v => Options.Focus = v), ("upcoming", null, () => Options.Queue, v => Options.Queue = v), ("queueText", null, () => Options.QueueText, v => Options.QueueText = v), ("session", null, () => Options.Session, v => Options.Session = v),
        ("playProgress", null, () => Options.Progress, v => Options.Progress = v), ("playComments", "playCommentsHelp", () => Options.Comments, v => Options.Comments = v),
        ("playTime", "playTimeHelp", () => Options.PlayTime, v => Options.PlayTime = v), ("playTypical", "playTypicalHelp", () => Options.Typical, v => Options.Typical = v),
        ("playArt", null, () => Options.Art, v => Options.Art = v), ("latest", null, () => Options.Latest, v => Options.Latest = v),
    ];
    (string Text, string? Help, Func<bool> Get, Action<bool> Set)[] Behaves =>
    [
        ("playWarn", "playWarnHelp", () => Options.Warn, v => Options.Warn = v), ("playAutoOpen", null, () => Options.AutoOpen, v => Options.AutoOpen = v),
        ("playAwake", null, () => Options.KeepAwake, v => Options.KeepAwake = v), ("playDim", null, () => Options.Dim, v => Options.Dim = v),
        ("playKeepFocus", "playKeepFocusHelp", () => Options.KeepFocus, v => Options.KeepFocus = v), ("playFull", "playFullHelp", () => Options.FullScreen, v => Options.FullScreen = v),
    ];

    void ShowOptions()
    {
        if (_size.IsDragging) { _size.Show(Options.Zoom, _fits); return; }
        OptionList.Children.Clear();
        void Head(string text, string? help = null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, OptionList.Children.Count == 0 ? 0 : 26, 0, 10) };
            var title = new TextBlock { Style = (Style)FindResource("Head"), FontSize = 25, Text = Lang.T(text) };
            row.Children.Add(title);
            if (help != null) row.Children.Add(Tip(help));
            OptionList.Children.Add(row);
        }
        void Switches((string Text, string? Help, Func<bool> Get, Action<bool> Set)[] all)
        {
            foreach (var option in all)
            {
                var toggle = new CheckBox { Name = "Set_" + option.Text, Style = (Style)FindResource("OptionSwitch"), IsChecked = option.Get(), Tag = option.Set };
                AutomationProperties.SetName(toggle, Lang.T(option.Text));
                var words = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Style = (Style)FindResource("OptionText"), Text = Lang.T(option.Text), MaxWidth = Math.Max(260, DrawerPanel.Width - 240) } } };
                if (option.Help != null) words.Children.Add(Tip(option.Help));
                var line = new Border { BorderThickness = new(0, 0, 0, 1), Child = new DockPanel { Style = (Style)FindResource("Option"), Children = { toggle, words } } };
                line.SetResourceReference(Border.BorderBrushProperty, "Line");
                if (option.Text == "queueText" && !Options.Queue) (line.IsEnabled, line.Opacity) = (false, 0.5); // sem a fila, não vale
                OptionList.Children.Add(line);
            }
        }
        void Choices(IEnumerable<(string Value, string Text, string Name)> all, string now, Action<string> set, string group)
        {
            var row = new UniformGrid { Rows = 1, Margin = new(0, 0, -6, 0) };
            foreach (var (value, text, name) in all)
            {
                var choice = new RadioButton { Name = $"Pick_{group}_{value}", GroupName = group, Style = (Style)FindResource("OptionChoice"), Content = Lang.T(text), IsChecked = value == now, Tag = () => set(value) };
                if (name != text) choice.ToolTip = Lang.T(name);
                AutomationProperties.SetName(choice, Lang.T(name));
                row.Children.Add(choice);
            }
            OptionList.Children.Add(row);
        }
        Switches(Appears);
        Head("playSize", "playSizeHelp");
        _size.Show(Options.Zoom, _fits);
        OptionList.Children.Add(_size);
        Head("playOrder", "playOrderHelp");
        Choices([(PlayOrder.ByTime, "orderTime", "orderTime"), (PlayOrder.BySite, "orderSite", "orderSite"), (PlayOrder.ByEase, "orderEase", "orderEase")], Options.Order, v => Options.Order = v, "Order");
        if (_play.SkippedCount > 0)
        {
            var back = new Button { Name = "BringSkipped", Style = (Style)FindResource("Wide"), Height = 54, FontSize = 20, Margin = new(0, 14, 0, 0), Content = Lang.T("bringSkippedCount", _play.SkippedCount) };
            back.Click += (_, _) => _play.BringAllBack();
            OptionList.Children.Add(back);
        }
        Head("playScreen");
        Switches(Behaves);

        HelpTip Tip(string help) => new() { Text = Lang.T(help), LayoutTransform = new ScaleTransform(1.4, 1.4) };
    }

    void Resize(int percent)
    {
        Options.Zoom = percent;
        Arrange();
        Keep("SizeBar");
        Refit(all: true); // as medidas novas só valem depois desta passada
    }

    void Option_Click(object sender, RoutedEventArgs e)
    {
        var toggle = (CheckBox)sender;
        ((Action<bool>)toggle.Tag)(toggle.IsChecked == true);
        Keep(toggle.Name);
    }

    void Choice_Click(object sender, RoutedEventArgs e)
    {
        var choice = (RadioButton)sender;
        ((Action)choice.Tag)();
        Keep(choice.Name);
    }

    /// <summary>Salva e mostra na hora. As opções são refeitas, e o foco do teclado continua na mesma.</summary>
    void Keep(string name)
    {
        var at = OptionsScroll.VerticalOffset;
        _queued = _fitted = _talked = "";
        _play.Save();
        OptionsScroll.ScrollToVerticalOffset(at);
        UpdateLayout();
        Find(OptionList, name)?.Focus();
    }

    static FrameworkElement? Find(DependencyObject root, string name)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            if (child is FrameworkElement e && e.Name == name) return e;
            else if (Find(child, name) is { } found) return found;
        return null;
    }

    internal bool OptionsOpen => Drawer.IsVisible;

    void Settings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
    void Options_Click(object sender, RoutedEventArgs e) => OpenOptions();

    internal void OpenOptions()
    {
        Drawer.Visibility = Visibility.Visible;
        ShowOptions();
        CloseOptions.Focus();
    }

    void CloseOptions_Click(object sender, RoutedEventArgs e) => HideOptions();
    void Shade_Click(object sender, MouseButtonEventArgs e) => HideOptions();

    internal void HideOptions()
    {
        Drawer.Visibility = Visibility.Collapsed;
        if (Small) SmallOptions.Focus(); else OptionsClosed?.Invoke();
    }

    // ---------- botões ----------

    void Skip_Click(object sender, RoutedEventArgs e) => _play.Skip();
    void Skipped_Click(object sender, RoutedEventArgs e) => _play.BringAllBack();
    void Accept_Click(object sender, RoutedEventArgs e) => _play.Accept();
    void Snooze_Click(object sender, RoutedEventArgs e) => _play.Snooze();
    void Undo_Click(object sender, RoutedEventArgs e) => _play.Undo();
    void Comments_Click(object sender, RoutedEventArgs e) { if (Card is { } focus) CommentsRequested?.Invoke(focus); }
    void Choose_Click(object sender, RoutedEventArgs e) => ChooseRequested?.Invoke();
    void Full_Click(object sender, RoutedEventArgs e) => FullRequested?.Invoke();

    void Tab_Click(object sender, RoutedEventArgs e)
    {
        TabPlay.IsChecked = true; // quem troca é a janela; ao voltar, esta é a aba
        if (sender == TabList) ListRequested?.Invoke();
    }

    /// <summary>A janela entrou em tela cheia ou saiu dela.</summary>
    internal void ShowFull(bool full)
    {
        _full = full;
        SmallFullGlyph.Data = (Geometry)FindResource(full ? "WindowIcon" : "FullIcon");
        SmallFull.SetResourceReference(ToolTipProperty, full ? "T_leaveFull" : "T_enterFull");
        SmallFull.SetResourceReference(AutomationProperties.NameProperty, full ? "T_leaveFull" : "T_enterFull");
    }

    // ---------- mouse ----------

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _moved = Environment.TickCount64;
        if (Cursor == Cursors.None) Cursor = null;
        if (_play != null && Form == Shape.Small && !Top.IsVisible) ShowTop();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_play != null && Form == Shape.Small) ShowTop();
    }

    /// <summary>Chamado pela janela algumas vezes por segundo: em tela cheia, o ponteiro parado some.</summary>
    internal void Tick()
    {
        if (_full && IsVisible && Cursor != Cursors.None && !OptionsOpen && Environment.TickCount64 - _moved > 3000) Cursor = Cursors.None;
    }
}
