namespace CasualNoMore;

/// <summary>
/// Esquemas de cores do app mobile (src/theme/theme.js): um fundo + uma cor de destaque, que é a neutra
/// ("white": branca no escuro, preta no claro) ou um tom de 0 a 359 ("206"). O fundo "windows" segue o modo claro ou escuro do sistema.
/// </summary>
public static class Palette
{
    public const string DefaultAccent = "white", DefaultBackground = "windows";

    public sealed record Surface(string Id, string Bg, string Panel, string Card, string Line, bool Light = false);

    public static readonly Surface[] Backgrounds =
    [
        new("black", "#000000", "#0D1015", "#151920", "#222833"),
        new("light", "#F4F6FA", "#FFFFFF", "#EAEEF4", "#D3DAE4", Light: true),
        new("night", "#0A0E15", "#121823", "#1A2230", "#253042"),
        new("graphite", "#111111", "#1A1A1A", "#232323", "#333333"),
        new("navy", "#08122A", "#0F1C3A", "#16264A", "#22345C"),
        new("plum", "#120C1A", "#1B1426", "#251C33", "#362A48"),
        new("forest", "#0A1411", "#111E1A", "#182924", "#243A33"),
        new("espresso", "#14100D", "#1E1814", "#28201B", "#3A2F27"),
    ];

    static readonly Dictionary<string, string> Dark = new()
    {
        ["Ink"] = "#E8EEF6", ["Soft"] = "#C9D3E0", ["Dim"] = "#8B97A8", ["OnAccent"] = "#06101C",
        ["Gold"] = "#FFB300", ["Danger"] = "#F87171",
        ["RarityCommon"] = "#D7DEE8", ["RarityUncommon"] = "#4ADE80", ["RarityRare"] = "#60A5FA",
        ["RarityEpic"] = "#C084FC", ["RarityLegendary"] = "#FFB300", ["RarityPearlescent"] = "#00E5FF",
    };

    static readonly Dictionary<string, string> Light = new()
    {
        ["Ink"] = "#0F172A", ["Soft"] = "#334155", ["Dim"] = "#5B6778", ["OnAccent"] = "#FFFFFF",
        ["Gold"] = "#C27A00", ["Danger"] = "#DC2626",
        ["RarityCommon"] = "#64748B", ["RarityUncommon"] = "#15803D", ["RarityRare"] = "#2563EB",
        ["RarityEpic"] = "#9333EA", ["RarityLegendary"] = "#C27A00", ["RarityPearlescent"] = "#0E7490",
    };

    /// <summary>Tom de 0 a 359 da cor, ou null para a branca (que fica fora da barra).</summary>
    public static int? HueOf(string? accent) =>
        int.TryParse(accent, out var hue) && hue is >= 0 and <= 359 ? hue : null;

    public static string NormalizeAccent(string? accent) => HueOf(accent)?.ToString() ?? DefaultAccent;

    public static string NormalizeBackground(string? id) =>
        Backgrounds.Any(b => b.Id == id) ? id! : DefaultBackground;

    public static Surface Resolve(string background, bool windowsIsLight) =>
        Backgrounds.FirstOrDefault(b => b.Id == background) ?? Resolve(windowsIsLight ? "light" : "black", false);

    public static string Accent(string accent, bool light) =>
        HueOf(accent) is { } hue ? Hue(hue, light) : light ? "#1E293B" : "#F1F5F9";

    /// <summary>Clara o bastante para o fundo escuro ou escura o bastante para o claro.</summary>
    public static string Hue(int hue, bool light) => light ? Hsl(hue, 0.75, 0.42) : Hsl(hue, 0.9, 0.66);

    /// <summary>Todas as cores do app, pelo nome usado nas telas.</summary>
    public static Dictionary<string, string> Build(Surface s, string accent)
    {
        var colors = new Dictionary<string, string>(s.Light ? Light : Dark)
        {
            ["Ground"] = s.Bg, ["Panel"] = s.Panel, ["Card"] = s.Card, ["Line"] = s.Line,
        };
        var color = colors["Accent"] = Accent(accent, s.Light);
        colors["AccentHover"] = Blend(color, s.Light ? "#000000" : "#FFFFFF", s.Light ? 0.16 : 0.25);
        colors["Hover"] = Blend(s.Card, colors["Ink"], 0.1);
        colors["GoldSoft"] = Blend(s.Panel, colors["Gold"], s.Light ? 0.14 : 0.16);
        colors["LockBack"] = "#D9" + s.Bg[1..];
        colors["AccentTag"] = "#1F" + color[1..];
        colors["GoldTag"] = "#1F" + colors["Gold"][1..];
        colors["DangerTag"] = "#1F" + colors["Danger"][1..];
        // Controles do WPF: sem isto usariam a cor de destaque do Windows.
        foreach (var (key, source) in new[]
                 {
                     ("AccentFillColorDefaultBrush", "Accent"), ("AccentFillColorSecondaryBrush", "AccentHover"),
                     ("AccentFillColorTertiaryBrush", "AccentHover"), ("AccentTextFillColorPrimaryBrush", "Accent"),
                     ("TextOnAccentFillColorPrimaryBrush", "OnAccent"), ("CheckBoxCheckBackgroundFillChecked", "Accent"),
                     ("CheckBoxCheckBackgroundFillCheckedPointerOver", "AccentHover"),
                     ("CheckBoxCheckBackgroundFillCheckedPressed", "AccentHover"),
                     ("CheckBoxCheckBackgroundStrokeChecked", "Accent"), ("CheckBoxCheckGlyphForegroundChecked", "OnAccent"),
                     ("TextControlFocusedBorderBrush", "Accent"), ("ListViewItemPillFillBrush", "Accent"),
                     ("ComboBoxItemPillFillBrush", "Accent"), ("SliderTrackValueFill", "Accent"), ("SliderTrackValueFillPointerOver", "Accent"),
                     ("SliderTrackValueFillPressed", "Accent"), ("SliderThumbBackground", "Accent"), ("SliderThumbBackgroundPointerOver", "AccentHover"),
                     ("SliderThumbBackgroundPressed", "AccentHover"),
                 })
            colors[key] = colors[source];
        return colors;
    }

    /// <summary>Brilho percebido, de 0 (preto) a 1 (branco), como na regra de contraste da WCAG.</summary>
    public static double Luminance(string color)
    {
        double Channel(int i)
        {
            var v = Convert.ToInt32(color.Substring(1 + 2 * i, 2), 16) / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(0) + 0.7152 * Channel(1) + 0.0722 * Channel(2);
    }

    public static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    internal static string Blend(string from, string to, double amount)
    {
        int Channel(string color, int i) => Convert.ToInt32(color.Substring(1 + 2 * i, 2), 16);
        return "#" + string.Concat(Enumerable.Range(0, 3).Select(i =>
            ((int)Math.Round(Channel(from, i) + (Channel(to, i) - Channel(from, i)) * amount)).ToString("X2")));
    }

    static string Hsl(double h, double s, double l)
    {
        var a = s * Math.Min(l, 1 - l);
        double Channel(double n)
        {
            var k = (n + h / 30) % 12;
            return l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1));
        }
        return "#" + string.Concat(new[] { 0, 8, 4 }.Select(n =>
            ((int)Math.Floor(Channel(n) * 255 + 0.5)).ToString("X2"))); // arredonda como o Math.round do JavaScript
    }
}
