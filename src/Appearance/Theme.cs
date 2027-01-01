using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace CasualNoMore;

/// <summary>Aplica o tema escolhido, com as cores da Palette e o resto da Skin, e acompanha o modo claro ou escuro do Windows com o app aberto.</summary>
static class Theme
{
    const int WmSettingChange = 0x001A, WmNcActivate = 0x0086, UseImmersiveDarkMode = 20;
    static ResourceDictionary? _palette;
    static (bool, string, string, bool)? _shown;
    static SettingsData _settings = new();

    public static bool IsLight { get; private set; }
    public static event Action? Changed;

    internal static Func<bool> WindowsIsLight = () => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;

    public static void Use(SettingsData settings)
    {
        _settings = settings;
        Sync();
    }

    /// <summary>Aplica o esquema escolhido, se algo mudou nele ou no Windows.</summary>
    public static void Sync()
    {
        var site = _settings.Skin == Skin.Site;
        var surface = site ? Palette.ResolveSite(_settings.SiteBackground, WindowsIsLight()) : Palette.Resolve(_settings.Background, WindowsIsLight());
        var scheme = (site, site ? "" : _settings.Accent, surface.Id, surface.Light);
        if (scheme == _shown) return;
        var app = Application.Current;
        if (_shown == null || IsLight != surface.Light) app.ThemeMode = surface.Light ? ThemeMode.Light : ThemeMode.Dark;
        _shown = scheme;
        IsLight = surface.Light;
        var palette = new ResourceDictionary();
        foreach (var (name, color) in Colors(surface)) palette[name] = Brush(color);
        foreach (var (name, value) in Skin.Build(site)) palette[name] = value;
        app.Resources.MergedDictionaries.Add(palette); // por último: vale sobre o tema do WPF
        if (_palette != null) app.Resources.MergedDictionaries.Remove(_palette);
        _palette = palette;
        Skin.Now.IsSite = site;
        foreach (Window window in app.Windows) PaintTitleBar(window);
        Changed?.Invoke();
    }

    static Dictionary<string, string> Colors(Palette.Surface surface) => _settings.Skin == Skin.Site ? Palette.BuildSite(surface) : Palette.Build(surface, _settings.Accent);

    /// <summary>As cores escuras do tema escolhido, para uma parte que é escura mesmo no modo claro.</summary>
    public static Dictionary<string, string> Dark() => Colors(_settings.Skin == Skin.Site ? Palette.ResolveSite("black", false) : Palette.Resolve("black", false));

    public static Color Color(string color) => (Color)ColorConverter.ConvertFromString(color);

    /// <summary>Uma cor, ou um degradê: "a&gt;b" da esquerda para a direita, "a/b" de cima para baixo.</summary>
    public static Brush Brush(string color)
    {
        var at = color.IndexOfAny(['>', '/']);
        Brush brush = at < 0 ? new SolidColorBrush(Color(color)) : new LinearGradientBrush(Color(color[..at]), Color(color[(at + 1)..]), color[at] == '>' ? 0 : 90);
        brush.Freeze();
        return brush;
    }

    public static void Attach(Window window) => window.SourceInitialized += (_, _) =>
    {
        PaintTitleBar(window);
        HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!.AddHook(OnMessage);
    };

    static nint OnMessage(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmSettingChange && lParam != 0 && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet")
            Application.Current.Dispatcher.BeginInvoke(Sync);
        return 0;
    }

    /// <summary>No Windows 10 o tema do WPF não pinta a barra de título.</summary>
    static void PaintTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) return;
        var dark = IsLight ? 0 : 1;
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref dark, sizeof(int));
        if (!window.IsVisible) return;
        // O Windows 10 só redesenha a barra quando ela muda de estado.
        SendMessage(handle, WmNcActivate, window.IsActive ? 0 : 1, 0);
        SendMessage(handle, WmNcActivate, window.IsActive ? 1 : 0, 0);
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
