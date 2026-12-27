using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CasualNoMore;

/// <summary>A moldura em miniatura. Com <see cref="Editable"/>, as áreas são escolhidas, movidas e esticadas.</summary>
public partial class LayoutPreview : UserControl
{
    /// <summary>Uma área. Muda no lugar, sem ser recriada, para não perder o foco do teclado.</summary>
    public sealed class Area(string kind) : Observable
    {
        StreamBox _box = new(kind, 0, 0, 0, 0);
        FrameworkElement? _drawing;
        bool _active, _selected;
        public string Kind { get; } = kind;
        public StreamBox Box { get => _box; set { if (Set(ref _box, value)) Raise(nameof(Size)); } }
        public FrameworkElement? Drawing { get => _drawing; set => Set(ref _drawing, value); }
        /// <summary>Sob o ponteiro ou com o foco do teclado.</summary>
        public bool Active { get => _active; set => Set(ref _active, value); }
        public bool Selected { get => _selected; set => Set(ref _selected, value); }
        public string Size => Lang.T("streamSize", Lang.T("area_" + Kind), Box.W, Box.H, Box.X, Box.Y);
        public void Relabel() => Raise(nameof(Size));
    }

    StreamController _stream = null!; // Attach
    CardPainter _painter = null!;
    List<Area> _areas = [];
    Area? _held; // a que está sendo arrastada
    Edges _edges;
    Point _from;
    StreamBox _start = null!;
    string _selected = "", _shown = "";

    /// <summary>Escolheram uma área.</summary>
    public event Action<string>? Picked;
    /// <summary>Uma área mudou de lugar ou de tamanho, e já foi salva.</summary>
    public event Action? Moved;
    /// <summary>O tamanho mostrado mudou.</summary>
    public event Action? HintChanged;

    public LayoutPreview()
    {
        InitializeComponent();
        PointerAt = e => e.GetPosition(Areas);
    }

    public bool Editable { get => Areas.IsEnabled; set => Areas.IsEnabled = Areas.IsHitTestVisible = value; }
    internal IReadOnlyList<Area> All => _areas;
    /// <summary>O tamanho e a posição da área escolhida; durante o arraste, os de agora.</summary>
    public string Hint => (_held ?? _areas.Find(a => a.Selected))?.Size ?? "";

    internal void Attach(StreamController stream, CardPainter painter)
    {
        (_stream, _painter) = (stream, painter);
        Refresh();
    }

    /// <summary>A área marcada; vazio = nenhuma.</summary>
    public string Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            foreach (var area in _areas) area.Selected = area.Kind == value;
            ShowNotice();
            HintChanged?.Invoke();
        }
    }

    /// <summary>Com um dos avisos escolhido, ele aparece no lugar que ocupa na live.</summary>
    void ShowNotice()
    {
        Notice.Children.Clear();
        foreach (var area in _areas) if (area.Drawing != null) area.Drawing.Visibility = Visibility.Visible;
        if (_selected == "mastery") Notice.Children.Add(_painter.Celebration());
        if (_selected != "alert") return;
        var box = StreamLayout.Alert(_stream.Options);
        // como na live: com o card transparente, o que o aviso cobre some enquanto ele aparece
        if (_stream.Options.StyleOf("targets").Opacity < 100)
            foreach (var area in _areas.Where(a => !a.Box.IsHole && StreamLayout.Overlap(a.Box, box))) area.Drawing!.Visibility = Visibility.Hidden;
        var card = _painter.Paint(box);
        card.Margin = new(box.X, box.Y, 0, 0);
        Notice.Children.Add(card);
    }

    /// <summary>Redesenha, se algo mudou desde a última vez.</summary>
    public void Refresh()
    {
        if (_held != null) return; // no meio de um arraste, a posição é a do ponteiro
        var state = _stream.State() + DateTime.Now.ToString("HHmm"); // o minuto, por causa do "há 5 minutos"
        if (state == _shown) return;
        _shown = state;
        var o = _stream.Options;
        var boxes = StreamLayout.Build(o);
        if (!_areas.Select(a => a.Kind).SequenceEqual(boxes.Select(b => b.Kind)))
            Areas.ItemsSource = _areas = boxes.Select(b => new Area(b.Kind)).ToList();
        foreach (var (area, box) in _areas.Zip(boxes))
        {
            area.Box = box;
            area.Drawing = _painter.Paint(box);
            area.Relabel();
        }
        Screen.Background = Theme.Brush($"#{o.Opacity * 255 / 100:X2}{Theme.Colors["Ground"][1..]}");
        Selected = _selected;
    }

    /// <summary>A área e as bordas sob o ponteiro. A de cima vale primeiro; o vão entre duas áreas conta para a mais próxima.</summary>
    internal (Area? Area, Edges Edges) At(Point p)
    {
        var pixel = Areas.ActualWidth / Math.Max(1, Areas.TranslatePoint(new(Areas.ActualWidth, 0), this).X - Areas.TranslatePoint(new(), this).X);
        var (inside, outside) = (8 * pixel, 2 * pixel);
        foreach (var area in _areas.AsEnumerable().Reverse())
        {
            var b = area.Box;
            var r = new Rect(b.X, b.Y, b.W, b.H);
            r.Inflate(outside, outside);
            if (!r.Contains(p)) continue;
            // numa área pequena, sobra sempre um meio para mover
            var (reachX, reachY) = (Math.Min(inside, b.W / 4.0), Math.Min(inside, b.H / 4.0));
            var edges = p.X <= b.X + reachX ? Edges.Left : p.X >= b.X + b.W - reachX ? Edges.Right : Edges.None;
            edges |= p.Y <= b.Y + reachY ? Edges.Top : p.Y >= b.Y + b.H - reachY ? Edges.Bottom : Edges.None;
            return (area, edges);
        }
        return (null, Edges.None);
    }

    static Cursor CursorOf(Edges edges) => edges switch
    {
        Edges.None => Cursors.SizeAll,
        Edges.Left or Edges.Right => Cursors.SizeWE,
        Edges.Top or Edges.Bottom => Cursors.SizeNS,
        Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => Cursors.SizeNWSE,
        _ => Cursors.SizeNESW,
    };

    void Highlight(Area? one) { foreach (var area in _areas) area.Active = area == one; }

    void Pick(Area area)
    {
        if (_selected == area.Kind) return;
        Selected = area.Kind;
        Picked?.Invoke(area.Kind);
    }

    /// <summary>Posição do ponteiro, em pixels da tela do OBS. Os testes trocam, para não usar o mouse de verdade.</summary>
    internal Func<MouseEventArgs, Point> PointerAt;

    void Areas_Down(object sender, MouseButtonEventArgs e)
    {
        if (Hold(PointerAt(e))) Areas.CaptureMouse();
        e.Handled = true;
    }

    internal bool Hold(Point point)
    {
        var (area, edges) = At(point);
        if (area == null) return false;
        (_held, _edges, _from, _start) = (area, edges, point, area.Box);
        (Areas.ItemContainerGenerator.ContainerFromItem(area) as UIElement)?.Focus();
        Pick(area);
        Highlight(area);
        HintChanged?.Invoke();
        return true;
    }

    void Areas_Move(object sender, MouseEventArgs e)
    {
        var point = PointerAt(e);
        if (_held != null) { DragTo(point); return; }
        var (area, edges) = At(point);
        Areas.Cursor = area == null ? null : CursorOf(edges);
        Highlight(area);
    }

    // O foco não pode rolar nada no meio do arraste: a área fugiria do ponteiro.
    void Areas_BringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = _held != null;

    internal void DragTo(Point point)
    {
        if (_held == null) return;
        var box = StreamLayout.Drag(_stream.Options, _start, _edges, point.X - _from.X, point.Y - _from.Y);
        if (box with { Scale = _held.Box.Scale } == _held.Box) return;
        _held.Box = StreamLayout.Rescale(_stream.Options, box);
        if (_edges != Edges.None) _held.Drawing = _painter.Paint(_held.Box); // mover não muda o desenho
        HintChanged?.Invoke();
    }

    void Areas_Up(object sender, MouseButtonEventArgs e)
    {
        Areas.ReleaseMouseCapture();
        Release();
    }

    void Areas_Lost(object sender, MouseEventArgs e) => Release();

    /// <summary>Soltou: salva e manda para o OBS. Um clique sem arrastar não muda nada.</summary>
    internal void Release()
    {
        if (_held is not { } area) return;
        _held = null;
        if (area.Box with { Scale = _start.Scale } == _start) HintChanged?.Invoke(); else Keep(area.Box);
    }

    void Keep(StreamBox box)
    {
        StreamLayout.Keep(_stream.Options, box);
        _stream.OptionsChanged();
        Moved?.Invoke();
    }

    void Areas_Leave(object sender, MouseEventArgs e) { if (_held == null) Highlight(Focused()); }

    Area? Focused() => Areas.IsKeyboardFocusWithin ? (Keyboard.FocusedElement as FrameworkElement)?.DataContext as Area : null;

    void Areas_Focus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_held != null) return;
        var area = (e.NewFocus as FrameworkElement)?.DataContext as Area;
        if (area != null) Pick(area);
        Highlight(area);
    }

    void Areas_KeyDown(object sender, KeyEventArgs e)
    {
        var (x, y) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0) };
        if ((x, y) == (0, 0) || _held != null || Focused() is not { } area) return;
        e.Handled = true;
        Nudge(area, x, y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
    }

    internal void Nudge(Area area, int x, int y, bool stretch)
    {
        // o jogo só muda de 16 em 16 pixels de largura, para a medida ser exata
        var step = stretch && area.Kind is ("game" or "webcam") ? 16 : 4;
        var edges = !stretch ? Edges.None : x != 0 ? Edges.Right : Edges.Bottom;
        var box = StreamLayout.Drag(_stream.Options, area.Box, edges, x * step, y * step, snap: false);
        if (box with { Scale = area.Box.Scale } != area.Box) Keep(box);
    }
}
