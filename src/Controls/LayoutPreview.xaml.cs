using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CasualNoMore;

/// <summary>A moldura em miniatura. Com <see cref="Editable"/>, as áreas são escolhidas, movidas e esticadas.</summary>
public partial class LayoutPreview : UserControl
{
    /// <summary>Uma área. Muda no lugar, sem ser recriada, para não perder o foco do teclado.</summary>
    public sealed class Area(string kind) : Observable
    {
        StreamBox _box = new(kind, 0, 0, 0, 0);
        FrameworkElement? _drawing;
        Geometry? _cut;
        bool _active, _selected;
        public string Kind { get; } = kind;
        public StreamBox Box { get => _box; set { if (Set(ref _box, value)) Raise(nameof(Size)); } }
        public FrameworkElement? Drawing { get => _drawing; set => Set(ref _drawing, value); }
        /// <summary>O que aparece do desenho: um espaço por cima abre um buraco nele. null = tudo.</summary>
        public Geometry? Cut { get => _cut; set => Set(ref _cut, value); }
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
    bool _dragging; // o ponteiro já saiu do lugar do clique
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
        foreach (var edges in new[] { Edges.Left | Edges.Top, Edges.Top, Edges.Right | Edges.Top, Edges.Right, Edges.Right | Edges.Bottom, Edges.Bottom, Edges.Left | Edges.Bottom, Edges.Left })
        {
            var grip = new Rectangle
            {
                Tag = edges,
                HorizontalAlignment = edges.HasFlag(Edges.Left) ? HorizontalAlignment.Left : edges.HasFlag(Edges.Right) ? HorizontalAlignment.Right : HorizontalAlignment.Center,
                VerticalAlignment = edges.HasFlag(Edges.Top) ? VerticalAlignment.Top : edges.HasFlag(Edges.Bottom) ? VerticalAlignment.Bottom : VerticalAlignment.Center,
            };
            grip.SetResourceReference(Shape.StrokeProperty, "Accent");
            Handles.Children.Add(grip);
        }
        SizeChanged += (_, _) => ShowHandles();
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
            ShowHandles();
            ShowNotice();
            HintChanged?.Invoke();
        }
    }

    /// <summary>Quantos pixels da moldura cabem em um da tela.</summary>
    double Unit => ActualWidth > 0 ? Math.Max(1, StreamLayout.Width / Math.Min(ActualWidth, ActualHeight * StreamLayout.Width / StreamLayout.Height)) : 1;

    const double Grip = 9, GripOver = 13, Reach = 7, DragStart = 4; // em pixels da tela: a alça, a alça sob o ponteiro, até onde ela alcança e quanto mover para começar a arrastar

    /// <summary>Põe o contorno e as alças na área escolhida. A que está sob o ponteiro cresce e se enche: é ali que o clique estica.</summary>
    void ShowHandles()
    {
        var area = Editable ? _areas.Find(a => a.Selected) : null;
        Handles.Visibility = area == null ? Visibility.Collapsed : Visibility.Visible;
        if (area == null) return;
        var (b, unit) = (area.Box, Unit);
        (Handles.Width, Handles.Height) = (b.W, b.H);
        Canvas.SetLeft(Handles, b.X);
        Canvas.SetTop(Handles, b.Y);
        Outline.StrokeThickness = 1.5 * unit;
        Outline.Margin = new(-1.5 * unit); // por fora: não esconde a borda da área
        foreach (var grip in Handles.Children.OfType<Rectangle>().Where(r => r != Outline))
        {
            var edges = (Edges)grip.Tag;
            var over = area == _over.Area && edges == _over.Edges;
            var size = (over ? GripOver : Grip) * unit;
            (grip.Width, grip.Height, grip.StrokeThickness, grip.RadiusX, grip.RadiusY) = (size, size, 1.5 * unit, 2 * unit, 2 * unit);
            grip.Margin = new(edges.HasFlag(Edges.Left) ? -size / 2 : 0, edges.HasFlag(Edges.Top) ? -size / 2 : 0, edges.HasFlag(Edges.Right) ? -size / 2 : 0, edges.HasFlag(Edges.Bottom) ? -size / 2 : 0);
            grip.SetResourceReference(Shape.FillProperty, over ? "Accent" : "Ground");
            // numa área pequena, as do meio encostariam nas dos cantos
            var room = edges is Edges.Top or Edges.Bottom ? b.W : edges is Edges.Left or Edges.Right ? b.H : double.MaxValue;
            grip.Visibility = room >= 4 * Grip * unit ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Recorta cada área onde o jogo, a webcam ou o chat estão por cima dela, como na página.</summary>
    void Cut()
    {
        for (var i = 0; i < _areas.Count; i++)
        {
            var b = _areas[i].Box;
            Geometry? cut = null;
            foreach (var hole in _areas.Skip(i + 1).Select(a => a.Box).Where(h => h.IsHole && StreamLayout.Overlap(b, h)))
            {
                var radius = Math.Min(_stream.Options.Radius, Math.Min(hole.W, hole.H) / 2.0);
                cut = Geometry.Combine(cut ?? new RectangleGeometry(new(0, 0, b.W, b.H)), new RectangleGeometry(new(hole.X - b.X, hole.Y - b.Y, hole.W, hole.H), radius, radius), GeometryCombineMode.Exclude, null);
            }
            cut?.Freeze();
            _areas[i].Cut = cut;
        }
    }

    /// <summary>Com um dos avisos escolhido, ele aparece no lugar que ocupa na live.</summary>
    void ShowNotice()
    {
        Notice.Children.Clear();
        foreach (var area in _areas) if (area.Drawing != null) area.Drawing.Visibility = Visibility.Visible;
        if (_selected is not ("alert" or "mastery") || !_stream.Options.Has(_selected)) return;
        if (_selected == "mastery") { Notice.Children.Add(_painter.Celebration()); return; }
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
        // além do que vai para a página: os avisos, que ela só recebe na hora, e o minuto, por causa do "há 5 minutos"
        var o = _stream.Options;
        var state = _stream.State() + (o.UnlockAlert, o.MasteryAlert, o.FullMastery, o.MasteryOnGame) + DateTime.Now.ToString("HHmm");
        if (state == _shown) return;
        _shown = state;
        var boxes = StreamLayout.Build(o);
        if (!_areas.Select(a => a.Kind).SequenceEqual(boxes.Select(b => b.Kind)))
            Areas.ItemsSource = _areas = boxes.Select(b => new Area(b.Kind)).ToList();
        foreach (var (area, box) in _areas.Zip(boxes))
        {
            area.Box = box;
            area.Drawing = _painter.Paint(box);
            area.Relabel();
        }
        Cut();
        Screen.Background = Theme.Brush($"#{o.Opacity * 255 / 100:X2}{Theme.Colors["Ground"][1..]}");
        Selected = _selected;
    }

    /// <summary>
    /// A área e as bordas sob o ponteiro. As alças da área escolhida valem primeiro, mesmo que outra esteja por cima; depois, a área de cima.
    /// O vão entre duas áreas conta para a mais próxima.
    /// </summary>
    internal (Area? Area, Edges Edges) At(Point p)
    {
        var unit = Unit;
        if (_areas.Find(a => a.Selected) is { } chosen && Near(chosen.Box, p, Reach * unit, Reach * unit) is not (null or Edges.None) and var held) return (chosen, held.Value);
        foreach (var area in _areas.AsEnumerable().Reverse())
            if (Near(area.Box, p, 8 * unit, 2 * unit) is { } edges) return (area, edges);
        return (null, Edges.None);
    }

    /// <summary>As bordas da área perto do ponto; nenhuma = no meio dela; null = fora.</summary>
    static Edges? Near(StreamBox b, Point p, double inside, double outside)
    {
        var r = new Rect(b.X, b.Y, b.W, b.H);
        r.Inflate(outside, outside);
        if (!r.Contains(p)) return null;
        // numa área pequena, sobra sempre um meio para mover
        var (reachX, reachY) = (Math.Min(inside, b.W / 4.0), Math.Min(inside, b.H / 4.0));
        var edges = p.X <= b.X + reachX ? Edges.Left : p.X >= b.X + b.W - reachX ? Edges.Right : Edges.None;
        return edges | (p.Y <= b.Y + reachY ? Edges.Top : p.Y >= b.Y + b.H - reachY ? Edges.Bottom : Edges.None);
    }

    static Cursor CursorOf(Edges edges) => edges switch
    {
        Edges.None => Cursors.SizeAll,
        Edges.Left or Edges.Right => Cursors.SizeWE,
        Edges.Top or Edges.Bottom => Cursors.SizeNS,
        Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => Cursors.SizeNWSE,
        _ => Cursors.SizeNESW,
    };

    (Area? Area, Edges Edges) _over; // o que está sob o ponteiro

    void Highlight(Area? one, Edges edges = Edges.None)
    {
        foreach (var area in _areas) area.Active = area == one && !area.Selected; // a escolhida já tem o contorno
        if (_over == (one, edges)) return;
        _over = (one, edges);
        ShowHandles();
    }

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
        (_held, _edges, _from, _start, _dragging) = (area, edges, point, area.Box, false);
        (Areas.ItemContainerGenerator.ContainerFromItem(area) as UIElement)?.Focus();
        Pick(area);
        Highlight(area, edges);
        HintChanged?.Invoke();
        return true;
    }

    void Areas_Move(object sender, MouseEventArgs e)
    {
        var point = PointerAt(e);
        if (_held != null) { DragTo(point); return; }
        var (area, edges) = At(point);
        Areas.Cursor = area == null ? null : CursorOf(edges);
        Highlight(area, edges);
    }

    // O foco não pode rolar nada no meio do arraste: a área fugiria do ponteiro.
    void Areas_BringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = _held != null;

    internal void DragTo(Point point)
    {
        if (_held == null) return;
        var (dx, dy) = (point.X - _from.X, point.Y - _from.Y);
        // a mão treme um ou dois pixels num clique: só é arraste depois disso
        _dragging |= Math.Max(Math.Abs(dx), Math.Abs(dy)) >= DragStart * Unit;
        if (!_dragging) return;
        var box = StreamLayout.Drag(_stream.Options, _start, _edges, dx, dy);
        if (box with { Scale = _held.Box.Scale } == _held.Box) return;
        _held.Box = StreamLayout.Rescale(_stream.Options, box);
        if (_edges != Edges.None) _held.Drawing = _painter.Paint(_held.Box); // mover não muda o desenho
        Cut();
        ShowHandles();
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
