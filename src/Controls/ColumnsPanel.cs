using System.Windows;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>Enche uma coluna de cima para baixo e passa para a seguinte. Só vale o que coube inteiro: quem usa tira o resto.</summary>
public sealed class ColumnsPanel : Panel
{
    const double Gap = 40;
    int _columns = 1;
    readonly List<Rect> _places = [];

    public int Columns
    {
        get => _columns;
        set { if (_columns != value) { _columns = value; InvalidateMeasure(); } }
    }

    /// <summary>Quantas couberam.</summary>
    public int Fits => _places.Count;
    /// <summary>A altura que sobrou na última coluna, onde a seguinte não coube.</summary>
    public double Left { get; private set; }

    protected override Size MeasureOverride(Size room)
    {
        var width = Math.Max(0, (room.Width - Gap * (Columns - 1)) / Columns);
        var (column, top, tallest) = (0, 0.0, 0.0);
        _places.Clear();
        Left = room.Height;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new(width, double.PositiveInfinity)); // todas, mesmo as que não cabem: o WPF exige
            var height = child.DesiredSize.Height;
            if (column == Columns) continue;
            if (top + height > room.Height + 0.5)
            {
                if (column + 1 == Columns || height > room.Height + 0.5) { column = Columns; continue; }
                (column, top) = (column + 1, 0);
            }
            _places.Add(new(column * (width + Gap), top, width, height));
            top += height;
            Left = room.Height - top;
            tallest = Math.Max(tallest, top);
        }
        return new(room.Width, tallest);
    }

    protected override Size ArrangeOverride(Size size)
    {
        for (var i = 0; i < InternalChildren.Count; i++) InternalChildren[i].Arrange(i < _places.Count ? _places[i] : default);
        return size;
    }
}
