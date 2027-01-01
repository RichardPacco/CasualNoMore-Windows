using System.Windows;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>A situação de um jogo, como no site: dourada e com brilho, masterizado; prateada, zerado; apagada, em andamento.</summary>
public sealed class StatusDot : FrameworkElement
{
    public static readonly DependencyProperty StandingProperty = DependencyProperty.Register(nameof(Standing), typeof(Standing), typeof(StatusDot), new FrameworkPropertyMetadata(Standing.Playing, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty EmptyProperty = DependencyProperty.Register(nameof(Empty), typeof(Brush), typeof(StatusDot), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public Standing Standing { get => (Standing)GetValue(StandingProperty); set => SetValue(StandingProperty, value); }
    public Brush Empty { get => (Brush)GetValue(EmptyProperty); set => SetValue(EmptyProperty, value); }

    static readonly Brush Gold = Ball("#FDE047", "#EAB308"), Silver = Ball("#D4D4D8", "#71717A"), Glow = Halo();

    public StatusDot() => SetResourceReference(EmptyProperty, "Hover");

    static Brush Ball(string light, string dark) { var brush = new LinearGradientBrush(Theme.Color(light), Theme.Color(dark), 45); brush.Freeze(); return brush; }

    /// <summary>Um degradê, e não um efeito de sombra: são muitos na tela, e ele não custa nada a mais.</summary>
    static Brush Halo()
    {
        var brush = new RadialGradientBrush([new(Theme.Color("#8CFFBE00"), 0.45), new(Theme.Color("#33FFBE00"), 0.7), new(Theme.Color("#00FFBE00"), 1)]);
        brush.Freeze();
        return brush;
    }

    protected override void OnRender(DrawingContext d)
    {
        var (center, r) = (new Point(ActualWidth / 2, ActualHeight / 2), Math.Min(ActualWidth, ActualHeight) / 2);
        if (Standing == Standing.Mastered) d.DrawEllipse(Glow, null, center, r * 1.9, r * 1.9); // passa um pouco do lugar dele, sem empurrar ninguém
        d.DrawEllipse(Standing switch { Standing.Mastered => Gold, Standing.Beaten => Silver, _ => Empty }, null, center, r, r);
    }
}
