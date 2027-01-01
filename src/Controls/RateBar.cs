using System.Windows;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>A taxa de desbloqueio, como no site: dourado, quem a ganhou em hardcore; cinza, quem só a ganhou em softcore.</summary>
public sealed class RateBar : FrameworkElement
{
    static DependencyProperty Of(string name, object value) => DependencyProperty.Register(name, value.GetType() == typeof(double) ? typeof(double) : typeof(Brush), typeof(RateBar), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty HardProperty = Of(nameof(Hard), 0.0), AllProperty = Of(nameof(All), 0.0),
        TrackProperty = Of(nameof(Track), Brushes.Gray), FillProperty = Of(nameof(Fill), Brushes.Gray), SoftProperty = Of(nameof(Soft), Brushes.Gray);

    /// <summary>De 0 a 100.</summary>
    public double Hard { get => (double)GetValue(HardProperty); set => SetValue(HardProperty, value); }
    /// <summary>De 0 a 100, com o hardcore dentro.</summary>
    public double All { get => (double)GetValue(AllProperty); set => SetValue(AllProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush Soft { get => (Brush)GetValue(SoftProperty); set => SetValue(SoftProperty, value); }

    public RateBar()
    {
        SetResourceReference(TrackProperty, "BarTrack");
        SetResourceReference(FillProperty, "BarFill");
        SetResourceReference(SoftProperty, "BarSoft");
    }

    protected override void OnRender(DrawingContext d)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (w < 1 || h < 1) return;
        var (hard, all) = (w * Math.Clamp(Hard, 0, 100) / 100, w * Math.Clamp(Math.Max(All, Hard), 0, 100) / 100);
        d.PushClip(new RectangleGeometry(new(0, 0, w, h), h / 2, h / 2));
        d.DrawRectangle(Track, null, new(0, 0, w, h));
        if (all > hard) d.DrawRectangle(Soft, null, new(hard, 0, all - hard, h));
        if (hard > 0) d.DrawRectangle(Fill, null, new(0, 0, hard, h));
        d.Pop();
    }
}
