using System.Windows.Controls;
using System.Windows.Input;

namespace CasualNoMore;

/// <summary>Uma barra que anda de passo em passo. Apertar em qualquer ponto leva o marcador até ali, e arrastar o leva junto.</summary>
public sealed class DragBar : Slider
{
    const double Marker = 22;

    public DragBar()
    {
        (IsSnapToTickEnabled, Height, Cursor) = (true, 36, Cursors.Hand);
        SetResourceReference(StyleProperty, "DragBar");
        PreviewMouseLeftButtonDown += (_, e) => { Focus(); CaptureMouse(); PickAt(e.GetPosition(this).X); e.Handled = true; };
        PreviewMouseMove += (_, e) => { if (IsMouseCaptured) PickAt(e.GetPosition(this).X); };
        PreviewMouseLeftButtonUp += (_, _) => ReleaseMouseCapture();
    }

    internal void PickAt(double x)
    {
        // o marcador anda só na parte útil
        var part = Math.Clamp((x - Marker / 2) / Math.Max(1, ActualWidth - Marker), 0, 1);
        Value = Minimum + Math.Round(part * (Maximum - Minimum) / TickFrequency) * TickFrequency;
    }
}
