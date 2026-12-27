using System.Windows;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Texto com contorno em volta das letras, como o da página do OBS. O TextBlock não tem isso.</summary>
sealed class OutlinedText(string text, double size, Brush brush, Typeface face, double height, int lines) : FrameworkElement
{
    const double EdgeWidth = 5; // metade fica por baixo da letra

    public TextAlignment Align { get; set; }
    /// <summary>Uma linha só, sem quebrar.</summary>
    public bool Single { get; init; }
    /// <summary>A cor do primeiro sinal, se for diferente.</summary>
    public Brush? Lead { get; init; }
    /// <summary>A cor do contorno; null = sem contorno.</summary>
    public Brush? Edge { get; set; }

    FormattedText Format(double width)
    {
        var words = new FormattedText(text, Lang.Culture, FlowDirection.LeftToRight, face, size, brush, 1) { LineHeight = size * height, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = Align };
        if (Single) words.MaxLineCount = 1; else if (lines > 0) words.MaxLineCount = lines;
        if (Lead != null) words.SetForegroundBrush(Lead, 0, 1);
        if (!double.IsInfinity(width)) words.MaxTextWidth = Math.Max(1, width);
        return words;
    }

    protected override Size MeasureOverride(Size room)
    {
        var words = Format(room.Width);
        return new(Math.Min(room.Width, Math.Ceiling(words.WidthIncludingTrailingWhitespace) + 1), words.Height);
    }

    protected override void OnRender(DrawingContext draw)
    {
        var words = Format(RenderSize.Width);
        if (Edge != null) draw.DrawGeometry(null, new Pen(Edge, EdgeWidth) { LineJoin = PenLineJoin.Round }, words.BuildGeometry(new()));
        draw.DrawText(words, new());
    }
}
