using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>
/// O tamanho de uma tela, em porcentagem. Vale enquanto a pessoa arrasta. O número ao lado volta para 100%, que é o de fábrica.
/// </summary>
public sealed class SizeSlider : StackPanel
{
    public const int Default = 100, Most = 200, Step = 5;
    readonly DragBar _slider = new() { Name = "SizeBar", Maximum = Most, SmallChange = Step, LargeChange = 2 * Step, TickFrequency = Step };
    readonly Button _back = new() { Name = "SizeBack", Width = 66, Height = 36, Padding = new(0), Margin = new(10, 0, 0, 0) };
    readonly TextBlock _note = new() { Margin = new(0, 6, 0, 0), FontSize = 13, TextWrapping = TextWrapping.Wrap };
    bool _filling;

    /// <summary>A pessoa escolheu este tamanho.</summary>
    public event Action<int>? Picked;
    /// <summary>Com o mouse apertado: quem o mostra não pode refazê-lo agora.</summary>
    public bool IsDragging => _slider.IsMouseCaptured;
    public int Least { get => (int)_slider.Minimum; set => _slider.Minimum = value; }
    public int Value => (int)_slider.Value;
    public string Note => _note.Text;

    public SizeSlider()
    {
        _slider.SetResourceReference(AutomationProperties.NameProperty, "T_playSize");
        _back.SetResourceReference(StyleProperty, "Tool");
        _back.SetResourceReference(ToolTipProperty, "T_sizeBack");
        _note.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        DockPanel.SetDock(_back, Dock.Right);
        Children.Add(new DockPanel { Children = { _back, _slider } });
        Children.Add(_note);
        _slider.ValueChanged += (_, _) => { Write(); if (!_filling) Picked?.Invoke(Value); };
        _back.Click += (_, _) => _slider.Value = Default;
    }

    internal void PickAt(double x) => _slider.PickAt(x);

    /// <param name="fits">Até quantos por cento cabem na janela de agora.</param>
    public void Show(int value, int fits)
    {
        _filling = true;
        _slider.Value = value;
        _filling = false;
        Write();
        _note.Text = value > fits ? Lang.T("sizeFits", fits) : "";
        _note.Visibility = _note.Text == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    void Write()
    {
        _back.Content = Value + "%";
        _back.IsEnabled = Value != Default;
        AutomationProperties.SetName(_back, $"{Value}%. {Lang.T("sizeBack")}");
    }
}
