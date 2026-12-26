using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace CasualNoMore;

/// <summary>Aplica as cores da Palette e acompanha o modo claro ou escuro do Windows com o app aberto.</summary>
static class Theme
{
    const int WmSettingChange = 0x001A, WmNcActivate = 0x0086, UseImmersiveDarkMode = 20;
    static ResourceDictionary? _palette;
    static (string, string, bool)? _shown;
    static SettingsData _settings = new();

    public static bool IsLight { get; private set; }
    /// <summary>As cores em uso, pelo nome.</summary>
    public static IReadOnlyDictionary<string, string> Colors { get; private set; } = Palette.Build(Palette.Resolve(Palette.DefaultBackground, false), Palette.DefaultAccent);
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
        var surface = Palette.Resolve(_settings.Background, WindowsIsLight());
        var scheme = (_settings.Accent, surface.Id, surface.Light);
        if (scheme == _shown) return;
        var app = Application.Current;
        if (_shown == null || IsLight != surface.Light) app.ThemeMode = surface.Light ? ThemeMode.Light : ThemeMode.Dark;
        _shown = scheme;
        IsLight = surface.Light;
        var palette = new ResourceDictionary();
        Colors = Palette.Build(surface, _settings.Accent);
        foreach (var (name, color) in Colors) palette[name] = Brush(color);
        app.Resources.MergedDictionaries.Add(palette); // por último: vale sobre o tema do WPF
        if (_palette != null) app.Resources.MergedDictionaries.Remove(_palette);
        _palette = palette;
        foreach (Window window in app.Windows) PaintTitleBar(window);
        Changed?.Invoke();
    }

    public static Color Color(string color) => (Color)ColorConverter.ConvertFromString(color);

    public static Brush Brush(string color)
    {
        var brush = new SolidColorBrush(Color(color));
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
