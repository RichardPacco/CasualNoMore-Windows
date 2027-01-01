using System.ComponentModel;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace CasualNoMore;

public partial class MainWindow : Window
{
    readonly Watcher _watcher;
    readonly Settings _settings;
    readonly ImageCache _images;
    readonly MainViewModel _model;
    readonly PlayViewModel _play;
    readonly GameLibrary _library;
    readonly ProfileViewModel _profile;
    readonly CollectionViewModel _collection;
    readonly WantViewModel _want;
    readonly FeedViewModel _feed;
    readonly UnlockSound _sound;
    readonly ScreenGuard _guard = new();
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly DispatcherTimer _bannerTimer = new() { Interval = TimeSpan.FromSeconds(12) };

    /// <summary>Pede para voltar à tela de entrada, com uma mensagem opcional.</summary>
    public event Action<string?>? LogoutRequested;
    /// <summary>Pede para apagar tudo o que o app salvou e começar de novo.</summary>
    public event Action? ResetRequested;

    /// <param name="clock">Os testes passam outro relógio.</param>
    public MainWindow(Watcher watcher, Settings settings, ImageCache images, Func<DateTime>? clock = null, ISoundPlayer? player = null)
    {
        (_watcher, _settings, _images) = (watcher, settings, images);
        (Maximize, InUse, TakeKeyboard) = (() => WindowState = WindowState.Maximized, () => IsActive, () => Activate());
        ShowNative = on => ShowWindow(new WindowInteropHelper(this).Handle, on ? 5 : 0);
        InitializeComponent();
        Theme.Attach(this);
        DataContext = _model = new MainViewModel(watcher, settings, images);
        _play = new PlayViewModel(watcher, _model, settings, images, clock);
        _library = new GameLibrary(watcher, clock); // antes de quem a usa: numa troca de usuário, ela esquece primeiro
        _profile = new ProfileViewModel(watcher, _model, _library, settings, images, clock);
        _collection = new CollectionViewModel(watcher, _library, settings, images, clock);
        _want = new WantViewModel(watcher, settings, images, () => _play.Session.IsPlaying, clock);
        _feed = new FeedViewModel(watcher, settings, images, clock);
        _sound = new(settings, player ?? new WindowsPlayer());
        _ = _sound.SweepAsync();
        _sound.Failed += () => Beep(); // o arquivo não tocou: a conquista não passa em silêncio
        // Tela menor que o tamanho padrão (ex.: 720p): cabe na área livre, sem ficar atrás da barra de tarefas.
        (Width, Height) = (Math.Min(Width, SystemParameters.WorkArea.Width), Math.Min(Height, SystemParameters.WorkArea.Height));
        ShowLast();
        RestorePosition();
        ApplyWidths();
        PlayArea.Attach(_play, _model, settings);
        (PlayArea.ChooseRequested, PlayArea.ListRequested, PlayArea.FullRequested, PlayArea.CommentsRequested, PlayArea.SettingsRequested) = (Choose, () => ShowPlay(false), ToggleFull, OpenComments, OpenSettings);
        PlayArea.ShadeRequested = on => HeaderShade.Visibility = FooterShade.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        PlayArea.OptionsClosed = () => OptionsButton.Focus();
        ProfileArea.Attach(_profile, _model, settings);
        (ProfileArea.ChooseRequested, ProfileArea.OptionsClosed, ProfileArea.KeyboardRequested) = (Choose, () => OptionsButton.Focus(), () => TakeKeyboard());
        ProfileArea.RefreshRequested = () => _ = RefreshAllAsync(); // pontos e posição vêm com a atividade, e não com o perfil
        CollectionArea.Attach(_collection, _model);
        (CollectionArea.ChooseRequested, CollectionArea.OptionsClosed) = (Choose, () => OptionsButton.Focus());
        WantArea.Attach(_want, _model);
        (WantArea.SwitchRequested, WantArea.OptionsClosed) = (() => { ShowProfile(true); ProfileArea.OpenSwitch(); }, () => OptionsButton.Focus());
        FeedArea.Attach(_feed, _model);
        FeedArea.OptionsClosed = () => OptionsButton.Focus();
        _model.Refreshed += NameUser;
        NameUser();
        _play.Changed += ShowClock;
        _model.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(MainViewModel.Status)) ShowClock(); };
        _model.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(MainViewModel.Sound) && !settings.Data.Sound) _sound.Stop(); };
        ShowClock();
        ShowFullButton();
        // quem estava com a lista aberta e começou a jogar vai querer ver de longe; se estiver mexendo na janela, não
        _play.Started += () => { if (settings.Data.Play.AutoOpen && !InUse()) ShowPlay(true); };
        _model.Comments.PropertyChanged += (_, _) => { if (_commentsShown != _model.Comments.IsOpen) ApplyWidths(); };
        _model.Celebrate += Celebrate;
        var masteredGame = 0;
        watcher.Mastered += mastery =>
        {
            masteredGame = watcher.Game!.Id;
            _model.HideBanner(); // a comemoração toma o lugar da faixa
            if (!PlayArea.IsVisible) MasteryArea.Show(mastery); // em Jogando, ela já ocupa a tela
        };
        watcher.Changed += () => { if (watcher.Game?.Id != masteredGame) MasteryArea.Hide(); };
        watcher.Switched += () => { MasteryArea.Hide(); PlayArea.CloseMoments(); };
        Lang.Changed += MasteryArea.Relabel;
        Theme.Changed += ArrangeHeader;
        watcher.AuthFailed += () => LogoutRequested?.Invoke("keyRevoked");
        _bannerTimer.Tick += (_, _) => { _bannerTimer.Stop(); _model.HideBanner(); };
        _tick.Tick += async (_, _) =>
        {
            _model.UpdateCountdown();
            _play.Tick();
            PlayArea.Tick();
            _want.Tick();
            _feed.Tick();
            _guard.Hold(settings.Data.Play.KeepAwake && PlayArea.IsVisible && !IsDown && _play.Session.IsPlaying);
            await _watcher.TickAsync();
        };
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)!.AddHook(OnMessage);
        // um botão clicado pede o teclado, e isso ativaria a janela; com ela já ativa (Alt+Tab, barra de título), pode
        PreviewGotKeyboardFocus += (_, e) => { if (LeavesFocus && !IsActive) e.Handled = true; };
        Loaded += async (_, _) =>
        {
            if (settings.Data.Play is { FullScreen: true, Open: true }) SetFull(true);
            _tick.Start();
            await _watcher.TickAsync();
        };
    }

    // ---------- as telas ----------

    /// <summary>A menor janela que cada tela aceita.</summary>
    static readonly Size ListLeast = new(1120, 600), PlayLeast = new(420, 240), WantLeast = new(500, 620), ProfileLeast = new(500, 480);
    Size? _small; // o tamanho da janela antes de abrir uma tela que precisou de mais lugar

    internal PlayViewModel Play => _play;
    internal ProfileViewModel UserProfile => _profile;
    internal CollectionViewModel Collection => _collection;
    internal WantViewModel Want => _want;
    internal FeedViewModel Feed => _feed;

    internal void ShowPlay(bool open) => ShowTab(open ? PlayArea : Home);
    internal void ShowWant() => ShowTab(WantArea);
    /// <summary>A aba usada por último.</summary>
    void ShowLast() => ShowTab(_settings.Data switch { { Feed.Open: true } => FeedArea, { Want.Open: true } => WantArea, { Collection.Open: true } => CollectionArea, { Play.Open: true } => PlayArea, _ => Home });

    void ShowTab(FrameworkElement area)
    {
        Fit(area == Home ? ListLeast : area == PlayArea ? PlayLeast : WantLeast);
        Put(area);
        var data = _settings.Data;
        var open = (area == PlayArea, area == CollectionArea, area == WantArea, area == FeedArea);
        if ((data.Play.Open, data.Collection.Open, data.Want.Open, data.Feed.Open) == open) return;
        (data.Play.Open, data.Collection.Open, data.Want.Open, data.Feed.Open) = open;
        _settings.Save();
    }

    /// <summary>Uma tela que precisa de mais lugar faz a janela crescer. Ela volta ao tamanho de antes na primeira tela que o aceita.</summary>
    void Fit(Size least)
    {
        var normal = WindowState == WindowState.Normal;
        if (normal && ActualWidth > 0 && (ActualWidth < least.Width || ActualHeight < least.Height)) _small ??= new(ActualWidth, ActualHeight);
        (MinWidth, MinHeight) = (least.Width, least.Height);
        if (normal && _small is { } small && small.Width >= least.Width && small.Height >= least.Height) (Width, Height, _small) = (small.Width, small.Height, null);
    }

    /// <summary>O perfil fica no lugar da aba, com a barra e o rodapé de sempre. Fechar volta à aba de antes.</summary>
    internal void ShowProfile(bool open)
    {
        if (open == ProfileArea.IsVisible) return;
        if (!open) { ShowLast(); return; }
        Fit(ProfileLeast);
        Put(ProfileArea);
    }

    /// <summary>O que fica entre a barra e o rodapé, que são os mesmos.</summary>
    void Put(FrameworkElement area)
    {
        foreach (var one in new FrameworkElement[] { PlayArea, Home, CollectionArea, WantArea, FeedArea, ProfileArea }) one.Visibility = one == area ? Visibility.Visible : Visibility.Collapsed;
        var (play, list, profile) = (area == PlayArea, area == Home, area == ProfileArea);
        Notices.Visibility = play ? Visibility.Collapsed : Visibility.Visible;
        (TabPlay.IsChecked, TabList.IsChecked, TabCollection.IsChecked, TabWant.IsChecked, TabFeed.IsChecked) = (play, list, area == CollectionArea, area == WantArea, area == FeedArea);
        if (profile) UserArea.SetResourceReference(BackgroundProperty, "Card"); else UserArea.ClearValue(BackgroundProperty);
        // o que não vale na aba aberta fica apagado, em vez de sair do lugar
        (OptionsButton.IsEnabled, HideUnlockedBox.IsEnabled) = (!list, list);
        if (list) HideUnlockedBox.ClearValue(ToolTipProperty); else HideUnlockedBox.SetResourceReference(ToolTipProperty, "T_onlyList");
        (_play.IsOpen, _profile.IsOpen, _collection.IsOpen, _want.IsOpen, _feed.IsOpen) = (play, profile, area == CollectionArea, area == WantArea, area == FeedArea && !IsDown);
        _watcher.Frequent = play; // olhar as outras telas não é jogar
        ArrangeHeader();
    }

    void User_Click(object sender, RoutedEventArgs e) => ShowProfile(!ProfileArea.IsVisible);
    void NameUser() => System.Windows.Automation.AutomationProperties.SetName(UserArea, Lang.T("profileOf", _model.UserName));

    void Tab_Click(object sender, RoutedEventArgs e) => ShowTab(sender == TabPlay ? PlayArea : sender == TabCollection ? CollectionArea : sender == TabWant ? WantArea : sender == TabFeed ? FeedArea : Home);

    void Whole_SizeChanged(object sender, SizeChangedEventArgs e) => ArrangeHeader();

    /// <summary>O tempo de jogo ou, se algo deu errado com o site, o que houve.</summary>
    void ShowClock()
    {
        var (status, played) = (_model.Status, _play.Played);
        Clock.Text = status != "" ? status : played > TimeSpan.Zero && _play.Game != null ? Lang.T("playedSoFar", PlayViewModel.Span(played)) : "";
        Clock.ToolTip = status != "" ? status : null; // numa janela estreita, o aviso pode não caber
        Clock.SetResourceReference(ForegroundProperty, status != "" ? "Gold" : "ClockInk");
    }

    void PlayOptions_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileArea.IsVisible) ProfileArea.ToggleOptions();
        else if (CollectionArea.IsVisible) CollectionArea.ToggleOptions();
        else if (WantArea.IsVisible) WantArea.ToggleOptions();
        else if (FeedArea.IsVisible) FeedArea.ToggleOptions();
        else if (PlayArea.OptionsOpen) PlayArea.HideOptions();
        else PlayArea.OpenOptions();
    }
    void Full_Click(object sender, RoutedEventArgs e) => ToggleFull();

    void ShowFullButton()
    {
        FullGlyph.Data = (System.Windows.Media.Geometry)FindResource(IsFull ? "WindowIcon" : "FullIcon");
        FullText.SetResourceReference(TextBlock.TextProperty, IsFull ? "T_leaveFullShort" : "T_enterFullShort");
        FullButton.SetResourceReference(ToolTipProperty, IsFull ? "T_leaveFull" : "T_enterFull");
        FullButton.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, IsFull ? "T_leaveFull" : "T_enterFull");
    }

    /// <summary>
    /// A barra do alto e o rodapé são os mesmos em todas as abas. Numa janela estreita, o progresso e as opções vão para uma linha própria e os botões ficam só com o ícone.
    /// Numa pequena demais para ela, que só Jogando aceita, a conquista fica com tudo.
    /// </summary>
    void ArrangeHeader()
    {
        var (width, height) = (Whole.ActualWidth, Whole.ActualHeight);
        if (width < 1 || height < 1) return;
        var narrow = width < 900;
        foreach (var (button, text, tip) in new[] { (ChooseButton, ChooseText, "chooseGame"), (RefreshButton, RefreshLabel, "refresh"), (SettingsButton, SettingsText, "settings") })
        {
            text.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            if (narrow) button.SetResourceReference(ToolTipProperty, "T_" + tip); else button.ClearValue(ToolTipProperty);
        }
        // cinco abas numa janela estreita: mais juntas, e fora do centro, porque à esquerda há um botão a mais do que à direita
        var (tight, pad) = (width < 640, width < 520 ? 5 : width < 640 ? 7 : 14);
        Screens.Margin = new(tight ? 40 : 0, 0, 0, 0);
        foreach (RadioButton tab in Screens.Children) (tab.Padding, tab.FontSize, tab.Margin) = (new(pad, 0, pad, 0), tight ? 13 : 14, new(0, 0, tab == TabFeed ? 0 : tight ? 2 : 4, 0));
        Grid.SetRow(ProgressArea, narrow ? 1 : 0);
        Grid.SetColumn(ProgressArea, narrow ? 0 : 2);
        Grid.SetColumnSpan(ProgressArea, narrow ? 4 : 1);
        ProgressArea.Margin = narrow ? new(0, 10, 0, 0) : new(4, 0, 18, 0);
        ProgressColumn.Width = new(narrow ? 0 : 3, GridUnitType.Star);
        UserWords.MaxWidth = narrow ? 120 : 200;
        // no tema do site, o console vira uma etiqueta; estreita, ela tiraria o lugar do texto ao lado, e os dois voltam a ficar um embaixo do outro
        var pill = Skin.Now.IsSite && !narrow;
        DockPanel.SetDock(ConsolePill, pill ? Dock.Left : Dock.Top);
        (ConsolePill.BorderThickness, ConsolePill.Padding, ConsolePill.Margin) = pill ? (new Thickness(1), new Thickness(10, 1, 10, 2), new Thickness(0, 5, 9, 0)) : default;
        if (pill) ConsolePill.SetResourceReference(BackgroundProperty, "PillBack"); else ConsolePill.Background = null;
        PresenceText.Margin = new(0, pill ? 5 : 0, 0, 0);
        HideUnlockedBox.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible; // a Lista nunca é tão estreita, e ele só vale nela
        Grid.SetRow(Options, narrow ? 0 : 1);
        Grid.SetColumn(Options, narrow ? 0 : 2);
        Grid.SetColumnSpan(Options, narrow ? 4 : 1);
        OptionsText.Visibility = FullText.Visibility = width < 1280 ? Visibility.Collapsed : Visibility.Visible; // o que aparece já está na dica
        OptionsButton.SetResourceReference(ToolTipProperty, !OptionsButton.IsEnabled ? "T_onlyPlay" : "T_playOptions");
        // a altura da barra e do rodapé em cada caso, para a conta não depender de eles estarem à vista
        PlayArea.Small = PlayView.IsSmall(width, height - (narrow ? 165 + 76 : (Compact ? 115 : 130) + 43));
        Header.Visibility = Footer.Visibility = PlayArea.IsVisible && PlayArea.Small ? Visibility.Collapsed : Visibility.Visible;
    }

    void OpenComments(AchievementItem item)
    {
        ShowPlay(false);
        _ = _model.Comments.OpenAsync(item);
    }

    // ---------- tela cheia ----------

    WindowState _before;

    internal bool IsFull => WindowStyle == WindowStyle.None;
    void ToggleFull() => SetFull(!IsFull);

    /// <summary>Ocupa o monitor em que a janela está, sem barra de título nem de tarefas.</summary>
    internal void SetFull(bool full)
    {
        if (full == IsFull) return;
        var (mine, front) = (new WindowInteropHelper(this).Handle, GetForegroundWindow());
        if (full)
        {
            _before = WindowState;
            WindowState = WindowState.Normal; // já maximizada, o Windows não cobriria a barra de tarefas
            (WindowStyle, ResizeMode) = (WindowStyle.None, ResizeMode.NoResize);
            Maximize();
        }
        else
        {
            (WindowStyle, ResizeMode) = (WindowStyle.SingleBorderWindow, ResizeMode.CanResize);
            WindowState = _before;
        }
        PlayArea.ShowFull(full);
        ShowFullButton();
        // maximizar ativa a janela: se foi um clique durante o jogo, devolve o foco a ele
        if (LeavesFocus && front != 0 && front != mine && GetForegroundWindow() == mine) SetForegroundWindow(front);
    }

    /// <summary>Os testes trocam: maximizar traria a janela para a tela da pessoa.</summary>
    internal Action Maximize;
    /// <summary>A pessoa está mexendo nesta janela. Os testes trocam: o Windows ativa uma janela qualquer quando outra fecha.</summary>
    internal Func<bool> InUse;
    /// <summary>A pessoa vai digitar aqui. Os testes trocam: tomaria o teclado de quem usa o computador.</summary>
    internal Action TakeKeyboard;
    /// <summary>O som do Windows. Os testes trocam, para não fazer barulho.</summary>
    internal Action Beep = SystemSounds.Asterisk.Play;

    /// <summary>Em Jogando, no Mural e no perfil, o emulador continua com o teclado e o controle, a não ser que a pessoa vá digitar.</summary>
    bool LeavesFocus => (PlayArea.IsVisible || FeedArea.IsVisible || ProfileArea.IsVisible && !ProfileArea.IsTyping) && _settings.Data.Play.KeepFocus;

    /// <summary>Um clique em Jogando não ativa a janela.</summary>
    nint OnMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int MouseActivate = 0x0021, NoActivate = 3, Client = 1;
        if (message != MouseActivate || (lParam & 0xFFFF) != Client || !LeavesFocus) return 0;
        handled = true;
        return NoActivate;
    }

    // ---------- minimizar ----------

    WindowState _shown; // como estava antes de minimizar
    ITray? _tray;

    /// <summary>Os testes trocam: o ícone e a janela apareceriam para a pessoa.</summary>
    internal Func<ITray> NewTray = () => new TrayIcon();
    internal Action<bool> ShowNative;
    bool IsDown => WindowState == WindowState.Minimized;
    /// <summary>Fora da barra de tarefas, só com o ícone ao lado do relógio.</summary>
    internal bool InTray { get; private set; }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (IsDown) Dispatcher.InvokeAsync(ToTray); // depois de o Windows terminar de minimizar
        else
        {
            _shown = WindowState;
            LeaveTray();
        }
        _feed.IsOpen = FeedArea.IsVisible && !IsDown; // ninguém está vendo: não consulta
    }

    void ToTray()
    {
        if (!IsDown || InTray || !_settings.Data.ToTray) return;
        if (_tray == null)
        {
            _tray = NewTray();
            _tray.Opened += ComeBack;
            _tray.Exited += Close;
        }
        if (!_tray.Show("CasualNoMore")) return; // sem o ícone, não haveria como voltar: fica na barra de tarefas
        InTray = true;
        ShowNative(false); // para o WPF, ela continua só minimizada: as telas não se refazem
    }

    void LeaveTray()
    {
        if (!InTray) return;
        InTray = false;
        _tray!.Hide();
        ShowNative(true);
    }

    void ComeBack()
    {
        WindowState = _shown;
        Activate();
    }

    // ---------- largura das áreas ----------

    const double MinLists = 280 + 16 + 320, MinComments = 280;

    bool _commentsShown;

    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(MainWindow));

    /// <summary>Pouca altura (tela de 720p): cartões fixados menores.</summary>
    public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

    void ApplyWidths()
    {
        MissableColumn.Width = new(_settings.Data.ListSplit, GridUnitType.Star);
        RowsColumn.Width = new(1 - _settings.Data.ListSplit, GridUnitType.Star);
        var open = _commentsShown = _model.Comments.IsOpen;
        SideSplitter.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        // A largura escolhida fica salva mesmo quando a janela não a comporta no momento.
        var room = Math.Max(MinComments, Body.ActualWidth - MinLists - SideSplitter.Width);
        SideColumn.MinWidth = open ? MinComments : 0;
        SideColumn.MaxWidth = open ? room : 0;
        SideColumn.Width = new(open ? Math.Clamp(_settings.Data.CommentsWidth, MinComments, room) : 0);
    }

    void Splitter_Moved(object sender, RoutedEventArgs e)
    {
        UpdateLayout(); // o último movimento ainda pode não ter sido aplicado
        if (sender == SideSplitter) _settings.Data.CommentsWidth = SideColumn.ActualWidth;
        else _settings.Data.ListSplit = MissableColumn.ActualWidth / (MissableColumn.ActualWidth + RowsColumn.ActualWidth);
        _settings.Save();
    }

    void Splitter_Reset(object sender, RoutedEventArgs e)
    {
        if (sender == SideSplitter) _settings.Data.CommentsWidth = Settings.DefaultComments;
        else _settings.Data.ListSplit = Settings.DefaultSplit;
        _settings.Save();
        ApplyWidths();
    }

    void Body_SizeChanged(object sender, SizeChangedEventArgs e) => ApplyWidths();

    void Lists_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PinnedCards.Tag = Math.Clamp((int)(Lists.ActualWidth / 330), 1, 3);
        PinnedScroll.MaxHeight = Compact ? 138 : Math.Clamp(Lists.ActualHeight * 0.36, 150, 236);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        var compact = ActualHeight < 780;
        if (compact == Compact) return;
        Compact = compact;
        // Aperta as margens para sobrar altura para as listas.
        GameBar.Padding = new(20, compact ? 6 : 10, 20, compact ? 6 : 10);
        GameIconBox.Width = GameIconBox.Height = compact ? 56 : 64;
        Body.Margin = new(20, compact ? 10 : 16, 20, compact ? 10 : 16);
        PinnedArea.Padding = new(compact ? 10 : 14);
        PinnedArea.Margin = new(0, 0, 0, compact ? 10 : 16);
        MissableArea.Padding = RowsArea.Padding = compact ? new(10, 8, 4, 10) : new(14, 14, 4, 14);
    }

    /// <summary>Lista estreita: o filtro desce para a linha de baixo.</summary>
    void RowsArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = RowsArea.ActualWidth < 480;
        Grid.SetRow(FilterArea, narrow ? 1 : 0);
        Grid.SetColumn(FilterArea, narrow ? 0 : 1);
        Grid.SetColumnSpan(FilterArea, narrow ? 2 : 1);
        FilterArea.Margin = new(0, narrow ? 8 : 0, 0, 0);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.F11) ToggleFull();
        else if (e.Key != Key.Escape) return;
        else if (PlayArea.IsVisible && PlayArea.OptionsOpen) PlayArea.HideOptions();
        else if (ProfileArea.IsVisible) { if (!ProfileArea.CloseTop()) ShowProfile(false); }
        else if (CollectionArea.IsVisible && CollectionArea.CloseTop()) { }
        else if (WantArea.IsVisible && WantArea.CloseTop()) { }
        else if (FeedArea.IsVisible && FeedArea.CloseTop()) { }
        else if (Home.IsVisible && _model.Comments.IsOpen) _model.Comments.Close();
        else if (IsFull) SetFull(false);
        else return;
        e.Handled = true;
    }

    void ClearPins_Click(object sender, RoutedEventArgs e) => _model.ClearPins();
    void UndoClear_Click(object sender, RoutedEventArgs e) => _model.UndoClearPins();

    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAllAsync();

    /// <summary>O jogo, o perfil e o que a tela aberta mostra.</summary>
    async Task RefreshAllAsync()
    {
        if (ProfileArea.IsVisible) _ = _profile.LoadAsync(true);
        if (CollectionArea.IsVisible) _ = _collection.RefreshAsync();
        if (WantArea.IsVisible) _ = _want.LoadAsync(true); // a lista; os dados de cada jogo têm botões próprios
        if (FeedArea.IsVisible) _ = _feed.RefreshAsync();
        await _model.RefreshNowAsync();
    }

    void Choose_Click(object sender, RoutedEventArgs e) => Choose();

    async void Choose()
    {
        var picker = new GameWindow(_watcher.Api, _settings, _images) { Owner = this };
        if (picker.ShowDialog() == true) await _model.TrackAsync(picker.GameId);
    }

    void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    /// <summary>O mesmo menu, na Lista e em Jogando.</summary>
    void OpenSettings()
    {
        var window = new SettingsWindow(_settings, _sound) { Owner = this };
        window.ShowDialog();
        if (window.LogoutRequested) LogoutRequested?.Invoke(null);
        else if (window.ResetRequested) ResetRequested?.Invoke();
    }

    void Celebrate()
    {
        _bannerTimer.Stop();
        _bannerTimer.Start();
        if (_settings.Data.Sound) { if (_sound.Has) _sound.Play(trying: false); else Beep(); }
        if (IsActive) return;
        if (InTray) { _tray!.Say(_model.Banner); return; } // não há botão na barra de tarefas para piscar
        var info = new FlashInfo
        {
            Size = (uint)Marshal.SizeOf<FlashInfo>(), Window = new WindowInteropHelper(this).Handle,
            Flags = 2 | 12, Count = 5, // barra de tarefas, até a janela receber foco
        };
        FlashWindowEx(ref info);
    }

    void RestorePosition()
    {
        if (_settings.Data.Bounds is not [var left, var top, var width, var height]) return;
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        // Ignora a posição se o monitor em que a janela estava não existe mais.
        if (!screen.Contains(new Point(left + 100, top + 20)) || width < MinWidth || height < MinHeight) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Left, Top, Width, Height) = (left, top, width, height);
        if (_settings.Data.Maximized) WindowState = WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _watcher.Stop();
        _tick.Stop();
        _bannerTimer.Stop();
        _sound.Stop();
        PlayArea.Detach();
        _play.Dispose();
        ProfileArea.Detach();
        _profile.Dispose();
        CollectionArea.Detach();
        _collection.Dispose();
        _library.Dispose();
        WantArea.Detach();
        _want.Dispose();
        FeedArea.Detach();
        _feed.Dispose();
        _model.Refreshed -= NameUser;
        _guard.Dispose();
        _tray?.Dispose();
        Lang.Changed -= MasteryArea.Relabel;
        Theme.Changed -= ArrangeHeader;
        MasteryArea.Hide();
        _model.Detach();
        if (RestoreBounds is { IsEmpty: false } b) _settings.Data.Bounds = [b.Left, b.Top, b.Width, b.Height];
        _settings.Data.Maximized = (IsFull ? _before : IsDown ? _shown : WindowState) == WindowState.Maximized;
        _settings.Save();
        base.OnClosing(e);
    }

    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ShowWindow(nint window, int how);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);

    [StructLayout(LayoutKind.Sequential)]
    struct FlashInfo { public uint Size; public nint Window; public uint Flags, Count, Timeout; }

    [DllImport("user32.dll")]
    static extern bool FlashWindowEx(ref FlashInfo info);
}
