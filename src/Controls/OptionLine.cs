using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>As linhas de "O que aparece", no perfil e em Quero jogar.</summary>
static class OptionLine
{
    /// <summary>Uma opção que liga e desliga. As chaves são de <see cref="Lang"/>; sem ajuda, não há "?".</summary>
    public static Border Switch(string text, string? help, bool on, Action<bool> set)
    {
        var toggle = new CheckBox { Name = "Set_" + text, Style = (Style)Application.Current.FindResource("Switch"), IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, Lang.T(text));
        toggle.Click += (_, _) => set(toggle.IsChecked == true);
        DockPanel.SetDock(toggle, Dock.Right);
        var words = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = Lang.T(text), FontSize = 15, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 250 } } };
        if (help != null) words.Children.Add(new HelpTip { Text = Lang.T(help) });
        var line = new Border { BorderThickness = new(0, 0, 0, 1), MinHeight = 46, Child = new DockPanel { Children = { toggle, words } } };
        line.SetResourceReference(Border.BorderBrushProperty, "Line");
        return line;
    }
}
