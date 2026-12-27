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
    readonly StreamController _stream;
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly DispatcherTimer _bannerTimer = new() { Interval = TimeSpan.FromSeconds(12) };

    /// <summary>Pede para voltar à tela de entrada, com uma mensagem opcional.</summary>
    public event Action<string?>? LogoutRequested;

    public MainWindow(Watcher watcher, Settings settings, ImageCache images)
    {
        (_watcher, _settings, _images) = (watcher, settings, images);
        InitializeComponent();
        Theme.Attach(this);
        DataContext = _model = new MainViewModel(watcher, settings, images);
        StreamButton.DataContext = _stream = new StreamController(watcher, _model, settings, images);
        // Tela menor que o tamanho padrão (ex.: 720p): cabe na área livre, sem ficar atrás da barra de tarefas.
        (Width, Height) = (Math.Min(Width, SystemParameters.WorkArea.Width), Math.Min(Height, SystemParameters.WorkArea.Height));
        RestorePosition();
        ApplyWidths();
        _model.Comments.PropertyChanged += (_, _) => { if (_side != Current) ApplyWidths(); };
        StreamArea.Attach(_stream);
        StreamArea.CloseRequested += () => ShowStream(false);
        _model.Celebrate += Celebrate;
        var masteredGame = 0;
        watcher.Mastered += mastery =>
        {
            masteredGame = watcher.Game!.Id;
            _model.HideBanner(); // a comemoração toma o lugar da faixa
            MasteryArea.Show(mastery, _settings.Data.Stream.Crown);
        };
        watcher.Changed += () => { if (watcher.Game?.Id != masteredGame) MasteryArea.Hide(); };
        Lang.Changed += MasteryArea.Relabel;
        watcher.AuthFailed += () => LogoutRequested?.Invoke("keyRevoked");
        _bannerTimer.Tick += (_, _) => { _bannerTimer.Stop(); _model.HideBanner(); };
        _tick.Tick += async (_, _) =>
        {
            _model.UpdateCountdown();
            await _watcher.TickAsync();
        };
        Loaded += async (_, _) => { _tick.Start(); await _watcher.TickAsync(); };
    }

    // ---------- largura das áreas ----------

    const double MinLists = 280 + 16 + 320, MinComments = 280, MinStream = 400;

    /// <summary>O que ocupa a coluna da direita. Os comentários têm a vez; ao fechá-los, o modo streamer volta.</summary>
    enum Side { None, Comments, Stream }
    Side _side;
    bool _streamOpen;
    Side Current => _model.Comments.IsOpen ? Side.Comments : _streamOpen ? Side.Stream : Side.None;

    internal StreamController Stream => _stream;

    internal void ShowStream(bool open)
    {
        _streamOpen = open;
        if (open) _model.Comments.Close();
        ApplyWidths();
    }

    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(MainWindow));

    /// <summary>Pouca altura (tela de 720p): cartões fixados menores.</summary>
    public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

    void ApplyWidths()
    {
        MissableColumn.Width = new(_settings.Data.ListSplit, GridUnitType.Star);
        RowsColumn.Width = new(1 - _settings.Data.ListSplit, GridUnitType.Star);
        _side = Current;
        var open = _side != Side.None;
        SideSplitter.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        StreamArea.Visibility = _side == Side.Stream ? Visibility.Visible : Visibility.Collapsed;
        var (min, wanted) = _side == Side.Stream ? (MinStream, _settings.Data.StreamWidth) : (MinComments, _settings.Data.CommentsWidth);
        // A largura escolhida fica salva mesmo quando a janela não a comporta no momento.
        var room = Math.Max(min, Body.ActualWidth - MinLists - SideSplitter.Width);
        SideColumn.MinWidth = open ? min : 0;
        SideColumn.MaxWidth = open ? room : 0;
        SideColumn.Width = new(open ? Math.Clamp(wanted, min, room) : 0);
    }

    void Splitter_Moved(object sender, RoutedEventArgs e)
    {
        UpdateLayout(); // o último movimento ainda pode não ter sido aplicado
        if (sender == SideSplitter && _side == Side.Stream) _settings.Data.StreamWidth = SideColumn.ActualWidth;
        else if (sender == SideSplitter) _settings.Data.CommentsWidth = SideColumn.ActualWidth;
        else _settings.Data.ListSplit = MissableColumn.ActualWidth / (MissableColumn.ActualWidth + RowsColumn.ActualWidth);
        _settings.Save();
    }

    void Splitter_Reset(object sender, RoutedEventArgs e)
    {
        if (sender == SideSplitter && _side == Side.Stream) _settings.Data.StreamWidth = Settings.DefaultStream;
        else if (sender == SideSplitter) _settings.Data.CommentsWidth = Settings.DefaultComments;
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
        Body.Margin = new(20, compact ? 10 : 16, 20, compact ? 6 : 10);
        Options.Margin = new(20, 0, 20, compact ? 5 : 10);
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
        if (e.Key != Key.Escape || _side == Side.None) return;
        if (_side == Side.Comments) _model.Comments.Close(); else ShowStream(false);
        e.Handled = true;
    }

    void ClearPins_Click(object sender, RoutedEventArgs e) => _model.ClearPins();
    void UndoClear_Click(object sender, RoutedEventArgs e) => _model.UndoClearPins();

    async void Refresh_Click(object sender, RoutedEventArgs e) => await _model.RefreshNowAsync();

    async void Choose_Click(object sender, RoutedEventArgs e)
    {
        var picker = new GameWindow(_watcher.Api, _settings, _images) { Owner = this };
        if (picker.ShowDialog() != true) return;
        _model.FollowCurrent = false;
        await _watcher.WatchAsync(picker.GameId);
    }

    // Com os comentários na frente, o botão traz o modo streamer de volta.
    void Stream_Click(object sender, RoutedEventArgs e) => ShowStream(_side != Side.Stream);

    void Settings_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow(_settings) { Owner = this };
        window.ShowDialog();
        if (window.LogoutRequested) LogoutRequested?.Invoke(null);
    }

    void Celebrate()
    {
        _bannerTimer.Stop();
        _bannerTimer.Start();
        if (_settings.Data.Sound) SystemSounds.Asterisk.Play();
        if (IsActive) return;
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
        StreamArea.Detach();
        Lang.Changed -= MasteryArea.Relabel;
        MasteryArea.Hide();
        _stream.Dispose();
        _model.Detach();
        if (RestoreBounds is { IsEmpty: false } b) _settings.Data.Bounds = [b.Left, b.Top, b.Width, b.Height];
        _settings.Data.Maximized = WindowState == WindowState.Maximized;
        _settings.Save();
        base.OnClosing(e);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct FlashInfo { public uint Size; public nint Window; public uint Flags, Count, Timeout; }

    [DllImport("user32.dll")]
    static extern bool FlashWindowEx(ref FlashInfo info);
}
