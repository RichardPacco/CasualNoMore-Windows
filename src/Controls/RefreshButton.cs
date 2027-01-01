using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Glyph = System.Windows.Shapes.Path;

namespace CasualNoMore;

/// <summary>
/// Atualizar, dentro de uma tela. Gira e diz que está atualizando por pelo menos uma volta: uma resposta rápida não pode parecer que o clique não valeu.
/// </summary>
public sealed class RefreshButton : Button
{
    static readonly TimeSpan Turn = TimeSpan.FromMilliseconds(800);
    readonly TextBlock _text = new() { FontSize = 13, Margin = new(7, 0, 0, 0) };
    readonly RotateTransform _angle = new();
    readonly DispatcherTimer _hold = new() { Interval = Turn };
    bool _wanted;

    /// <summary>Com as animações do Windows desligadas, só o texto muda.</summary>
    public bool IsBusy { get; private set; }

    public RefreshButton()
    {
        SetResourceReference(StyleProperty, "Tool");
        var glyph = new Glyph { StrokeThickness = 1.6, Width = 14, Height = 14, RenderTransformOrigin = new(0.5, 0.5), RenderTransform = _angle };
        glyph.SetResourceReference(StyleProperty, "Icon");
        glyph.SetResourceReference(Glyph.DataProperty, "RefreshIcon");
        glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "ToolGlyph");
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { glyph, _text } };
        _hold.Tick += (_, _) => { _hold.Stop(); if (!_wanted) Set(false); };
        Set(false);
    }

    protected override void OnClick()
    {
        Show(true); // mesmo que não haja o que buscar
        _wanted = false;
        base.OnClick();
    }

    public void Show(bool busy)
    {
        _wanted = busy;
        if (busy && !IsBusy) { _hold.Stop(); _hold.Start(); Set(true); }
        else if (!busy && IsBusy && !_hold.IsEnabled) Set(false);
        else Write(); // o idioma pode ter mudado
    }

    void Set(bool busy)
    {
        (IsBusy, IsEnabled) = (busy, !busy);
        _angle.BeginAnimation(RotateTransform.AngleProperty, busy && Motion.On ? new DoubleAnimation(0, 360, Turn) { RepeatBehavior = RepeatBehavior.Forever } : null);
        Write();
    }

    void Write()
    {
        _text.Text = Lang.T(IsBusy ? "refreshing" : "refresh");
        AutomationProperties.SetName(this, _text.Text);
    }
}
