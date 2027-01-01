using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace CasualNoMore;

/// <summary>Tudo vale na hora, como no app mobile: não há o que salvar ou cancelar.</summary>
public partial class SettingsWindow : Window
{
    readonly Settings _settings;
    readonly UnlockSound _sound;
    readonly List<Tile> _tiles, _siteTiles;
    bool _filling;

    public bool LogoutRequested { get; private set; }
    public bool ResetRequested { get; private set; }

    /// <summary>Miniatura de um fundo, do tema do app ou do tema do site.</summary>
    public sealed class Tile(string id, bool site = false) : Observable
    {
        public string Id => id;
        public string Label => Lang.T("bg_" + id);
        public string? Tip => id == "windows" ? Lang.T("windowsTip") : null;
        public Brush Back { get; } = id == "windows" ? Split(site) : Theme.Brush(Surface(id, site).Bg);
        public Brush Card { get; } = Theme.Brush(Surface(id, site).Card);
        public Brush Line { get; } = Theme.Brush(Surface(id, site).Line);
        public Brush Dot { get; private set; } = Brushes.Transparent;
        public bool Selected { get; private set; }

        static Palette.Surface Surface(string id, bool site) => site ? Palette.ResolveSite(id, false) : Palette.Resolve(id, false);

        /// <summary>Metade escura, metade clara.</summary>
        static Brush Split(bool site)
        {
            var (dark, light) = (Theme.Color(Surface("windows", site).Bg), Theme.Color(Surface("light", site).Bg));
            var brush = new LinearGradientBrush([new(dark, 0), new(dark, 0.5), new(light, 0.5), new(light, 1)], new(0, 0), new(1, 1));
            brush.Freeze();
            return brush;
        }

        public void Update(string accent, string background)
        {
            // a cor de destaque como ela fica neste fundo (no claro ela escurece)
            Dot = Theme.Brush(site ? Palette.BuildSite(Surface(id, true))["Accent"] : Palette.Accent(accent, Surface(id, false).Light));
            Selected = background == id;
            Raise("");
        }
    }

    public SettingsWindow(Settings settings, UnlockSound sound)
    {
        (_settings, _sound) = (settings, sound);
        InitializeComponent();
        Theme.Attach(this);
        OnScreen.Keep(this);
        MaxHeight = SystemParameters.WorkArea.Height;
        Languages.Settings = settings;
        Tiles.ItemsSource = _tiles = Palette.Backgrounds.Select(b => b.Id).Prepend(Palette.DefaultBackground).Select(id => new Tile(id)).ToList();
        SiteTiles.ItemsSource = _siteTiles = Palette.SiteBackgrounds.Select(b => b.Id).Prepend(Palette.DefaultBackground).Select(id => new Tile(id, site: true)).ToList();
        ShowScheme();
        ShowIntervals();
        TraySwitch.IsChecked = settings.Data.ToTray;
        ShowSound();
        sound.Changed += ShowSound;
        Theme.Changed += ShowScheme;
        Lang.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            sound.Changed -= ShowSound;
            if (sound.Trying) sound.Stop(); // o botão de parar sumiu da vista; o de uma conquista continua
            Theme.Changed -= ShowScheme;
            Lang.Changed -= OnLanguageChanged;
            _settings.Save();
        };
    }

    void OnLanguageChanged()
    {
        ShowScheme();
        ShowIntervals();
        ShowSound();
    }

    // ---------- aparência ----------

    void ShowScheme()
    {
        _filling = true;
        var (accent, background) = (_settings.Data.Accent, _settings.Data.Background);
        var light = Theme.IsLight;
        var site = _settings.Data.Skin == Skin.Site;
        (SkinApp.IsChecked, SkinSite.IsChecked) = (!site, site);
        (AppColors.Visibility, SiteColors.Visibility) = site ? (Visibility.Collapsed, Visibility.Visible) : (Visibility.Visible, Visibility.Collapsed);
        White.IsChecked = accent == "white";
        White.Background = Theme.Brush(Palette.Accent("white", light));
        System.Windows.Automation.AutomationProperties.SetName(White, Lang.T(light ? "accentBlack" : "accentWhite"));
        HueBar.Tag = accent == "white" ? "none" : null;
        if (Palette.HueOf(accent) is { } hue) HueBar.Value = hue;
        var stops = Enumerable.Range(0, 37).Select(i => new GradientStop(Theme.Color(Palette.Hue(i * 359 / 36, light)), i / 36.0));
        HueBar.Background = new LinearGradientBrush(new GradientStopCollection(stops), 0);
        AccentName.Text = Lang.T(accent != "white" ? "accentCustom" : light ? "accentBlack" : "accentWhite");
        foreach (var tile in _tiles) tile.Update(accent, background);
        foreach (var tile in _siteTiles) tile.Update(accent, _settings.Data.SiteBackground);
        RestoreColors.Visibility = accent == Palette.DefaultAccent && background == Palette.DefaultBackground
            ? Visibility.Hidden : Visibility.Visible;
        _filling = false;
    }

    internal void Pick(string? accent = null, string? background = null, string? skin = null, string? siteBackground = null)
    {
        _settings.Data.Skin = skin ?? _settings.Data.Skin;
        _settings.Data.SiteBackground = siteBackground ?? _settings.Data.SiteBackground;
        _settings.Data.Accent = accent ?? _settings.Data.Accent;
        _settings.Data.Background = background ?? _settings.Data.Background;
        Theme.Sync();
        ShowScheme();
    }

    void SkinApp_Click(object sender, RoutedEventArgs e) => Pick(skin: Skin.App);
    void SkinSite_Click(object sender, RoutedEventArgs e) => Pick(skin: Skin.Site);
    void SiteTile_Click(object sender, RoutedEventArgs e) => Pick(siteBackground: ((Tile)((FrameworkElement)sender).DataContext).Id);

    void White_Click(object sender, RoutedEventArgs e) => Pick(accent: "white");

    void Tile_Click(object sender, RoutedEventArgs e) => Pick(background: ((Tile)((FrameworkElement)sender).DataContext).Id);

    void RestoreColors_Click(object sender, RoutedEventArgs e) => Pick(Palette.DefaultAccent, Palette.DefaultBackground);

    void Hue_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_filling && _settings != null) Pick(accent: ((int)Math.Round(e.NewValue)).ToString());
    }

    void Hue_Down(object sender, MouseButtonEventArgs e)
    {
        HueBar.Focus();
        HueBar.CaptureMouse();
        PickHueAt(e.GetPosition(HueBar).X);
        e.Handled = true;
    }

    void Hue_Move(object sender, MouseEventArgs e)
    {
        if (HueBar.IsMouseCaptured) PickHueAt(e.GetPosition(HueBar).X);
    }

    void Hue_Up(object sender, MouseButtonEventArgs e) => HueBar.ReleaseMouseCapture();

    internal void PickHueAt(double x)
    {
        const double thumb = 36; // o marcador anda só na parte útil
        var hue = Math.Round(Math.Clamp((x - thumb / 2) / Math.Max(1, HueBar.ActualWidth - thumb), 0, 1) * 359);
        Pick(accent: ((int)hue).ToString());
    }

    // ---------- tempo de atualização ----------

    void ShowIntervals()
    {
        _filling = true;
        var data = _settings.Data;
        Fill(UnlockBox, data.UnlockSeconds, 1, 2, 3, 5, 10, 15, 20, 30);
        Fill(ProfileBox, data.ProfileSeconds, 15, 30, 60, 120, 300);
        Fill(FullBox, data.FullSeconds, 60, 120, 300, 600, 900, 1800);
        RestoreTimes.Visibility = (data.UnlockSeconds, data.ProfileSeconds, data.FullSeconds)
            == (Settings.DefaultUnlock, Settings.DefaultProfile, Settings.DefaultFull) ? Visibility.Hidden : Visibility.Visible;
        _filling = false;
    }

    static void Fill(ComboBox box, int value, params int[] presets)
    {
        box.ItemsSource = null; // o mesmo tempo em outro idioma é igual para a caixa, e ela manteria o texto antigo
        box.ItemsSource = Interval.Options(value, presets);
        box.SelectedItem = new Interval(value);
    }

    void Interval_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || ((ComboBox)sender).SelectedItem is not Interval { Seconds: var seconds }) return;
        if (sender == UnlockBox) _settings.Data.UnlockSeconds = seconds;
        else if (sender == ProfileBox) _settings.Data.ProfileSeconds = seconds;
        else _settings.Data.FullSeconds = seconds;
        _settings.Save();
        ShowIntervals();
    }

    void RestoreTimes_Click(object sender, RoutedEventArgs e)
    {
        (_settings.Data.UnlockSeconds, _settings.Data.ProfileSeconds, _settings.Data.FullSeconds) =
            (Settings.DefaultUnlock, Settings.DefaultProfile, Settings.DefaultFull);
        _settings.Save();
        ShowIntervals();
    }

    void Tray_Click(object sender, RoutedEventArgs e)
    {
        _settings.Data.ToTray = TraySwitch.IsChecked == true;
        _settings.Save();
    }

    // ---------- som da conquista ----------

    void ShowSound()
    {
        _filling = true;
        static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        SoundName.Text = _sound.Has ? _sound.Name : Lang.T("windowsSound");
        SoundName.ToolTip = _sound.Has ? _sound.Name : null;
        SoundLevel.Visibility = SoundPlay.Visibility = SoundRemove.Visibility = Show(_sound.Has);
        SoundPlay.Content = Lang.T(_sound.Playing ? "stop" : "listen");
        SoundPick.Content = Lang.T(_sound.Has ? "change" : "soundPick");
        SoundBar.Value = _sound.Volume;
        SoundPercent.Text = $"{_sound.Volume}%";
        SoundNote.Text = _sound.Problem != "" ? Lang.T(_sound.Problem) : _sound.Has && !_settings.Data.Sound ? Lang.T("soundIsOff") : "";
        SoundNote.SetResourceReference(ForegroundProperty, _sound.Problem != "" ? "Danger" : "Soft");
        SoundNote.Visibility = Show(SoundNote.Text != "");
        _filling = false;
    }

    void SoundPick_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = Lang.T("unlockSound"), Filter = $"{Lang.T("soundFiles")}|{string.Join(";", UnlockSound.Types.Select(t => "*." + t))}" };
        if (picker.ShowDialog(this) == true) _ = _sound.UseAsync(picker.FileName);
    }

    void SoundPlay_Click(object sender, RoutedEventArgs e) { if (_sound.Playing) _sound.Stop(); else _sound.Play(trying: true); }

    void SoundRemove_Click(object sender, RoutedEventArgs e)
    {
        _ = _sound.ClearAsync();
        SoundPick.Focus(); // este botão sumiu
    }

    void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_filling || SoundPercent == null) return; // a janela ainda está sendo montada
        _sound.Volume = (int)Math.Round(e.NewValue);
        SoundPercent.Text = $"{_sound.Volume}%";
    }

    // ---------- limpar o app ----------

    /// <summary>Não dá para desfazer: o primeiro clique só pergunta, no lugar dos outros botões.</summary>
    void Reset_Click(object sender, RoutedEventArgs e) => AskReset(true);
    void ResetCancel_Click(object sender, RoutedEventArgs e) => AskReset(false);

    void AskReset(bool ask)
    {
        (Actions.Visibility, Sure.Visibility) = ask ? (Visibility.Collapsed, Visibility.Visible) : (Visibility.Visible, Visibility.Collapsed);
        UpdateLayout();
        (ask ? ResetCancel : ResetButton).Focus(); // um Enter sem querer não apaga nada
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape || !Sure.IsVisible) return;
        e.Handled = true; // Esc desiste da pergunta, e não fecha a janela
        AskReset(false);
    }

    void ResetNow_Click(object sender, RoutedEventArgs e)
    {
        ResetRequested = true;
        Close();
    }

    void Logout_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested = true;
        Close();
    }
}
