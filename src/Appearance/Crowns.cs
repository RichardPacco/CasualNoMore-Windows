using System.Windows.Media;

namespace CasualNoMore;

/// <summary>
/// As coroas da masterização, desenhadas num quadro de 64 × 64. Os mesmos traços servem para a página do OBS (SVG) e para o app (WPF).
/// </summary>
public static class Crowns
{
    public const string Default = "classic";
    /// <summary>Contorno em volta do desenho todo: sem ele, as partes claras somem num card claro.</summary>
    public const string Edge = "#7A4E00";
    public const double EdgeWidth = 3;
    const string Gold = "#F5B120", Light = "#FFD774", Dark = "#B87A08", Shade = "#E2A01B", Red = "#D9415A", Teal = "#3DD9C5", Bronze = "#A86E00";

    public sealed record Shape(string Fill, string Path);

    public static readonly Dictionary<string, Shape[]> All = new()
    {
        ["classic"] =
        [
            new(Gold, "M 11,45 L 6,21 L 20,32 L 32,13 L 44,32 L 58,21 L 53,45 Z"),
            new(Shade, "M 32,13 L 44,32 L 58,21 L 53,45 L 32,45 Z"),
            new(Light, Circle(6, 19, 4.5) + Circle(32, 11, 5) + Circle(58, 19, 4.5) + "M 11,47 L 53,47 L 53,57 L 11,57 Z"),
            new(Red, Circle(32, 38, 4)),
            new(Teal, Circle(20, 40, 2.8) + Circle(44, 40, 2.8)),
        ],
        ["pixel"] = Pixels(
            "X....XX....X",
            "XX...XX...XX",
            "XX..XXXX..XX",
            "XXX.XXXX.XXX",
            "XXXXXXXXXXXX",
            "XXTXXRRXXTXX",
            "XXXXXXXXXXXX",
            "DDDDDDDDDDDD",
            "LLLLLLLLLLLL"),
        ["faceted"] =
        [
            new(Light, "M 5,18 L 8,47 L 20,47 Z M 32,9 L 20,33 L 20,47 L 32,47 Z M 59,18 L 44,33 L 44,47 Z"),
            new(Dark, "M 5,18 L 20,33 L 20,47 Z M 32,9 L 44,33 L 44,47 L 32,47 Z M 59,18 L 44,47 L 56,47 Z M 32,49.5 L 56,49.5 L 56,57 L 32,57 Z"),
            new(Gold, "M 8,49.5 L 32,49.5 L 32,57 L 8,57 Z"),
        ],
        ["coin"] =
        [
            new(Gold, Circle(32, 32, 29)),
            new(Light, Circle(32, 32, 23.5)),
            new(Bronze, "M 19,40 L 16,23 L 25,30 L 32,18 L 39,30 L 48,23 L 45,40 Z M 19,42.5 L 45,42.5 L 45,47 L 19,47 Z"),
        ],
    };

    static string Number(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    static string Circle(double x, double y, double r) => $"M {Number(x - r)},{Number(y)} a {Number(r)},{Number(r)} 0 1 0 {Number(2 * r)},0 a {Number(r)},{Number(r)} 0 1 0 {Number(-2 * r)},0 Z ";

    static Shape[] Pixels(params string[] rows)
    {
        const double size = 4.6, left = 4.4, top = 11;
        var colors = new Dictionary<char, string> { ['X'] = Gold, ['D'] = Dark, ['L'] = Light, ['R'] = Red, ['T'] = Teal };
        // um pouco maiores que o espaço de cada um: não sobra risco entre eles
        string Cell(int x, int y) => $"M {Number(Math.Round(left + x * size, 2))},{Number(Math.Round(top + y * size, 2))} h 4.75 v 4.75 h -4.75 Z ";
        return colors.Select(c => new Shape(c.Value, string.Concat(rows.SelectMany((row, y) => row.Select((k, x) => k == c.Key ? Cell(x, y) : ""))))).ToArray();
    }

    /// <summary>A coroa como imagem do WPF.</summary>
    public static ImageSource Image(string id)
    {
        var shapes = All.GetValueOrDefault(id) ?? All[Default];
        var drawing = new DrawingGroup();
        // o quadro inteiro, para todas ficarem do mesmo tamanho
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new(0, 0, 64, 64))));
        var edge = new Pen(Theme.Brush(Edge), EdgeWidth) { LineJoin = PenLineJoin.Round };
        foreach (var shape in shapes) drawing.Children.Add(new GeometryDrawing(null, edge, Geometry.Parse(shape.Path)));
        foreach (var shape in shapes) drawing.Children.Add(new GeometryDrawing(Theme.Brush(shape.Fill), null, Geometry.Parse("F1 " + shape.Path)));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
