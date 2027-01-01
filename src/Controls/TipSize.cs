using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>
/// O tamanho das dicas. Elas abrem numa janela própria, fora do que a tela amplia: cada aba com "Tamanho" diz aqui quanto ampliou, e as dicas de dentro dela seguem.
/// </summary>
public sealed class TipSize : IMultiValueConverter
{
    /// <summary>Abaixo disto, a letra de uma dica fica pequena demais para ler.</summary>
    const double Least = 0.8;

    public static readonly DependencyProperty ScaleProperty = DependencyProperty.RegisterAttached("Scale", typeof(double), typeof(TipSize),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.Inherits));
    public static double GetScale(DependencyObject at) => (double)at.GetValue(ScaleProperty);
    public static void SetScale(DependencyObject at, double scale) => at.SetValue(ScaleProperty, Math.Max(Least, scale));

    /// <summary>Quanto ampliar uma dica deste lugar.</summary>
    public static Transform Of(DependencyObject at)
    {
        var scale = GetScale(at);
        if (scale == 1) return Transform.Identity;
        var grow = new ScaleTransform(scale, scale);
        grow.Freeze();
        return grow;
    }

    public object Convert(object[] values, Type type, object parameter, CultureInfo culture) => values[0] is DependencyObject at ? Of(at) : Transform.Identity;
    public object[] ConvertBack(object value, Type[] types, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
