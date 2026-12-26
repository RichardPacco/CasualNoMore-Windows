using System.ComponentModel;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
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
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _bannerTimer = new() { Interval = TimeSpan.FromSeconds(12) };

    /// <summary>Pede para voltar à tela de entrada, com uma mensagem opcional.</summary>
    public event Action<string?>? LogoutRequested;

    public MainWindow(Watcher watcher, Settings settings, ImageCache images)
    {
        (_watcher, _settings, _images) = (watcher, settings, images);
        InitializeComponent();
        Theme.Attach(this);
        DataContext = _model = new MainViewModel(watcher, settings, images);
        RestorePosition();
        _model.Celebrate += Celebrate;
        watcher.AuthFailed += () => LogoutRequested?.Invoke("keyRevoked");
        _bannerTimer.Tick += (_, _) => { _bannerTimer.Stop(); _model.HideBanner(); };
        _tick.Tick += async (_, _) => await _watcher.TickAsync();
        Loaded += async (_, _) => { _tick.Start(); await _watcher.TickAsync(); };
    }

    /// <summary>Com os comentários abertos ou a janela pequena, menos fixadas por linha e sem tomar o lugar das listas.</summary>
    void Lists_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        PinnedCards.Tag = Math.Clamp((int)(Lists.ActualWidth / 330), 1, 3);
        PinnedScroll.MaxHeight = Math.Clamp(Lists.ActualHeight * 0.36, 150, 236);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Escape || !_model.Comments.IsOpen) return;
        _model.Comments.Close();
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

    void Settings_Click(object sender, RoutedEventArgs e)
    {
        var window = new SettingsWindow(_settings) { Owner = this };
        window.ShowDialog();
        _model.IntervalsChanged();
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
