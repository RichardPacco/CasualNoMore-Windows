using System.Windows.Media;

namespace CasualNoMore;

/// <summary>A coroa do set masterizado, o símbolo do RetroAchievements, desenhada num quadro de 64 × 64.</summary>
static class Crown
{
    /// <summary>Contorno em volta do desenho todo: sem ele, as partes claras somem num fundo claro.</summary>
    const string Edge = "#7A4E00";
    const string Gold = "#F5B120", Light = "#FFD774", Shade = "#E2A01B", Red = "#D9415A", Teal = "#3DD9C5";

    static readonly (string Fill, string Path)[] Shapes =
    [
        (Gold, "M 11,45 L 6,21 L 20,32 L 32,13 L 44,32 L 58,21 L 53,45 Z"),
        (Shade, "M 32,13 L 44,32 L 58,21 L 53,45 L 32,45 Z"),
        (Light, Circle(6, 19, 4.5) + Circle(32, 11, 5) + Circle(58, 19, 4.5) + "M 11,47 L 53,47 L 53,57 L 11,57 Z"),
        (Red, Circle(32, 38, 4)),
        (Teal, Circle(20, 40, 2.8) + Circle(44, 40, 2.8)),
    ];

    static string Number(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    static string Circle(double x, double y, double r) => $"M {Number(x - r)},{Number(y)} a {Number(r)},{Number(r)} 0 1 0 {Number(2 * r)},0 a {Number(r)},{Number(r)} 0 1 0 {Number(-2 * r)},0 Z ";

    public static ImageSource Image { get; } = Draw();

    static DrawingImage Draw()
    {
        var drawing = new DrawingGroup();
        // o quadro inteiro, para o desenho não encostar na borda da imagem
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new(0, 0, 64, 64))));
        var edge = new Pen(Theme.Brush(Edge), 3) { LineJoin = PenLineJoin.Round };
        foreach (var shape in Shapes) drawing.Children.Add(new GeometryDrawing(null, edge, Geometry.Parse(shape.Path)));
        foreach (var shape in Shapes) drawing.Children.Add(new GeometryDrawing(Theme.Brush(shape.Fill), null, Geometry.Parse("F1 " + shape.Path)));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
