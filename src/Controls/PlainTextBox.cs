using System.Windows;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>Um campo de texto igual aos outros, sem o X de limpar que o tema do Windows põe.</summary>
public sealed class PlainTextBox : TextBox
{
    public PlainTextBox() => SetResourceReference(StyleProperty, typeof(TextBox));

    // o tema recria as partes do campo ao trocar de claro para escuro
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("ClearButton") is UIElement clear) clear.Visibility = Visibility.Collapsed;
    }
}
