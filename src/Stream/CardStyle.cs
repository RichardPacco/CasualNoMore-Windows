using System.Text.RegularExpressions;

namespace CasualNoMore;

/// <summary>A aparência de um card da moldura.</summary>
public sealed class CardStyle
{
    public string Format { get; set; } = "";
    /// <summary>Do fundo, de 0 (transparente) a 100 (opaco). O texto fica sempre firme.</summary>
    public int Opacity { get; set; } = 100;
    /// <summary>A combinação de cores; "app" acompanha o tema do app.</summary>
    public string Scheme { get; set; } = CardStyles.AppScheme;

    // Cores trocadas uma a uma ("#RRGGBB"); null = a da combinação.
    public string? Name { get; set; }
    public string? Text { get; set; }
    public string? Accent { get; set; }
    public string? Back { get; set; }

    public bool Outline { get; set; }
    public bool Border { get; set; } = true;

    /// <summary>Opaco, translúcido ou transparente, com o contorno e a borda que combinam.</summary>
    public void SetBackground(int opacity) => (Opacity, Outline, Border) = (opacity, opacity < 100, opacity > 0);

    public void SetScheme(string scheme) => (Scheme, Name, Text, Accent, Back) = (scheme, null, null, null, null);

    /// <summary>Copia tudo de outro card, menos o formato, que é de cada tipo.</summary>
    public void CopyLook(CardStyle from) =>
        (Opacity, Scheme, Name, Text, Accent, Back, Outline, Border) =
        (from.Opacity, from.Scheme, from.Name, from.Text, from.Accent, from.Back, from.Outline, from.Border);
}

/// <summary>As cores finais de um card.</summary>
/// <param name="Edge">Contorno do texto: preto em volta do claro, branco em volta do escuro.</param>
/// <param name="Themed">Usa as cores do app, inclusive a da raridade.</param>
public sealed record CardColors(string Back, string Name, string Text, string Accent, string Line, string Edge, bool Themed);

public static partial class CardStyles
{
    public const string AppScheme = "app";
    public const int Glass = 55;

    public sealed record Scheme(string Id, string Back, string Name, string Text, string Accent, string Line);

    /// <summary>Além de "app", que vem do tema.</summary>
    public static readonly Scheme[] Schemes =
    [
        new("neon", "#160A26", "#FF7ADB", "#DDD0FF", "#3DF2E0", "#6A35A6"),
        new("phosphor", "#04140A", "#7CFF9B", "#B5E8C2", "#E6FF7A", "#22683B"),
        new("amber", "#1A0F02", "#FFC04D", "#F2D9AE", "#FF9A52", "#7A4E14"),
        new("score", "#0A1A5C", "#FFE14D", "#FFFFFF", "#8FE3FF", "#5470E0"),
        new("ruby", "#2A0710", "#FFE3E3", "#F0BCC0", "#FF8080", "#8E2B40"),
        new("cartridge", "#DEDBD1", "#1D1D1F", "#3F3F45", "#A3211A", "#8C897F"),
        new("sky", "#EAF4FF", "#0E2A4A", "#2F4D70", "#0B5CB5", "#8DB8E4"),
    ];

    /// <summary>Os cards e os formatos de cada um; o primeiro é o padrão.</summary>
    public static readonly Dictionary<string, string[]> Formats = new()
    {
        ["targets"] = ["panel", "strip", "pill", "poster", "plate", "arcade"],
        ["progress"] = ["bar", "blocks", "ring", "score"],
        ["recent"] = ["list"],
        ["wall"] = ["grid"],
    };

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
    public static bool IsColor(string? color) => color != null && HexColor().IsMatch(color);

    /// <summary>Completa o que falta e corrige valores inválidos. Um card sem estilo salvo começa com a opacidade que valia para todos.</summary>
    public static Dictionary<string, CardStyle> Normalize(Dictionary<string, CardStyle>? saved, int opacity)
    {
        var styles = new Dictionary<string, CardStyle>();
        foreach (var (kind, formats) in Formats)
        {
            var style = styles[kind] = saved?.GetValueOrDefault(kind) ?? new() { Opacity = opacity, Outline = opacity < 70 };
            if (!formats.Contains(style.Format)) style.Format = formats[0];
            if (Schemes.All(s => s.Id != style.Scheme)) style.Scheme = AppScheme;
            style.Opacity = Math.Clamp(style.Opacity, 0, 100);
            if (!IsColor(style.Name)) style.Name = null;
            if (!IsColor(style.Text)) style.Text = null;
            if (!IsColor(style.Accent)) style.Accent = null;
            if (!IsColor(style.Back)) style.Back = null;
        }
        return styles;
    }

    public static CardStyle Default(string kind) => new() { Format = Formats[kind][0] };

    /// <summary>As cores da combinação "app", a partir do tema.</summary>
    static Scheme FromTheme(IReadOnlyDictionary<string, string> theme) =>
        new(AppScheme, theme["Panel"], theme["Ink"], theme["Soft"], theme["Accent"], theme["Line"]);

    public static Scheme Find(string id, IReadOnlyDictionary<string, string> theme) =>
        Schemes.FirstOrDefault(s => s.Id == id) ?? FromTheme(theme);

    public static CardColors Colors(CardStyle style, IReadOnlyDictionary<string, string> theme)
    {
        var scheme = Find(style.Scheme, theme);
        var (back, name) = (style.Back ?? scheme.Back, style.Name ?? scheme.Name);
        return new(back, name, style.Text ?? scheme.Text, style.Accent ?? scheme.Accent,
            style.Back == null ? scheme.Line : Palette.Blend(back, name, 0.25),
            Palette.Luminance(name) > 0.3 ? "#000000" : "#FFFFFF",
            scheme.Id == AppScheme && style.Accent == null && style.Back == null);
    }

    /// <summary>O texto a mostrar quando a leitura fica ruim, ou null.</summary>
    public static string? Warning(CardStyle style, IReadOnlyDictionary<string, string> theme)
    {
        if (style.Outline) return null;
        if (style.Opacity < 100) return "styleWarnGlass";
        var c = Colors(style, theme);
        return Palette.Contrast(c.Name, c.Back) < 3 || Palette.Contrast(c.Text, c.Back) < 4.5 || !c.Themed && Palette.Contrast(c.Accent, c.Back) < 3 // o destaque do app já foi escolhido em Configurações
            ? "styleWarnColor" : null;
    }
}
