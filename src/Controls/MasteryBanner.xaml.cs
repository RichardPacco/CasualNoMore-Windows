using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>Comemoração de set masterizado na janela principal.</summary>
public partial class MasteryBanner : UserControl
{
    static readonly string[] Colors = ["#F5B120", "#FFFFFF", "#3DD9C5", "#FF6F91", "#7AA8FF"];
    readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(20) };
    Mastery? _mastery;

    public MasteryBanner()
    {
        InitializeComponent();
        _hide.Tick += (_, _) => Hide();
    }

    public void Show(Mastery mastery, string crown)
    {
        _mastery = mastery;
        Crown.Source = Crowns.Image(crown);
        Relabel();
        Visibility = Visibility.Visible;
        _hide.Stop();
        _hide.Start();
        UpdateLayout();
        Celebrate();
    }

    public void Hide()
    {
        _hide.Stop();
        _mastery = null;
        Visibility = Visibility.Collapsed;
        Confetti.Children.Clear();
    }

    /// <summary>O idioma mudou.</summary>
    public void Relabel()
    {
        if (_mastery is not { } m) return;
        Summary.Text = Lang.T("masterySummary", m.Total, m.DaysText.ToLower(Lang.Culture))
            + (m.Percent > 0 ? " " + Lang.T("masteryRarest", m.Rarest.Title, AchievementItem.Format(m.Percent)) : "");
    }

    void Close_Click(object sender, RoutedEventArgs e) => Hide();

    void Celebrate()
    {
        Confetti.Children.Clear();
        // com as animações do Windows desligadas, o confete já aparece no lugar
        var move = SystemParameters.ClientAreaAnimation;
        var random = new Random();
        var from = Words.TranslatePoint(new(Words.ActualWidth, 0), Confetti).X + 24;
        var to = Confetti.ActualWidth - 60; // o botão de fechar fica livre
        for (var i = 0; i < 40 && to - from > 60; i++)
        {
            var size = random.Next(3) switch { 0 => new Size(6, 12), 1 => new Size(9, 9), _ => new Size(5, 14) };
            var turn = new RotateTransform(random.Next(180));
            var piece = new Rectangle { Width = size.Width, Height = size.Height, Fill = Theme.Brush(Colors[i % Colors.Length]), RenderTransform = turn, RenderTransformOrigin = new(0.5, 0.5) };
            Canvas.SetLeft(piece, random.NextDouble() * (to - from) + from);
            var top = random.NextDouble() * (Confetti.ActualHeight - 16);
            Canvas.SetTop(piece, top);
            Confetti.Children.Add(piece);
            if (!move) continue;
            var (begin, duration) = (TimeSpan.FromSeconds(random.NextDouble() * 1.4), TimeSpan.FromSeconds(0.9 + random.NextDouble() * 0.7));
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            piece.Opacity = 0;
            piece.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.2)) { BeginTime = begin });
            piece.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(-30, top, duration) { BeginTime = begin, EasingFunction = ease });
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(turn.Angle - 260, turn.Angle, duration) { BeginTime = begin, EasingFunction = ease });
        }
        if (!move) return;
        Pop(Frame, 0.96, 0);
        Pop(Crown, 0.4, 0.3);
    }

    static void Pop(UIElement element, double from, double delay)
    {
        var scale = (ScaleTransform)element.RenderTransform;
        var grow = new DoubleAnimation(from, 1, TimeSpan.FromSeconds(0.5)) { BeginTime = TimeSpan.FromSeconds(delay), EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }
}
