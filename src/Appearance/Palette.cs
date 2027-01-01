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

    /// <summary>
    /// O papel de cada cor nas telas e qual delas o app usa nele. No tema do site, cada papel tem uma cor própria: lá o título é azul, e o que se pode clicar, dourado.
    /// </summary>
    static readonly (string Role, string Color)[] Roles =
    [
        ("TitleInk", "Ink"), ("HeadInk", "Ink"), ("GameInk", "Ink"), ("PlaceInk", "Dim"), ("PointsInk", "Gold"), ("StatusInk", "Accent"), ("NoteInk", "Soft"), ("FigureInk", "Ink"),
        ("NavInk", "Ink"), ("NavGlyph", "Accent"), ("NavNote", "Soft"), ("ClockInk", "Soft"), ("FigureDone", "Accent"), ("NavOn", "Line"), ("NavOnInk", "Ink"), ("NavOver", "Card"),
        ("ButtonBack", "Card"), ("ButtonAlt", "Hover"), ("ButtonFlat", "Panel"), ("ButtonInk", "Ink"), ("ButtonHover", "Hover"), ("ButtonLine", None),
        ("PrimaryBack", "Accent"), ("PrimaryHover", "AccentHover"), ("PrimaryInk", "OnAccent"), ("PrimaryLine", None),
        ("ToolInk", "Ink"), ("ToolGlyph", "Accent"), ("ToolBack", None), ("ToolHover", "Card"), ("ToolLine", None),
        ("SurpriseBack", "GoldSoft"), ("SurpriseInk", "Gold"),
        ("SegBack", "Panel"), ("SegInk", "Ink"), ("SegOn", "Line"), ("SegOnInk", "Ink"),
        ("BarTrack", "Line"), ("BarFill", "Accent"), ("BarDone", "Trophy"), ("BarSoft", "Dim"), ("PlayedFill", "Soft"), ("PlayedMark", "Accent"), ("Heat", "Accent"),
        ("HeadRule", None), ("TipBack", "Card"), ("TipLine", "Line"), ("LinkInk", "Soft"), ("BoxBack", "Panel"), ("BoxLine", None), ("BoxGlyph", "Accent"),
        ("RowA", "Card"), ("RowB", "Card"), ("RowPicked", "Card"), ("StripeA", None), ("StripeB", None), ("BadgeBack", "Card"), ("ChipBack", "Card"), ("BarWon", "Gold"), ("TileEdge", "Gold"), ("LineA", None), ("LineB", None), ("TableBack", "Panel"), ("GameBack", None), ("GameDone", None), ("ShelfBack", None),
        ("PillInk", "Dim"), ("PillBack", None), ("PillLine", None), ("TagBack", "Line"), ("TagInk", "Soft"), ("WinBack", "GoldTag"), ("WinInk", "Gold"), ("Beaten", "Dim"), ("BeatenInk", "Ink"), ("GameOver", "Card"), ("GameOpen", "Card"), ("ChevronInk", "Dim"), ("WonEdge", None), ("MissRule", None), ("WhenInk", "Gold"), ("PickInk", "Ink"), ("PlaceName", "Ink"), ("LineOver", "Card"), ("ColumnInk", "Dim"), ("ColumnOn", "Ink"), ("ChipLine", "Line"), ("FigureBack", "Card"), ("MeInk", "Accent"),
        ("EdgeCommon", "RarityCommon"), ("EdgeUncommon", "RarityUncommon"), ("EdgeRare", "RarityRare"), ("EdgeEpic", "RarityEpic"), ("EdgeLegendary", "RarityLegendary"), ("EdgePearlescent", "RarityPearlescent"),
    ];
    const string None = "#00FFFFFF";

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
        colors["Trophy"] = "#F5B120"; // o dourado de um jogo masterizado, em qualquer fundo
        foreach (var (role, source) in Roles) colors[role] = source == None ? None : colors[source];
        // Controles do WPF: sem isto usariam a cor de destaque do Windows.
        Controls(colors);
        return colors;
    }

    static void Controls(Dictionary<string, string> colors)
    {
        foreach (var (key, source) in new[]
                 {
                     ("AccentFillColorDefaultBrush", "Accent"), ("AccentFillColorSecondaryBrush", "AccentHover"),
                     ("AccentFillColorTertiaryBrush", "AccentHover"), ("AccentTextFillColorPrimaryBrush", "Accent"),
                     ("TextOnAccentFillColorPrimaryBrush", "OnAccent"), ("CheckBoxCheckBackgroundFillChecked", "Accent"),
                     ("CheckBoxCheckBackgroundFillCheckedPointerOver", "AccentHover"),
                     ("CheckBoxCheckBackgroundFillCheckedPressed", "AccentHover"),
                     ("CheckBoxCheckBackgroundStrokeChecked", "Accent"), ("CheckBoxCheckGlyphForegroundChecked", "OnAccent"),
                     ("TextControlFocusedBorderBrush", "Accent"), ("ListViewItemPillFillBrush", "Accent"),
                     ("ComboBoxItemPillFillBrush", "Accent"),
                 })
            colors[key] = colors[source];
    }

    // ---------- o tema do site ----------

    /// <summary>As três versões do RetroAchievements: a escura, a preta e a clara.</summary>
    public static readonly Surface[] SiteBackgrounds =
    [
        new("dark", "#1A1A1A", "#161616", "#282828", "#2A2A2A"),
        new("black", "#0A0A0A", "#050505", "#191919", "#1E1E1E"),
        new("light", "#F8F8F8", "#F1F1F1", "#F0F0F0", "#E0E0E0", Light: true),
    ];

    public static string NormalizeSite(string? id) => SiteBackgrounds.Any(b => b.Id == id) ? id! : DefaultBackground;

    public static Surface ResolveSite(string background, bool windowsIsLight) =>
        SiteBackgrounds.FirstOrDefault(b => b.Id == background) ?? SiteBackgrounds.First(b => b.Id == (windowsIsLight ? "light" : "dark"));

    /// <summary>
    /// Os mesmos nomes de <see cref="Build"/>, com as cores do site. Uma cor pode ser um degradê: "a&gt;b" da esquerda para a direita, "a/b" de cima para baixo.
    /// Na versão clara, o dourado dos textos é mais escuro que o do site, que no branco é difícil de ler.
    /// </summary>
    public static Dictionary<string, string> BuildSite(Surface s)
    {
        string Of(string dark, string black, string light) => s.Id switch { "black" => black, "light" => light, _ => dark };
        var (text, link, over) = (Of("#2C97FA", "#2C97FA", "#404040"), Of("#CC9900", "#CC9900", "#785800"), Of("#EEEEEE", "#EEEEEE", "#000000"));
        var (plain, dim, gold) = (Of("#C8C8C8", "#BEBEBE", "#424242"), Of("#9A9A9A", "#9A9A9A", "#676767"), Of("#FFD700", "#FFD700", "#E0AC00"));
        var (edge, line, field) = (Of("#161616", "#000000", "#E6E6E6"), Of("#404040", "#3A3A3A", "#BEBEBE"), Of("#0E0E0E", "#000000", "#FFFFFF"));
        var bar = Of("#CE8C0A>#FFD700", "#CE8C0A>#FFD700", "#EAB308>#E0AC00");
        var colors = new Dictionary<string, string>
        {
            ["Ground"] = s.Bg, ["Panel"] = s.Panel, ["Card"] = s.Card, ["Line"] = s.Line, ["Hover"] = Of("#333333", "#242424", "#E0E0E0"),
            ["Ink"] = text, ["Soft"] = text, ["Dim"] = dim, ["Accent"] = link, ["AccentHover"] = Blend(link, over, 0.25), ["OnAccent"] = Of("#161616", "#000000", "#FFFFFF"),
            ["Gold"] = link, ["Trophy"] = gold, ["Danger"] = Of("#F87171", "#F87171", "#C81E1E"), ["GoldSoft"] = Of("#282214", "#1C180C", "#FBF3D5"), ["LockBack"] = "#D9" + s.Bg[1..],
            ["AccentTag"] = Of("#38300F", "#2A240B", "#F0E4BC"), ["GoldTag"] = Of("#38300F", "#2A240B", "#F0E4BC"), ["DangerTag"] = Of("#3A1C1C", "#2E1414", "#FBE3E3"),

            ["TitleInk"] = link, ["HeadInk"] = text, ["HeadRule"] = text, ["GameInk"] = Of("#FFFFFF", "#FFFFFF", "#323232"), ["PlaceInk"] = text, ["PointsInk"] = text, ["StatusInk"] = dim, ["NoteInk"] = dim, ["FigureInk"] = link,
            ["NavInk"] = plain, ["NavGlyph"] = plain, ["NavNote"] = dim, ["ClockInk"] = plain, ["FigureDone"] = text, ["NavOn"] = s.Line, ["NavOnInk"] = over, ["NavOver"] = s.Line,
            ["ButtonHover"] = s.Line, ["ButtonLine"] = line, ["PrimaryBack"] = s.Panel, ["PrimaryHover"] = s.Line, ["PrimaryInk"] = link, ["PrimaryLine"] = link, ["ToolHover"] = s.Line,
            ["SegBack"] = s.Panel, ["SegInk"] = link, ["SegOn"] = s.Line, ["SegOnInk"] = over,
            ["BarTrack"] = Of("#09090B", "#000000", "#D4D4D8"), ["BarFill"] = bar, ["BarDone"] = bar, ["BarSoft"] = Of("#737373", "#737373", "#8A8A8A"), ["PlayedFill"] = bar, ["PlayedMark"] = gold, ["Heat"] = Of("#FFD700", "#FFD700", "#8A6600"),
            ["BoxBack"] = Of("#232323/#1A1A1A", "#141414/#0A0A0A", "#FFFFFF/#F8F8F8"), ["BoxLine"] = edge, ["BoxGlyph"] = text,
            ["RowA"] = s.Card, ["StripeA"] = s.Card, ["StripeB"] = Of("#222222", "#121212", "#FAFAFA"), ["BadgeBack"] = None, ["ChipBack"] = Of("#0C0C0E", "#000000", "#E6E6E6"), ["BarWon"] = bar, ["TileEdge"] = gold, ["RowPicked"] = Of("#333333", "#242424", "#E0E0E0"), ["RowB"] = Of("#222222", "#121212", "#FAFAFA"), ["LineA"] = Of("#1E1E1E", "#121212", "#F4F4F4"), ["LineB"] = Of("#161616", "#0A0A0A", "#FFFFFF"),
            ["TableBack"] = None, ["GameBack"] = s.Panel, ["GameDone"] = Of("#101012", "#000000", "#FAF6E8"), ["ShelfBack"] = s.Panel,
            ["TipBack"] = Of("#222222", "#121212", "#FFFFFF"), ["TipLine"] = line, ["LinkInk"] = link, ["PillInk"] = link, ["PillBack"] = Of("#0C0C0E", "#000000", "#E6E6E6"), ["PillLine"] = line, ["TagBack"] = link, ["TagInk"] = Of("#1A1A1A", "#0A0A0A", "#FFFFFF"),
            ["WinBack"] = link, ["WinInk"] = Of("#1A1A1A", "#0A0A0A", "#FFFFFF"), ["BeatenInk"] = plain, ["GameOver"] = Of("#1E1E1E", "#121212", "#E8E8E8"), ["GameOpen"] = None, ["ChevronInk"] = link, ["WonEdge"] = gold, ["MissRule"] = Of("#F87171", "#F87171", "#C81E1E"), ["WhenInk"] = dim, ["PickInk"] = link, ["PlaceName"] = text, ["LineOver"] = s.Line, ["ColumnInk"] = plain, ["ColumnOn"] = over, ["ChipLine"] = line, ["FigureBack"] = s.Panel, ["MeInk"] = text, ["Beaten"] = Of("#D4D4D8", "#D4D4D8", "#A1A1AA"),
        };
        foreach (var key in new[] { "ButtonBack", "ButtonAlt", "ButtonFlat", "ToolBack", "SurpriseBack" }) colors[key] = s.Panel;
        foreach (var key in new[] { "ButtonInk", "ToolInk", "ToolGlyph", "SurpriseInk" }) colors[key] = link;
        colors["ToolLine"] = line;
        // o site não usa cor por raridade: a taxa fica na cor do texto, e a moldura é só das desbloqueadas
        foreach (var tier in Enum.GetNames<RarityTier>()) (colors["Rarity" + tier], colors["Edge" + tier]) = (text, None);
        Controls(colors);
        // campos, listas e caixas de marcar
        foreach (var key in new[] { "ComboBoxBackground", "ComboBoxBackgroundFocused", "TextControlBackground", "TextControlBackgroundFocused", "CheckBoxCheckBackgroundFillUnchecked" }) colors[key] = field;
        foreach (var key in new[] { "ComboBoxBackgroundPointerOver", "TextControlBackgroundPointerOver", "ComboBoxItemBackgroundSelected", "ListBoxItemSelectedBackgroundThemeBrush", "ListBoxItemSelectedBackgroundPointerOverThemeBrush" }) colors[key] = s.Line;
        foreach (var key in new[] { "ControlElevationBorderBrush", "TextControlElevationBorderBrush", "ComboBoxDropDownBorderBrush" }) colors[key] = line;
        foreach (var key in new[] { "ComboBoxForeground", "ComboBoxItemForeground", "TextControlForeground", "CheckBoxForegroundUnchecked", "ListBoxItemForeground" }) colors[key] = plain;
        foreach (var key in new[] { "ComboBoxItemForegroundSelected", "ListBoxItemSelectedForegroundThemeBrush" }) colors[key] = over;
        colors["ComboBoxDropDownBackground"] = Of("#222222", "#121212", "#FFFFFF");
        foreach (var key in new[] { "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed", "CheckBoxCheckBackgroundStrokeChecked" }) colors[key] = "#1F7FDB";
        foreach (var key in new[] { "CheckBoxCheckGlyphForeground", "CheckBoxCheckGlyphForegroundChecked" }) colors[key] = "#FFFFFF";
        return colors;
    }

    static string Blend(string from, string to, double amount)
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
