using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Escolhe uma cor por tom, intensidade e brilho, ou pelo código.</summary>
public partial class ColorPicker : UserControl
{
    bool _filling;

    /// <summary>A pessoa mudou a cor ("#RRGGBB").</summary>
    public event Action<string>? Picked;

    public ColorPicker() => InitializeComponent();

    /// <summary>Mostra uma cor, sem avisar.</summary>
    public void Show(string color)
    {
        if (color.Equals(Current(), StringComparison.OrdinalIgnoreCase)) { Paint(color); return; } // não perde o tom ao passar por preto ou cinza
        var (hue, strength, light) = ToHsv(color);
        _filling = true;
        if (strength > 0 && light > 0) HueBar.Value = hue;
        (StrengthBar.Value, LightBar.Value) = (strength * 100, light * 100);
        _filling = false;
        Paint(color);
    }

    string Current() => FromHsv(HueBar.Value, StrengthBar.Value / 100, LightBar.Value / 100);

    void Paint(string color)
    {
        _filling = true;
        if (!Code.IsKeyboardFocused) Code.Text = color.ToUpperInvariant();
        static Brush Gradient(IEnumerable<string> colors)
        {
            var list = colors.ToList();
            return new LinearGradientBrush(new GradientStopCollection(list.Select((c, i) => new GradientStop(Theme.Color(c), i / (list.Count - 1.0)))), 0);
        }
        var (h, s, v) = (HueBar.Value, StrengthBar.Value / 100, LightBar.Value / 100);
        HueBar.Background = Gradient(Enumerable.Range(0, 13).Select(i => FromHsv(i * 359 / 12.0, 1, 1)));
        StrengthBar.Background = Gradient([FromHsv(h, 0, Math.Max(v, 0.3)), FromHsv(h, 1, Math.Max(v, 0.3))]);
        LightBar.Background = Gradient([FromHsv(h, s, 0), FromHsv(h, s, 1)]);
        _filling = false;
    }

    void Bar_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_filling) return;
        var color = Current();
        Paint(color);
        Picked?.Invoke(color);
    }

    void Code_Changed(object sender, TextChangedEventArgs e)
    {
        if (_filling) return;
        var text = Code.Text.Trim();
        if (!text.StartsWith('#')) text = "#" + text;
        if (!CardStyles.IsColor(text)) return; // ainda digitando
        Show(text);
        Picked?.Invoke(text.ToUpperInvariant());
    }

    void Code_Left(object sender, KeyboardFocusChangedEventArgs e) => Paint(Current()); // código incompleto: volta ao da cor em uso

    void Bar_Down(object sender, MouseButtonEventArgs e)
    {
        var bar = (Slider)sender;
        bar.Focus();
        bar.CaptureMouse();
        MoveTo(bar, e.GetPosition(bar).X);
        e.Handled = true;
    }

    void Bar_Move(object sender, MouseEventArgs e)
    {
        if (sender is Slider { IsMouseCaptured: true } bar) MoveTo(bar, e.GetPosition(bar).X);
    }

    void Bar_Up(object sender, MouseButtonEventArgs e) => ((Slider)sender).ReleaseMouseCapture();

    static void MoveTo(Slider bar, double x)
    {
        const double thumb = 24; // o marcador anda só na parte útil
        bar.Value = Math.Round(Math.Clamp((x - thumb / 2) / Math.Max(1, bar.ActualWidth - thumb), 0, 1) * bar.Maximum);
    }

    internal static string FromHsv(double hue, double strength, double light)
    {
        double Channel(double n)
        {
            var k = (n + hue / 60) % 6;
            return light - light * strength * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1));
        }
        return "#" + string.Concat(new[] { 5.0, 3, 1 }.Select(n => ((int)Math.Round(Channel(n) * 255)).ToString("X2")));
    }

    internal static (double Hue, double Strength, double Light) ToHsv(string color)
    {
        var c = Theme.Color(color);
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        var (max, min) = (Math.Max(r, Math.Max(g, b)), Math.Min(r, Math.Min(g, b)));
        var range = max - min;
        var hue = range == 0 ? 0 : max == r ? (g - b) / range : max == g ? (b - r) / range + 2 : (r - g) / range + 4;
        return ((hue * 60 + 360) % 360, max == 0 ? 0 : range / max, max);
    }
}
