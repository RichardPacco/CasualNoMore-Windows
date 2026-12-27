using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Modo streamer, dentro da janela principal: liga a moldura e escolhe como ela fica. Tudo vale na hora no OBS.</summary>
public partial class StreamPanel : UserControl
{
    StreamController _stream = null!; // Attach, logo depois de criar a janela

    /// <summary>Clicaram no X.</summary>
    public event Action? CloseRequested;

    /// <summary>Uma área da prévia. Muda no lugar, sem ser recriada, para não perder o foco do teclado.</summary>
    public sealed class Area(string kind) : Observable
    {
        StreamBox _box = new(kind, 0, 0, 0, 0);
        bool _active, _selected;
        public string Kind { get; } = kind;
        public StreamBox Box { get => _box; set { if (Set(ref _box, value)) Raise(nameof(Size)); } }
        public bool Active { get => _active; set => Set(ref _active, value); }
        /// <summary>O card em edição no painel de estilo.</summary>
        public bool Selected { get => _selected; set => Set(ref _selected, value); }
        public CornerRadius Corner { get; private set; }
        public string Label { get; private set; } = "";
        public Brush? Fill { get; private set; }
        public Brush? Ink { get; private set; }
        public string Size => Lang.T("streamSize", Label, Box.W, Box.H, Box.X, Box.Y);

        /// <param name="style">null = espaço para o jogo, a webcam ou o chat.</param>
        public void Show(StreamBox box, CardStyle? style, int radius)
        {
            _box = box;
            Corner = new(Math.Min(radius, Math.Min(box.W, box.H) / 2));
            Label = Lang.T("area_" + Kind);
            Fill = Theme.Brush(Theme.Colors["Hover"]);
            Ink = Theme.Brush(Theme.Colors["Ink"]);
            if (style != null)
            {
                var colors = CardStyles.Colors(style, Theme.Colors);
                Fill = Theme.Brush($"#{style.Opacity * 255 / 100:X2}{colors.Back[1..]}");
                if (style.Opacity >= 50) Ink = Theme.Brush(colors.Name); // mais transparente que isso, vale o fundo da prévia
            }
            Raise("");
        }
    }

    public StreamPanel()
    {
        InitializeComponent();
        PointerAt = e => e.GetPosition(Preview);
    }

    public void Attach(StreamController stream)
    {
        _stream = stream;
        Look.Attach(stream);
        Look.Changed += ShowAreas;
        Refresh();
        Theme.Changed += Refresh;
        Lang.Changed += Refresh;
    }

    /// <summary>A janela fechou: para de acompanhar o tema e o idioma.</summary>
    public void Detach()
    {
        Look.Flush();
        Theme.Changed -= Refresh;
        Lang.Changed -= Refresh;
    }

    void Refresh()
    {
        var o = _stream.Options;
        (Wide.IsChecked, Tall.IsChecked) = (o.Wide, !o.Wide);
        (CamOff.IsChecked, CamWide.IsChecked, CamTall.IsChecked) = (!o.Webcam, o.Webcam && o.WebcamWide, o.Webcam && !o.WebcamWide);
        (ShowNext.IsChecked, ShowMissable.IsChecked, ShowHunting.IsChecked, ShowLast.IsChecked) = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        foreach (var button in new[] { Turn3, Turn5, Turn10 }) button.IsChecked = button.Tag.ToString() == o.Turn.ToString();
        OpacityBar.Value = o.Opacity;
        OpacityText.Text = $"{o.Opacity}%";
        HuntHint.Visibility = o.ShowHunting ? Visibility.Visible : Visibility.Hidden;
        (ChatOn.IsChecked, ChatOff.IsChecked) = (o.Chat, !o.Chat);
        (WallOn.IsChecked, WallOff.IsChecked) = (o.Wall, !o.Wall);
        (RecentOn.IsChecked, RecentOff.IsChecked) = (o.Recent == true, o.Recent != true);
        foreach (var button in new[] { CornerSquare, CornerRound, CornerRounder }) button.IsChecked = (string)button.Tag == o.Corners;
        ShowCornerHint();
        (MasteryFrame.IsChecked, MasteryFull.IsChecked) = (!o.FullMastery, o.FullMastery);
        if (CrownList.Children.Count == 0)
            foreach (var id in Crowns.All.Keys)
            {
                var picture = new Image { Source = Crowns.Image(id), Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Center };
                var label = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
                label.SetResourceReference(TextBlock.TextProperty, "T_crown_" + id);
                CrownList.Children.Add(new RadioButton { Tag = id, Content = new StackPanel { Margin = new(0, 5, 0, 6), Children = { picture, label } } });
            }
        foreach (RadioButton button in CrownList.Children)
        {
            button.IsChecked = (string)button.Tag == o.Crown;
            System.Windows.Automation.AutomationProperties.SetName(button, Lang.T("crown_" + button.Tag));
        }
        MasteryCover.Visibility = o.FullMastery ? Visibility.Visible : Visibility.Collapsed;
        (CoverAll.IsChecked, CoverGame.IsChecked) = (!o.MasteryOnGame, o.MasteryOnGame);
        MasteryHint.Text = Lang.T(o.MasteryOnGame ? "masteryGameHint" : "masteryAllHint");

        var running = _stream.IsRunning;
        Toggle.Content = Lang.T(running ? "turnOff" : "turnOn");
        Toggle.Style = (Style)FindResource(running ? typeof(Button) : "Primary");
        Status.Text = _stream.Failed ? Lang.T("streamBusy", o.Port) : Lang.T(running ? "streamOn" : "streamOff");
        Status.SetResourceReference(ForegroundProperty, _stream.Failed ? "Danger" : running ? "RarityUncommon" : "Dim");
        Address.Text = _stream.Address;
        Open.IsEnabled = Test.IsEnabled = TestMany.IsEnabled = TestMastery.IsEnabled = running;

        var boxes = StreamLayout.Build(o);
        Steps.Text = Lang.T("streamSteps");
        if (!_areas.Select(a => a.Kind).SequenceEqual(boxes.Select(b => b.Kind)))
            Preview.ItemsSource = _areas = boxes.Select(b => new Area(b.Kind)).ToList();
        ShowAreas();
        Look.Refresh();
        Restore.Visibility = StreamLayout.IsCustom(o) ? Visibility.Visible : Visibility.Collapsed;
        ShowHint();
        // As mesmas áreas nas duas telas mais comuns; a página se ajusta sozinha, mas as outras fontes do OBS precisam dos números.
        Sizes.Text = string.Join("\n\n", new[] { 1080, 1440 }.Select(height =>
        {
            int Scaled(int v) => (int)Math.Round(v * height / (double)StreamLayout.Height);
            return Lang.T("streamSizes", height + "p") + "\n" + string.Join("\n", boxes.Where(b => b.IsHole)
                .Select(b => Lang.T("streamSize", Lang.T("area_" + b.Kind), Scaled(b.W), Scaled(b.H), Scaled(b.X), Scaled(b.Y))));
        }));
    }

    // ---------- esticar, diminuir e mover na prévia ----------

    List<Area> _areas = [];
    Area? _held; // a que está sendo arrastada
    Edges _edges;
    Point _from;
    StreamBox _start = null!;

    /// <summary>Durante o arraste, o tamanho; parado, como se faz.</summary>
    void ShowHint()
    {
        var area = _held ?? _areas.Find(a => a.Active && Preview.IsKeyboardFocusWithin);
        DragHint.Text = area?.Size ?? Lang.T("streamDrag");
    }

    /// <summary>A área e as bordas sob o ponteiro. A de cima vale primeiro; o vão entre duas áreas conta para a mais próxima.</summary>
    internal (Area? Area, Edges Edges) At(Point p)
    {
        var pixel = Preview.Width / Math.Max(1, Preview.TranslatePoint(new(Preview.Width, 0), this).X - Preview.TranslatePoint(new(), this).X);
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

    void SelectCard(Area area)
    {
        if (area.Box.IsHole) return; // só os cards têm estilo
        Look.Select(area.Kind);
        foreach (var a in _areas) a.Selected = a == area;
    }

    void Highlight(Area? one) { foreach (var area in _areas) area.Active = area == one; }

    /// <summary>Posição do ponteiro na prévia, em pixels da tela do OBS. Os testes trocam, para não usar o mouse de verdade.</summary>
    internal Func<MouseEventArgs, Point> PointerAt;

    void Preview_Down(object sender, MouseButtonEventArgs e)
    {
        var point = PointerAt(e);
        if (Hold(point)) Preview.CaptureMouse();
        e.Handled = true;
    }

    internal bool Hold(Point point)
    {
        var (area, edges) = At(point);
        if (area == null) return false;
        (_held, _edges, _from, _start) = (area, edges, point, area.Box);
        (Preview.ItemContainerGenerator.ContainerFromItem(area) as UIElement)?.Focus();
        SelectCard(area);
        Highlight(area);
        ShowHint();
        return true;
    }

    void Preview_Move(object sender, MouseEventArgs e)
    {
        var point = PointerAt(e);
        if (_held != null) { DragTo(point); return; }
        var (area, edges) = At(point);
        Preview.Cursor = area == null ? null : CursorOf(edges);
        Highlight(area);
    }

    // O foco não pode rolar o painel no meio do arraste: a área fugiria do ponteiro.
    void Preview_BringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = _held != null;

    internal void DragTo(Point point)
    {
        if (_held == null) return;
        _held.Box = StreamLayout.Drag(_stream.Options, _start, _edges, point.X - _from.X, point.Y - _from.Y);
        ShowHint();
    }

    void Preview_Up(object sender, MouseButtonEventArgs e)
    {
        Preview.ReleaseMouseCapture();
        Release();
    }

    void Preview_Lost(object sender, MouseEventArgs e) => Release();

    /// <summary>Soltou: salva e manda para o OBS. Um clique sem arrastar não muda nada.</summary>
    internal void Release()
    {
        if (_held is not { } area) return;
        _held = null;
        if (area.Box with { Scale = _start.Scale } == _start) ShowHint(); else Keep(area.Box);
    }

    void Keep(StreamBox box)
    {
        StreamLayout.Keep(_stream.Options, box);
        _stream.OptionsChanged();
        Refresh();
    }

    void Preview_Leave(object sender, MouseEventArgs e) { if (_held == null) Highlight(Focused()); }

    Area? Focused() => (Keyboard.FocusedElement as FrameworkElement)?.DataContext as Area;

    void Preview_Focus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_held != null) return;
        var area = (e.NewFocus as FrameworkElement)?.DataContext as Area;
        if (area != null) SelectCard(area);
        Highlight(area);
        ShowHint();
    }

    void Preview_KeyDown(object sender, KeyEventArgs e)
    {
        var (x, y) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0) };
        if ((x, y) == (0, 0) || _held != null || Focused() is not { } area) return;
        e.Handled = true;
        Nudge(area, x, y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
    }

    internal void Nudge(Area area, int x, int y, bool stretch)
    {
        // o jogo só muda de 16 em 16 pixels de largura, para a medida ser exata
        var step = (stretch && area.Kind is ("game" or "webcam") ? 16 : 4);
        var edges = !stretch ? Edges.None : x != 0 ? Edges.Right : Edges.Bottom;
        var box = StreamLayout.Drag(_stream.Options, area.Box, edges, x * step, y * step, snap: false);
        if (box with { Scale = area.Box.Scale } != area.Box) Keep(box);
    }

    void Restore_Click(object sender, RoutedEventArgs e)
    {
        StreamLayout.Reset(_stream.Options);
        _stream.OptionsChanged();
        Refresh();
    }

    /// <summary>Redesenha as áreas da prévia com a posição e o estilo atuais.</summary>
    void ShowAreas()
    {
        var o = _stream.Options;
        if (_areas.All(a => a.Kind != Look.Kind)) Look.Select("targets"); // o card em edição saiu da moldura
        foreach (var (area, box) in _areas.Zip(StreamLayout.Build(o)))
        {
            area.Show(box, box.IsHole ? null : o.StyleOf(box.Kind), o.Radius);
            area.Selected = area.Kind == Look.Kind;
        }
    }

    void Option_Click(object sender, RoutedEventArgs e)
    {
        var o = _stream.Options;
        if (sender == Wide || sender == Tall) o.Wide = sender == Wide;
        else if (sender == Turn3 || sender == Turn5 || sender == Turn10) o.Turn = int.Parse((string)((FrameworkElement)sender).Tag);
        else if (sender == CamOff) o.Webcam = false;
        else if (sender == CamWide || sender == CamTall) (o.Webcam, o.WebcamWide) = (true, sender == CamWide);
        else if (sender == ChatOn || sender == ChatOff) o.Chat = sender == ChatOn;
        else if (sender == WallOn || sender == WallOff) o.Wall = sender == WallOn;
        else if (sender == RecentOn || sender == RecentOff) o.Recent = sender == RecentOn;
        else if (sender == MasteryFrame || sender == MasteryFull) o.FullMastery = sender == MasteryFull;
        else if (sender == CoverAll || sender == CoverGame) o.MasteryOnGame = sender == CoverGame;
        else if (CrownList.Children.Contains((UIElement)sender)) o.Crown = (string)((FrameworkElement)sender).Tag;
        else o.Corners = (string)((FrameworkElement)sender).Tag;
        _stream.OptionsChanged();
        Refresh();
    }

    void ShowCornerHint() =>
        CornerHint.Visibility = _stream.Options.Opacity < 50 && _stream.Options.Radius > 0 ? Visibility.Visible : Visibility.Collapsed;

    void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var value = (int)Math.Round(e.NewValue);
        if (_stream == null || value == _stream.Options.Opacity) return; // ainda abrindo, ou só mostrando o valor salvo
        _stream.Options.Opacity = value;
        OpacityText.Text = $"{value}%";
        ShowCornerHint();
        _stream.OptionsChanged();
    }

    void Slot_Click(object sender, RoutedEventArgs e)
    {
        var o = _stream.Options;
        var before = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) =
            (ShowNext.IsChecked == true, ShowMissable.IsChecked == true, ShowHunting.IsChecked == true, ShowLast.IsChecked == true);
        // Pelo menos uma: um card vazio não faz sentido.
        if (o.Slots() == 0) (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) = before;
        _stream.OptionsChanged();
        Refresh();
    }

    void Toggle_Click(object sender, RoutedEventArgs e)
    {
        _stream.SetEnabled(!_stream.IsRunning);
        Refresh();
    }

    void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    void Test_Click(object sender, RoutedEventArgs e) => _stream.TestAlert();

    void TestMany_Click(object sender, RoutedEventArgs e) => _stream.TestAlert(3);

    void TestMastery_Click(object sender, RoutedEventArgs e) => _stream.TestMastery();

    void Open_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(_stream.Address) { UseShellExecute = true });

    void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_stream.Address);
            Copy.Content = Lang.T("copied");
        }
        catch (COMException) { /* outro programa está usando a área de transferência */ }
    }
}
