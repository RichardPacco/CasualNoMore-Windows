using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>Muda a aparência do card selecionado na prévia.</summary>
public partial class StyleEditor : UserControl
{
    StreamController _stream = null!; // Attach, logo depois de criar a janela
    bool _filling;
    string? _part; // a cor aberta no seletor
    // Arrastar no seletor muda a cor dezenas de vezes por segundo: salva e manda para o OBS no máximo umas 8.
    readonly DispatcherTimer _later = new() { Interval = TimeSpan.FromMilliseconds(120) };

    /// <summary>O card em edição.</summary>
    public string Kind { get; private set; } = "targets";
    /// <summary>Algo mudou: a prévia precisa ser redesenhada.</summary>
    public event Action? Changed;

    CardStyle Current => _stream.Options.StyleOf(Kind);

    public StyleEditor()
    {
        InitializeComponent();
        Picker.Picked += color => { SetPart(color); Apply(later: true); };
        _later.Tick += (_, _) => Flush();
    }

    public void Attach(StreamController stream)
    {
        _stream = stream;
        Refresh();
    }

    public void Select(string kind)
    {
        if (kind == Kind) return;
        (Kind, _part) = (kind, null);
        Refresh();
    }

    /// <summary>Aplica o que ainda estava esperando.</summary>
    public void Flush()
    {
        if (!_later.IsEnabled) return;
        _later.Stop();
        _stream.OptionsChanged();
    }

    void Apply(bool later = false)
    {
        if (!later) { _later.Stop(); _stream.OptionsChanged(); }
        else if (!_later.IsEnabled) _later.Start();
        Refresh();
        Changed?.Invoke();
    }

    public void Refresh()
    {
        _filling = true;
        var style = Current;
        var theme = Theme.Colors;
        var colors = CardStyles.Colors(style, theme);
        Heading.Text = Lang.T("styleTitle", Lang.T("area_" + Kind));
        AlertNote.Visibility = Kind == "targets" ? Visibility.Visible : Visibility.Collapsed;

        var formats = CardStyles.Formats[Kind];
        FormatArea.Visibility = formats.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (formats.Length > 1) Fill(Formats, formats, "Choice", id => Lang.T("format_" + id), Format_Click, style.Format);

        (Solid.IsChecked, Glass.IsChecked, None.IsChecked) = (style.Opacity == 100, style.Opacity is > 0 and < 100, style.Opacity == 0);
        OpacityArea.Visibility = style.Opacity is > 0 and < 100 ? Visibility.Visible : Visibility.Collapsed;
        OpacityBar.Value = style.Opacity;
        OpacityText.Text = $"{style.Opacity}%";

        var custom = style.Name ?? style.Text ?? style.Accent ?? style.Back;
        Fill(Schemes, [CardStyles.AppScheme, .. CardStyles.Schemes.Select(s => s.Id)], "Swatch", id => Sample(CardStyles.Find(id, theme)), Scheme_Click, custom == null ? style.Scheme : "");
        foreach (var button in Schemes.Children.OfType<RadioButton>())
        {
            var scheme = CardStyles.Find((string)button.Tag, theme);
            button.Background = Theme.Brush(scheme.Back);
            System.Windows.Automation.AutomationProperties.SetName(button, Lang.T("scheme_" + scheme.Id));
        }

        foreach (var button in Parts())
        {
            button.Background = Theme.Brush(ColorOf(colors, (string)button.Tag));
            button.IsChecked = (string)button.Tag == _part;
        }
        Picker.Visibility = _part == null ? Visibility.Collapsed : Visibility.Visible;
        if (_part != null) Picker.Show(ColorOf(colors, _part));

        (Outline.IsChecked, Frame.IsChecked) = (style.Outline, style.Border);
        var warning = CardStyles.Warning(style, theme);
        // a grade não tem texto
        Warning.Visibility = warning == null || Kind == "wall" ? Visibility.Collapsed : Visibility.Visible;
        Warning.Text = warning == null ? "" : Lang.T(warning);
        Outline.Visibility = Kind == "wall" ? Visibility.Collapsed : Visibility.Visible;
        _filling = false;
    }

    ToggleButton[] Parts() => [PartName, PartText, PartAccent, PartBack];

    static string ColorOf(CardColors colors, string part) => part switch
    {
        "name" => colors.Name, "text" => colors.Text, "accent" => colors.Accent, _ => colors.Back,
    };

    /// <summary>Um botão para cada opção. Só recria quando a lista muda, para não perder o foco do teclado.</summary>
    void Fill(UniformGrid grid, string[] ids, string style, Func<string, object> content, RoutedEventHandler click, string selected)
    {
        if (!grid.Children.OfType<RadioButton>().Select(b => (string)b.Tag).SequenceEqual(ids))
        {
            grid.Children.Clear();
            foreach (var id in ids)
            {
                var button = new RadioButton { Tag = id, Style = (Style)FindResource(style) };
                if (style == "Choice") button.Margin = new(0, 0, 6, 6);
                button.Click += click;
                grid.Children.Add(button);
            }
        }
        foreach (var button in grid.Children.OfType<RadioButton>())
        {
            button.Content = content((string)button.Tag);
            button.IsChecked = (string)button.Tag == selected;
        }
    }

    static StackPanel Sample(CardStyles.Scheme scheme)
    {
        static Ellipse Dot(string color) => new() { Width = 10, Height = 10, Margin = new(2, 0, 2, 0), Fill = Theme.Brush(color) };
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 3, 0, 0) };
        dots.Children.Add(Dot(scheme.Text));
        dots.Children.Add(Dot(scheme.Accent));
        var sample = new StackPanel();
        sample.Children.Add(new TextBlock { Text = Lang.T("scheme_" + scheme.Id), Foreground = Theme.Brush(scheme.Name), HorizontalAlignment = HorizontalAlignment.Center });
        sample.Children.Add(dots);
        return sample;
    }

    void SetPart(string color)
    {
        var style = Current;
        if (_part == "name") style.Name = color;
        else if (_part == "text") style.Text = color;
        else if (_part == "accent") style.Accent = color;
        else if (_part == "back") style.Back = color;
    }

    void Format_Click(object sender, RoutedEventArgs e)
    {
        Current.Format = (string)((FrameworkElement)sender).Tag;
        Apply();
    }

    void Back_Click(object sender, RoutedEventArgs e)
    {
        Current.SetBackground(int.Parse((string)((FrameworkElement)sender).Tag));
        Apply();
    }

    void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_filling || _stream == null) return;
        Current.Opacity = (int)Math.Round(e.NewValue);
        Apply(later: true);
    }

    void Scheme_Click(object sender, RoutedEventArgs e)
    {
        Current.SetScheme((string)((FrameworkElement)sender).Tag);
        Apply();
    }

    void Part_Click(object sender, RoutedEventArgs e)
    {
        var part = (string)((FrameworkElement)sender).Tag;
        _part = _part == part ? null : part;
        Refresh();
    }

    void Extra_Click(object sender, RoutedEventArgs e)
    {
        (Current.Outline, Current.Border) = (Outline.IsChecked == true, Frame.IsChecked == true);
        Apply();
    }

    void All_Click(object sender, RoutedEventArgs e)
    {
        foreach (var kind in CardStyles.Formats.Keys.Where(k => k != Kind)) _stream.Options.StyleOf(kind).CopyLook(Current);
        Apply();
    }

    void Reset_Click(object sender, RoutedEventArgs e)
    {
        _stream.Options.Styles[Kind] = CardStyles.Default(Kind);
        _part = null;
        Apply();
    }
}
