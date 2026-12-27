using System.Windows;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>Liga, desliga e muda a borda de uma área da moldura: um card ou o espaço do jogo, da webcam ou do chat.</summary>
public partial class BorderEditor : UserControl
{
    IBorder _border = new SpaceStyle();
    string _original = "#000000", _accent = "#000000";
    bool _filling = true; // até o primeiro Show: a barra avisa ao ganhar o valor mínimo

    /// <summary>A pessoa mudou algo; verdadeiro = pode vir outra mudança logo em seguida.</summary>
    public event Action<bool>? Changed;

    public BorderEditor()
    {
        InitializeComponent();
        Picker.Picked += color => { _border.BorderColor = color; Apply(later: true); };
    }

    /// <param name="original">A cor da borda sem nenhuma escolha.</param>
    /// <param name="accent">A cor de destaque da área.</param>
    public void Show(IBorder border, string original, string accent)
    {
        (_border, _original, _accent) = (border, original, accent);
        _filling = true;
        On.IsChecked = border.Border;
        Details.Visibility = border.Border ? Visibility.Visible : Visibility.Collapsed;
        var width = CardStyles.Thickness(border);
        WidthBar.Value = width;
        WidthText.Text = $"{width} px";
        var custom = border.BorderColor is not (null or CardStyles.AccentBorder);
        (Original.IsChecked, Accent.IsChecked, Custom.IsChecked) = (border.BorderColor == null, border.BorderColor == CardStyles.AccentBorder, custom);
        var color = CardStyles.BorderColor(border, original, accent);
        (OriginalDot.Background, AccentDot.Background, CustomDot.Background) = (Theme.Brush(original), Theme.Brush(accent), Theme.Brush(color));
        Picker.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        if (custom) Picker.Show(color);
        _filling = false;
    }

    void Apply(bool later = false)
    {
        Show(_border, _original, _accent);
        Changed?.Invoke(later);
    }

    void On_Click(object sender, RoutedEventArgs e)
    {
        _border.Border = On.IsChecked == true;
        Apply();
    }

    void Width_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_filling) return;
        _border.BorderWidth = (int)Math.Round(e.NewValue);
        Apply(later: true);
    }

    void Color_Click(object sender, RoutedEventArgs e)
    {
        // "Outra" começa pela cor que já estava
        _border.BorderColor = sender == Original ? null : sender == Accent ? CardStyles.AccentBorder : CardStyles.BorderColor(_border, _original, _accent);
        Apply();
    }
}
