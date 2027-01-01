using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CasualNoMore;

/// <summary>
/// O set masterizado: o ícone do jogo no meio e, em anéis em volta, os de todas as conquistas. É a mesma ideia da tela cheia do StreamerMode.
/// Ajusta-se ao espaço que tiver: primeiro os ícones de fora diminuem, depois a letra, e nada passa por cima de nada.
/// </summary>
public sealed class MasteryScene : Canvas
{
    readonly Border _icon = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly TextBlock _shout = Words("Gold", true), _title = Words("Ink", true), _text = Words("Soft", false);
    readonly StackPanel _center;
    readonly List<Border> _tiles = [];
    PlayViewModel.Feat? _feat;

    public MasteryScene()
    {
        ClipToBounds = true;
        _center = new() { Children = { _icon, _shout, _title, _text } };
        RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);
        _icon.SetResourceReference(Border.BorderBrushProperty, "TileEdge");
        SizeChanged += (_, _) => Lay();
    }

    static TextBlock Words(string color, bool display)
    {
        var words = new TextBlock { TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = display ? FontWeights.Bold : FontWeights.SemiBold };
        words.SetResourceReference(TextBlock.ForegroundProperty, color);
        if (display) words.SetResourceReference(TextBlock.FontFamilyProperty, "Display");
        return words;
    }

    /// <summary>Uma imagem que aparece quando chegar.</summary>
    internal static ImageBrush Picture(LazyImage image)
    {
        var brush = new ImageBrush { Stretch = Stretch.UniformToFill };
        BindingOperations.SetBinding(brush, ImageBrush.ImageSourceProperty, new Binding(nameof(LazyImage.Source)) { Source = image });
        return brush;
    }

    /// <param name="enter">Os ícones chegam de fora, e o centro aparece por último.</param>
    internal void Show(PlayViewModel.Feat feat, string text, bool enter = false)
    {
        var shout = Lang.T("masteryShout");
        if (!enter && feat == _feat && _text.Text == text && _shout.Text == shout) return;
        if (feat != _feat) _icon.Background = Picture(feat.Icon);
        (_feat, _shout.Text, _title.Text, _text.Text) = (feat, shout, feat.Title, text);
        AutomationProperties.SetName(this, $"{shout} {feat.Title}. {text}");
        Lay();
        if (enter && Motion.On) Enter();
    }

    /// <summary>O tema mudou: a letra e os cantos também.</summary>
    internal void Restyle() => Lay();

    /// <summary>Solta as imagens.</summary>
    internal void Clear()
    {
        _feat = null;
        _tiles.Clear();
        Children.Clear();
    }

    /// <summary>Os anéis e o centro, para o tamanho de agora.</summary>
    void Lay()
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (_feat is not { } feat || w < 60 || h < 60) return;
        _tiles.Clear();
        Children.Clear();
        Children.Add(_center);
        var unit = Math.Min(h / 900, w / 1100);
        var (side, spots) = Fit(feat.Badges.Count, w, h, unit);
        SetLeft(_center, (w - _center.DesiredSize.Width) / 2);
        SetTop(_center, (h - _center.DesiredSize.Height) / 2);
        foreach (var (spot, badge) in spots.Zip(feat.Badges))
        {
            var tile = new Border { Width = side, Height = side, CornerRadius = Skin.Corner(side, 0.16), BorderThickness = new(Math.Max(1.5, side * 0.045)), Background = Picture(badge) };
            tile.SetResourceReference(Border.BorderBrushProperty, "TileEdge");
            RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.HighQuality);
            SetLeft(tile, spot.X - side / 2);
            SetTop(tile, spot.Y - side / 2);
            _tiles.Add(tile);
            Children.Add(tile);
        }
    }

    (double Side, List<Point> Spots) Fit(int count, double w, double h, double unit)
    {
        var pad = Math.Max(6, 14 * unit);
        List<Point> best = [];
        var size = 0.0;
        double[] scales = [1, 0.9, 0.8, 0.7, 0.6, 0.5, 0.42];
        foreach (var by in scales)
        {
            Size(by * unit, w, h);
            var parts = Parts(w, h);
            var last = by == scales[^1];
            var (most, least) = (Math.Max(30, 92 * unit), last ? 9 : Math.Max(20, 50 * unit));
            for (var side = most; side >= least; side -= Math.Max(1, 4 * unit))
                foreach (var tall in new[] { 1, 1.12, 1.3 })
                    foreach (var wide in new[] { 1.1, 1.3, 1.55, 1.85, 2.2 })
                    {
                        var (a, b) = (_center.DesiredSize.Width / 2 * wide + side * 0.6, _center.DesiredSize.Height / 2 * tall + side * 0.6);
                        if (Rings(count, side, a, b, w, h, pad, last) is not { } spots || spots.Count <= best.Count || Touch(spots, side, parts)) continue;
                        (size, best) = (side, spots);
                        if (best.Count == count) return (size, best);
                    }
        }
        return (size, best); // conquistas demais para uma janela tão pequena: as que cabem
    }

    /// <summary>As medidas do centro.</summary>
    void Size(double unit, double w, double h)
    {
        var icon = Math.Max(34, 146 * unit);
        (_icon.Width, _icon.Height, _icon.CornerRadius, _icon.BorderThickness) = (icon, icon, Skin.Corner(icon, 0.16), new(Math.Max(2, icon * 0.03)));
        (_shout.FontSize, _title.FontSize, _text.FontSize) = (Math.Max(20, 84 * unit), Math.Max(14, 38 * unit), Math.Max(12, 26 * unit));
        _shout.Margin = new(0, 12 * unit, 0, 0);
        _title.Margin = _text.Margin = new(0, 8 * unit, 0, 0);
        _center.MaxWidth = Math.Min(w * 0.72, Math.Max(230, 780 * unit));
        foreach (FrameworkElement part in _center.Children) part.InvalidateMeasure();
        _center.InvalidateMeasure();
        _center.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
    }

    /// <summary>Onde fica cada parte do centro.</summary>
    List<Rect> Parts(double w, double h)
    {
        var parts = new List<Rect>();
        var top = (h - _center.DesiredSize.Height) / 2;
        foreach (FrameworkElement part in _center.Children)
        {
            var size = part.DesiredSize;
            parts.Add(new((w - size.Width) / 2, top, size.Width, size.Height));
            top += size.Height;
        }
        return parts;
    }

    static bool Touch(List<Point> spots, double side, List<Rect> parts)
    {
        foreach (var part in parts)
        {
            var near = Rect.Inflate(part, side * 0.6, side * 0.6);
            if (spots.Any(near.Contains)) return true;
        }
        for (var i = 0; i < spots.Count; i++)
            for (var j = i + 1; j < spots.Count; j++)
                if (Math.Max(Math.Abs(spots[i].X - spots[j].X), Math.Abs(spots[i].Y - spots[j].Y)) < side * 1.05) return true;
        return false;
    }

    /// <summary>Tantos anéis quantos precisar, com os ícones à mesma distância um do outro. Nulo se não couberem todos, a não ser que <paramref name="some"/>.</summary>
    static List<Point>? Rings(int count, double side, double a, double b, double w, double h, double pad, bool some)
    {
        const int steps = 240;
        var rings = new List<(Point[] Points, double[] Along, int Room)>();
        var room = 0;
        for (; room < count && a + side / 2 <= w / 2 - pad && b + side / 2 <= h / 2 - pad; a += side * 1.5, b += side * 1.5)
        {
            var points = new Point[steps + 1];
            var along = new double[steps + 1];
            for (var i = 0; i <= steps; i++)
            {
                var angle = 2 * Math.PI * i / steps - Math.PI / 2; // a partir do alto
                points[i] = new(w / 2 + a * Math.Cos(angle), h / 2 + b * Math.Sin(angle));
                // quadrados se encostam pelo lado maior da distância, e não pela diagonal
                if (i > 0) along[i] = along[i - 1] + Math.Max(Math.Abs(points[i].X - points[i - 1].X), Math.Abs(points[i].Y - points[i - 1].Y));
            }
            rings.Add((points, along, (int)(along[steps] / (side * 1.15))));
            room += rings[^1].Room;
        }
        if (room < count && !some || room == 0) return null;
        // o espaço que sobra é dividido entre os anéis
        var (left, free) = (Math.Min(count, room), room);
        var spots = new List<Point>();
        foreach (var (ring, at) in rings.Select((r, i) => (r, i)))
        {
            var n = Math.Min(ring.Room, (int)Math.Round((double)left * ring.Room / free));
            (left, free) = (left - n, free - ring.Room);
            for (var i = 0; i < n; i++)
            {
                var goal = (i + (at % 2 == 0 ? 0 : 0.5)) / n * ring.Along[steps];
                var k = Math.Max(1, Array.FindIndex(ring.Along, d => d >= goal));
                var part = (goal - ring.Along[k - 1]) / (ring.Along[k] - ring.Along[k - 1]);
                spots.Add(ring.Points[k - 1] + (ring.Points[k] - ring.Points[k - 1]) * part);
            }
        }
        return spots;
    }

    // ---------- chegar ----------

    void Enter()
    {
        var random = new Random();
        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        foreach (var tile in _tiles)
        {
            var from = new Point(GetLeft(tile) + tile.Width / 2, GetTop(tile) + tile.Height / 2) - middle;
            from.Normalize();
            var (move, grow, delay) = (new TranslateTransform(), new ScaleTransform(), 200 + random.NextDouble() * 1300);
            (tile.RenderTransformOrigin, tile.RenderTransform) = (new(0.5, 0.5), new TransformGroup { Children = { grow, move } });
            move.BeginAnimation(TranslateTransform.XProperty, Come(from.X * ActualWidth * 0.45, 0, delay, 800));
            move.BeginAnimation(TranslateTransform.YProperty, Come(from.Y * ActualHeight * 0.65, 0, delay, 800));
            Grow(grow, 2.2, delay, 800);
            tile.BeginAnimation(OpacityProperty, Come(0, 1, delay, 400));
        }
        foreach (var (part, scale, delay) in new (FrameworkElement, double, double)[] { (_icon, 0.6, 1700), (_shout, 0.6, 2100), (_title, 1, 2500), (_text, 1, 2700) })
        {
            var (move, grow) = (new TranslateTransform(), new ScaleTransform());
            (part.RenderTransformOrigin, part.RenderTransform) = (new(0.5, 0.5), new TransformGroup { Children = { grow, move } });
            if (scale < 1) Grow(grow, scale, delay, 600); else move.BeginAnimation(TranslateTransform.YProperty, Come(26, 0, delay, 500));
            part.BeginAnimation(OpacityProperty, Come(0, 1, delay, 400));
        }
    }

    static void Grow(ScaleTransform scale, double from, double delay, double ms)
    {
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Come(from, 1, delay, ms));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Come(from, 1, delay, ms));
    }

    /// <summary>Espera já no ponto de partida, e termina no valor próprio.</summary>
    static DoubleAnimationUsingKeyFrames Come(double from, double to, double delay, double ms)
    {
        return new()
        {
            FillBehavior = FillBehavior.Stop,
            KeyFrames = { new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)), new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(Motion.Ms(delay))), new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(Motion.Ms(delay + ms)), new CubicEase { EasingMode = EasingMode.EaseOut }) },
        };
    }

    /// <summary>Os testes conferem que nada encosta.</summary>
    internal (IReadOnlyList<Border> Tiles, FrameworkElement Center) Drawn => (_tiles, _center);
}
