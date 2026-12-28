using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Um quadrado por dia, uma coluna por semana, de domingo a sábado. Quanto mais conquistas, mais perto da cor de destaque.</summary>
public sealed class ActivityMap : FrameworkElement
{
    const double Gap = 4, Biggest = 24, Labels = 34, Top = 19, FontSize = 12;
    /// <summary>A partir de quantas conquistas vale cada tom, e quanto da cor de destaque ele tem.</summary>
    static readonly (int From, double Mix)[] Steps = [(0, 0), (1, 0.24), (3, 0.46), (5, 0.7), (8, 1)];

    public static readonly DependencyProperty AccentProperty = Color(nameof(Accent)), EmptyProperty = Color(nameof(Empty)), LabelProperty = Color(nameof(Label));
    static DependencyProperty Color(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(ActivityMap), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Accent { get => (Brush)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public Brush Empty { get => (Brush)GetValue(EmptyProperty); set => SetValue(EmptyProperty, value); }
    public Brush Label { get => (Brush)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    DateOnly _first;
    IReadOnlyList<int> _days = [];
    int _over = -1;

    public ActivityMap()
    {
        SetResourceReference(AccentProperty, "Accent");
        SetResourceReference(EmptyProperty, "Hover"); // a "Card" quase some no fundo preto
        SetResourceReference(LabelProperty, "Dim");
    }

    /// <summary>O dia embaixo do mouse, por extenso, ou vazio.</summary>
    public event Action<string>? DayChanged;

    public void Show(DateOnly first, IReadOnlyList<int> days)
    {
        (_first, _days) = (first, days);
        AutomationProperties.SetName(this, Lang.T("activityA11y", days.Sum(), Weeks));
        InvalidateMeasure();
        InvalidateVisual();
    }

    int Weeks => Math.Max(1, (_days.Count + 6) / 7);
    double Cell => Math.Clamp((ActualWidth - Labels) / Weeks - Gap, 4, Biggest);
    double Step => Cell + Gap;

    protected override Size MeasureOverride(Size room)
    {
        var width = double.IsInfinity(room.Width) ? Labels + Weeks * (Biggest + Gap) : room.Width;
        var cell = Math.Clamp((width - Labels) / Weeks - Gap, 4, Biggest);
        return new(width, Top + 7 * (cell + Gap) - Gap);
    }

    /// <summary>A cor de cada tom, do vazio ao mais cheio. A legenda usa a mesma.</summary>
    public IEnumerable<Brush> Tones => Steps.Select(s => Mix(s.Mix));

    Brush Mix(double amount)
    {
        if (Accent is not SolidColorBrush { Color: var to } || Empty is not SolidColorBrush { Color: var from }) return Empty;
        byte Between(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(Between(from.R, to.R), Between(from.G, to.G), Between(from.B, to.B)));
        brush.Freeze();
        return brush;
    }

    Rect Place(int day) => new(Labels + day / 7 * Step, Top + day % 7 * Step, Cell, Cell);

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new(RenderSize)); // para o mouse valer também entre os quadrados
        var tones = Tones.ToList();
        for (var i = 0; i < _days.Count; i++)
        {
            var tone = Array.FindLastIndex(Steps, s => _days[i] >= s.From);
            d.DrawRoundedRectangle(tones[tone], i == _over ? new Pen(Label, 2) : null, Place(i), Cell / 5, Cell / 5);
        }
        var font = new Typeface((FontFamily)FindResource("Body"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        void Write(string text, double x, double y) =>
            d.DrawText(new FormattedText(text, Lang.Culture, FlowDirection.LeftToRight, font, FontSize, Label, VisualTreeHelper.GetDpi(this).PixelsPerDip), new(x, y));
        foreach (var row in new[] { 1, 3, 5 }) Write(Lang.Culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)row).TrimEnd('.'), 0, Top + row * Step + (Cell - 15) / 2);
        // o nome do mês, na primeira semana que começa nele; o do começo só se não encostar no seguinte
        for (int week = 0, month = 0; week < Weeks; week++)
        {
            var day = _first.AddDays(7 * week);
            if (day.Month == month) continue;
            month = day.Month;
            if (week == 0 && _first.AddDays(14).Month != month) continue;
            Write(Lang.Culture.DateTimeFormat.GetAbbreviatedMonthName(month).TrimEnd('.'), Labels + week * Step, 0);
        }
    }

    /// <summary>O dia nesse ponto, ou -1.</summary>
    internal int DayAt(Point at)
    {
        for (var i = 0; i < _days.Count; i++) if (Rect.Inflate(Place(i), Gap / 2, Gap / 2).Contains(at)) return i;
        return -1;
    }

    internal string Words(int day) => day < 0 ? "" : Lang.T(_days[day] switch { 0 => "dayNone", 1 => "dayOne", _ => "dayMany" }, _first.AddDays(day).ToDateTime(TimeOnly.MinValue), _days[day]);

    void Over(int day)
    {
        if (day == _over) return;
        _over = day;
        InvalidateVisual();
        DayChanged?.Invoke(Words(day));
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Over(DayAt(e.GetPosition(this))); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Over(-1); }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
    sealed class Peer(ActivityMap map) : FrameworkElementAutomationPeer(map)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override string GetClassNameCore() => nameof(ActivityMap);
    }
}
