using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace CasualNoMore;

/// <summary>Muda a aparência do card selecionado na prévia.</summary>
public partial class StyleEditor : UserControl
{
    StreamController _stream = null!; // Attach, logo depois de criar a janela
    bool _filling;
    string? _part; // a cor aberta no seletor

    /// <summary>O card em edição.</summary>
    public string Kind { get; private set; } = "targets";
    /// <summary>Algo mudou: a prévia precisa ser redesenhada.</summary>
    public event Action? Changed;

    CardStyle Current => _stream.Options.StyleOf(Kind);

    public StyleEditor()
    {
        InitializeComponent();
        Picker.Picked += color => { SetPart(color); Apply(later: true); };
        Edge.Changed += later => Apply(later);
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

    void Apply(bool later = false)
    {
        if (later) _stream.OptionsChanging(); else _stream.OptionsChanged();
        Refresh();
        Changed?.Invoke();
    }

    public void Refresh()
    {
        _filling = true;
        var style = Current;
        var theme = Theme.Colors;
        var colors = CardStyles.Colors(style, theme);
        AlertNote.Visibility = Kind == "targets" ? Visibility.Visible : Visibility.Collapsed;

        var formats = CardStyles.Formats[Kind];
        FormatArea.Visibility = formats.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (formats.Length > 1) Fill(Formats, formats, "Choice", FormatButton, Format_Click, style.Format);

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

        Outline.IsChecked = style.Outline;
        Edge.Show(style, colors.Line, colors.Accent);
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
            if (style == "Choice") System.Windows.Automation.AutomationProperties.SetName(button, Lang.T("format_" + button.Tag));
        }
    }

    /// <summary>O desenho de cada formato: destaque, nome e texto, em 48 × 20.</summary>
    static readonly Dictionary<string, (string Accent, string Name, string Text)> Drawings = new()
    {
        ["panel"] = ("M2,3 h14 v14 h-14 Z", "M20,5 h26 v4 h-26 Z", "M20,12 h20 v3 h-20 Z"),
        ["strip"] = ("M2,6 h8 v8 h-8 Z M40,8 h7 v4 h-7 Z", "M14,8 h22 v4 h-22 Z", "M0,0"),
        ["pill"] = ("M8,10 a6,6 0 1 0 12,0 a6,6 0 1 0 -12,0", "M24,8 h18 v4 h-18 Z", "M0,0"),
        ["poster"] = ("M19,0 h10 v10 h-10 Z", "M14,12 h20 v3 h-20 Z", "M17,17 h14 v3 h-14 Z"),
        ["plate"] = ("M2,2 h16 v16 h-16 Z M22,9 h24 v2 h-24 Z", "M25,3 h18 v4 h-18 Z", "M25,13 h18 v3 h-18 Z"),
        ["arcade"] = ("M0,0 h48 v20 h-48 Z M2,2 v16 h44 v-16 Z M5,5 h10 v10 h-10 Z", "M19,5 h22 v4 h-22 Z", "M19,12 h16 v3 h-16 Z"),
        ["bar"] = ("M2,9 h26 v4 h-26 Z", "M2,2 h24 v4 h-24 Z", "M28,9 h18 v4 h-18 Z"),
        ["blocks"] = ("M2,9 h5 v4 h-5 Z M9,9 h5 v4 h-5 Z M16,9 h5 v4 h-5 Z M23,9 h5 v4 h-5 Z", "M2,2 h24 v4 h-24 Z", "M30,9 h5 v4 h-5 Z M37,9 h5 v4 h-5 Z"),
        ["ring"] = ("M10,1 a9,9 0 1 1 -9,9 h4 a5,5 0 1 0 5,-5 Z", "M24,5 h22 v4 h-22 Z", "M24,12 h16 v3 h-16 Z"),
        ["score"] = ("M4,2 h4 v16 h-4 Z M12,2 h9 v16 h-9 Z M15,5 v10 h3 v-10 Z", "M26,5 h20 v4 h-20 Z", "M26,12 h14 v3 h-14 Z"),
    };

    static StackPanel FormatButton(string id)
    {
        var picture = new Grid { Width = 48, Height = 20, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 7, 0, 5) };
        var (accent, name, text) = Drawings[id];
        foreach (var (path, color) in new[] { (accent, "Gold"), (name, "Ink"), (text, "Dim") })
            picture.Children.Add(new Path { Data = System.Windows.Media.Geometry.Parse(path), Fill = Theme.Brush(Theme.Colors[color]) });
        return new StackPanel { Children = { picture, new TextBlock { Text = Lang.T("format_" + id), HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 0, 7) } } };
    }

    static StackPanel Sample(CardStyles.Scheme scheme)
    {
        static Ellipse Dot(string color) => new() { Width = 10, Height = 10, Margin = new(2, 0, 2, 0), Fill = Theme.Brush(color) };
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 3, 0, 0) };
        dots.Children.Add(Dot(scheme.Text));
        dots.Children.Add(Dot(scheme.Accent));
        var sample = new StackPanel();
        sample.Children.Add(new TextBlock { Text = Lang.T("scheme_" + scheme.Id), Foreground = Theme.Brush(scheme.Name), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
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

    void Outline_Click(object sender, RoutedEventArgs e)
    {
        Current.Outline = Outline.IsChecked == true;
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
