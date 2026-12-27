using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CasualNoMore;

/// <summary>O modo streamer, na janela toda: montar a moldura, acompanhar a live e conectar ao OBS. Tudo vale na hora no OBS.</summary>
public partial class StreamView : UserControl
{
    /// <summary>O que dá para escolher, ligar e desligar na lista, com o ícone.</summary>
    static readonly (string Kind, string Icon, string Text)[] Kinds =
    [
        ("game", "GameIcon", "area_game"), ("webcam", "CameraIcon", "area_webcam"), ("chat", "ChatIcon", "area_chat"),
        ("progress", "BarIcon", "area_progress"), ("targets", "TrophyIcon", "area_targets"), ("wall", "GridIcon", "area_wall"), ("recent", "ListIcon", "item_recent"),
        ("alert", "BellIcon", "item_alert"), ("mastery", "CrownIcon", "item_mastery"),
    ];
    static bool IsAlert(string kind) => kind is "alert" or "mastery";

    /// <summary>Uma conquista ganha nesta live.</summary>
    public sealed record Unlock(int Id, string Title, LazyImage Badge, string When);

    /// <summary>Uma das conquistas que o card está alternando.</summary>
    public sealed record Slot(string Kind, string Label, AchievementItem Item);

    StreamController _stream = null!; // Attach, logo depois de criar a janela
    MainViewModel _model = null!;
    ImageCache _images = null!;
    readonly Dictionary<string, RadioButton> _items = [];
    readonly Dictionary<string, CheckBox> _switches = [];
    readonly Dictionary<string, Grid> _rows = [];
    readonly ObservableCollection<AchievementItem> _hunts = [];
    string _kind = "targets", _minute = "";
    int _clients = -1;
    bool _filling, _copied;

    /// <summary>Voltar às conquistas.</summary>
    public event Action? CloseRequested;

    public StreamView() => InitializeComponent();

    /// <summary>O item escolhido na lista.</summary>
    internal string Kind => _kind;

    internal void Attach(StreamController stream, MainViewModel model, ImageCache images)
    {
        (_stream, _model, _images) = (stream, model, images);
        var painter = new CardPainter(stream, images);
        foreach (var preview in new[] { Preview, ObsPreview }) preview.Attach(stream, painter);
        FillItems();
        FillModels();
        FillCrowns();
        HuntList.ItemsSource = _hunts;
        Look.Attach(stream);
        Look.Changed += () => Preview.Refresh();
        SpaceEdge.Changed += later =>
        {
            if (later) stream.OptionsChanging(); else stream.OptionsChanged();
            Preview.Refresh();
        };
        Preview.Picked += Choose;
        Preview.HintChanged += () => DragHint.Text = Preview.Hint;
        Choose(_kind);
        IsVisibleChanged += (_, _) => Refresh();
        model.Refreshed += Refresh; // jogo, opções, idioma
        stream.PropertyChanged += (_, _) => Refresh(); // ligou, desligou ou ganhou uma conquista
        Theme.Changed += Refresh;
        Refresh();
    }

    /// <summary>A janela fechou.</summary>
    public void Detach()
    {
        _model.Refreshed -= Refresh;
        Theme.Changed -= Refresh;
    }

    // ---------- listas montadas uma vez ----------

    void FillItems()
    {
        foreach (var (kind, icon, text) in Kinds)
        {
            var item = new RadioButton { Name = "Item_" + kind, Tag = FindResource(icon), Style = (Style)FindResource("Item"), Height = 36 };
            item.SetResourceReference(ContentProperty, "T_" + text);
            item.DataContext = kind;
            _items[kind] = item;
            var toggle = _switches[kind] = new CheckBox { Name = "Show_" + kind, DataContext = kind, Style = (Style)FindResource("Switch"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            toggle.Click += Switch_Click;
            var row = _rows[kind] = new Grid { Margin = new(0, 1, 0, 1), Children = { item, toggle } };
            if (IsAlert(kind)) Alerts.Children.Add(row); // as áreas entram na ordem delas: ver ShowOrder
        }
    }

    /// <summary>Cada modelo é um botão com a miniatura das áreas dele.</summary>
    void FillModels()
    {
        foreach (var id in StreamModels.All)
        {
            var o = new StreamOptions();
            StreamModels.Apply(id, o);
            var map = new Canvas { Width = StreamLayout.Width, Height = StreamLayout.Height };
            foreach (var box in StreamLayout.Build(o))
            {
                var area = new Rectangle { Width = box.W, Height = box.H, RadiusX = o.Radius * 1.5, RadiusY = o.Radius * 1.5 };
                area.SetResourceReference(Shape.FillProperty, box.Kind == "game" ? "Accent" : box.IsHole ? "Dim" : "Gold");
                if (box.Kind == "game") area.Opacity = 0.35;
                Canvas.SetLeft(area, box.X);
                Canvas.SetTop(area, box.Y);
                map.Children.Add(area);
            }
            var picture = new Viewbox { Child = map, Height = 66, Margin = new(0, 0, 0, 7) };
            var name = new TextBlock { FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center };
            name.SetResourceReference(TextBlock.TextProperty, "T_model_" + id);
            var button = new Button { Name = "Model_" + id, DataContext = id, Height = double.NaN, Padding = new(6, 8, 6, 8), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new(0, 0, 10, 0), Content = new StackPanel { Children = { picture, name } } };
            button.SetResourceReference(AutomationProperties.NameProperty, "T_model_" + id);
            button.Click += (_, _) => _stream.ApplyModel(id);
            Models.Children.Add(button);
        }
    }

    void FillCrowns()
    {
        foreach (var id in Crowns.All.Keys)
        {
            var picture = new Image { Source = Crowns.Image(id), Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Center };
            var label = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            label.SetResourceReference(TextBlock.TextProperty, "T_crown_" + id);
            var button = new RadioButton { Tag = id, Content = new StackPanel { Margin = new(0, 5, 0, 6), Children = { picture, label } } };
            button.SetResourceReference(AutomationProperties.NameProperty, "T_crown_" + id);
            CrownList.Children.Add(button);
        }
    }

    // ---------- mostrar ----------

    void Refresh()
    {
        if (!IsVisible || _stream == null) return; // ao abrir, atualiza tudo
        _filling = true;
        ShowState();
        // Visibility, e não IsVisible: a da aba só muda depois do aviso de que esta tela apareceu
        if (Build.Visibility == Visibility.Visible) ShowBuild();
        if (Live.Visibility == Visibility.Visible) ShowLive();
        if (Obs.Visibility == Visibility.Visible) ShowObs();
        _filling = false;
    }

    void ShowState()
    {
        var running = _stream.IsRunning;
        State.Text = Lang.T(_stream.Failed ? "stateBusy" : running ? "stateOn" : "stateOff");
        State.SetResourceReference(ForegroundProperty, _stream.Failed ? "Danger" : running ? "RarityUncommon" : "Soft");
        Toggle.Content = Lang.T(running ? "turnOff" : "turnOn");
        Toggle.Style = (Style)FindResource(running ? typeof(Button) : "Primary");
        Problem.Visibility = _stream.Failed ? Visibility.Visible : Visibility.Collapsed;
        ProblemText.Text = _stream.Failed ? Lang.T("streamBusy", _stream.Options.Port) : "";
        foreach (var button in new[] { Test, TestMany, TestMastery, LiveTest, LiveTestMany, LiveTestMastery, Open })
        {
            var kind = button == TestMastery || button == LiveTestMastery ? "mastery" : button == Open ? "" : "alert";
            var on = kind == "" || _stream.Options.Has(kind);
            button.IsEnabled = running && on;
            button.ToolTip = !running ? Lang.T("tryOff") : on ? null : Lang.T("tryAlertOff");
        }
    }

    /// <summary>A lista mostra as áreas como camadas: quem está mais acima fica por cima.</summary>
    void ShowOrder()
    {
        var order = StreamLayout.Order(_stream.Options);
        order.Reverse();
        var rows = order.Select(kind => _rows[kind]).ToList();
        if (Items.Children.Cast<Grid>().SequenceEqual(rows)) return;
        Items.Children.Clear();
        foreach (var row in rows) Items.Children.Add(row);
    }

    void ShowBuild()
    {
        var o = _stream.Options;
        ShowOrder();
        foreach (var (kind, toggle) in _switches)
        {
            toggle.IsChecked = o.Has(kind);
            AutomationProperties.SetName(toggle, Lang.T(IsAlert(kind) ? "streamToggleAlert" : "streamToggle", _items[kind].Content));
        }
        (Wide.IsChecked, Tall.IsChecked) = (o.Wide, !o.Wide);
        (CamWide.IsChecked, CamTall.IsChecked) = (o.WebcamWide, !o.WebcamWide);
        foreach (var button in new[] { CornerSquare, CornerRound, CornerRounder }) button.IsChecked = (string)button.Tag == o.Corners;
        foreach (var button in new[] { Turn3, Turn5, Turn10 }) button.IsChecked = (string)button.Tag == o.Turn.ToString();
        (ShowNext.IsChecked, ShowMissable.IsChecked, ShowHunting.IsChecked, ShowLast.IsChecked) = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        OpacityBar.Value = o.Opacity;
        OpacityText.Text = $"{o.Opacity}%";
        CornerHelp.Attention = o.Opacity < 50 && o.Radius > 0; // com estas opções, o canto não sai como na prévia
        (MasteryFrame.IsChecked, MasteryFull.IsChecked) = (!o.FullMastery, o.FullMastery);
        MasteryCover.Visibility = Show(o.FullMastery && o.Game); // sem o jogo na moldura, só dá para cobrir tudo
        (CoverAll.IsChecked, CoverGame.IsChecked) = (!o.MasteryOnGame, o.MasteryOnGame);
        foreach (RadioButton button in CrownList.Children) button.IsChecked = (string)button.Tag == o.Crown;
        Restore.Visibility = Show(StreamLayout.IsCustom(o));
        Previous.Visibility = Show(_stream.HasPrevious);

        // as opções do que está escolhido
        var (space, card) = (_kind is "game" or "webcam" or "chat", CardStyles.Formats.ContainsKey(_kind));
        ItemTitle.Text = (string)_items[_kind].Content;
        ItemHelp.Text = _kind == "targets" ? Lang.T("targetsHelp") : _kind == "alert" ? Lang.T("alertHelp") : "";
        OffNote.Visibility = Show(!o.Has(_kind));
        OffNote.Text = Lang.T(IsAlert(_kind) ? "stateOff" : "spaceOff");
        LayerPanel.Visibility = Show(!IsAlert(_kind) && o.Has(_kind));
        (Forward.IsEnabled, Backward.IsEnabled) = IsAlert(_kind) ? (false, false) : (StreamLayout.CanMove(o, _kind, forward: true), StreamLayout.CanMove(o, _kind, forward: false));
        SpacePanel.Visibility = Show(space);
        RatioPanel.Visibility = Show(_kind is "game" or "webcam");
        GameRatio.Visibility = Show(_kind == "game");
        CamRatio.Visibility = Show(_kind == "webcam");
        SpaceSizes.Visibility = Show(space && o.Has(_kind));
        TargetsPanel.Visibility = Show(_kind == "targets");
        Look.Visibility = Show(card);
        AlertPanel.Visibility = Show(_kind == "alert");
        MasteryPanel.Visibility = Show(_kind == "mastery");
        if (space && StreamLayout.Build(o).Find(b => b.Kind == _kind) is { } box)
            SpaceText.Text = string.Join("\n", new[] { 1080, 1440 }.Select(height =>
            {
                var b = Scaled(box, height);
                return Lang.T("spaceSize", height + "p", b.W, b.H, b.X, b.Y);
            }));
        if (space) SpaceEdge.Show(o.SpaceOf(_kind), Theme.Colors["Line"], Theme.Colors["Accent"]);
        if (card) Look.Refresh();
        Preview.Refresh();
        DragHint.Text = Preview.Hint;
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    static StreamBox Scaled(StreamBox b, int height)
    {
        int By(int v) => (int)Math.Round(v * height / (double)StreamLayout.Height);
        return new(b.Kind, By(b.X), By(b.Y), By(b.W), By(b.H));
    }

    void ShowLive()
    {
        ShowNow();
        var recent = _stream.Recent;
        var old = (Unlocks.ItemsSource as List<Unlock>) ?? [];
        var now = recent.Select(r => new Unlock(r.Achievement.Id, r.Achievement.Title, old.Find(u => u.Id == r.Achievement.Id)?.Badge ?? Picture(r.Achievement), CardPainter.Ago(r.At))).ToList();
        if (!now.SequenceEqual(old)) Unlocks.ItemsSource = now;
        UnlockCount.Text = now.Count == 0 ? "" : now.Count.ToString();
        NoUnlocks.Visibility = Show(now.Count == 0);
        var text = HuntFilter.Text.Trim();
        HuntFilterHint.Visibility = Show(HuntFilter.Text == "");
        var skipped = _model.SkippedCount;
        if (skipped == 0) HuntAll.IsChecked = true; // voltou a última: não sobra o que mostrar na outra aba
        var only = HuntSkipped.IsChecked == true;
        SkipBar.Visibility = Show(skipped > 0 || _model.CanUndoBringAll);
        HuntAll.Content = Lang.T("huntAll", _model.Locked.Count);
        HuntSkipped.Content = Lang.T("huntSkipped", skipped);
        HuntSkipped.Visibility = BringAll.Visibility = Show(skipped > 0);
        UndoBringAll.Visibility = Show(_model.CanUndoBringAll);
        HuntList.Tag = only ? "skipped" : "";
        MainViewModel.Sync(_hunts, _model.Locked.Where(a => a.Matches(text) && (!only || a.IsSkipped)).ToList());
        NoHunt.Visibility = Show(_hunts.Count == 0);
        NoHunt.Text = Lang.T(_stream.Game == null ? "pickGame" : _stream.Game.Achievements.Count == 0 ? "noAchievements" : _model.Locked.Count == 0 ? "noneLocked" : "noMatch");

        LazyImage Picture(Achievement a)
        {
            var image = new LazyImage(_images);
            image.SetPath($"/Badge/{a.Badge}.png");
            return image;
        }
    }

    /// <summary>O que o card está mostrando, ou por que não mostra nenhuma conquista.</summary>
    void ShowNow()
    {
        var (o, mastered) = (_stream.Options, _model.Mastered);
        var now = !o.Targets || mastered ? [] : _stream.Targets().Select(t => _model.Find(t.Achievement.Id) is { } item ? new Slot(t.Kind, _stream.Label(t.Kind), item) : null).OfType<Slot>().ToList();
        if (Now.ItemsSource is not List<Slot> old || !now.SequenceEqual(old)) Now.ItemsSource = now;
        UndoSkip.Visibility = Show(_model.LastSkipped != null);
        UndoSkip.ToolTip = _model.LastSkipped is { } last ? Lang.T("unskipLast", last.Title) : null;
        NowTurn.Text = now.Count > 1 ? Lang.T("liveTurn", o.Turn) : "";
        NowNote.Text = !o.Targets ? Lang.T("huntOffCard") : now.Count > 0 ? "" : Lang.T(_stream.Game == null ? "pickGame" : mastered ? "liveMastered" : _model.Locked.Count > 0 && _model.Locked.All(i => i.IsSkipped) ? "liveAllSkipped" : "streamEmpty");
        NowNote.Visibility = Show(NowNote.Text != "");
        NowNote.SetResourceReference(TextBlock.ForegroundProperty, o.Targets ? "Soft" : "Gold");
    }

    void ShowObs()
    {
        ObsPreview.Refresh();
        Address.Text = _stream.Address;
        Copy.Content = Lang.T(_copied ? "copied" : "copy");
        _clients = _stream.Server.Clients;
        var on = _stream.IsRunning && _clients > 0;
        LinkTitle.Text = !_stream.IsRunning ? Lang.T("stateOff") : _clients == 0 ? Lang.T("obsNone") : _clients == 1 ? Lang.T("obsOne") : Lang.T("obsMany", _clients);
        LinkHelp.Text = Lang.T(!_stream.IsRunning ? "streamOff" : on ? "obsOkText" : "obsNoneText");
        LinkTitle.SetResourceReference(TextBlock.ForegroundProperty, on ? "RarityUncommon" : "Ink");

        // As outras fontes do OBS precisam dos números; a página da moldura se ajusta sozinha.
        var height = Size1440.IsChecked == true ? 1440 : 1080;
        SizeTable.Children.Clear();
        SizeTable.RowDefinitions.Clear();
        void Line(string color, params string[] cells)
        {
            var row = SizeTable.RowDefinitions.Count;
            SizeTable.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var rule = new Border { BorderThickness = new(0, 0, 0, 1) };
            rule.SetResourceReference(Border.BorderBrushProperty, "Line");
            Grid.SetRow(rule, row);
            Grid.SetColumnSpan(rule, 3);
            SizeTable.Children.Add(rule);
            for (var i = 0; i < cells.Length; i++)
            {
                var cell = new TextBlock { Text = cells[i], Margin = new(0, 9, 8, 9), FontWeight = row > 0 && i == 0 ? FontWeights.SemiBold : FontWeights.Normal };
                cell.SetResourceReference(TextBlock.ForegroundProperty, color);
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, i);
                SizeTable.Children.Add(cell);
            }
        }
        var holes = StreamLayout.Build(_stream.Options).Where(b => b.IsHole).Select(b => Scaled(b, height)).ToList();
        if (holes.Count == 0) return;
        Line("Soft", Lang.T("obsSource"), Lang.T("obsSize"), Lang.T("obsPlace"));
        foreach (var b in holes)
            Line("Ink", Lang.T("area_" + b.Kind), $"{b.W} × {b.H}", $"{b.X}, {b.Y}");
    }

    /// <summary>Chamado pela janela algumas vezes por segundo: fontes conectadas e o "há 5 minutos".</summary>
    internal void Tick()
    {
        if (!IsVisible) return;
        var minute = DateTime.Now.ToString("HHmm");
        if (minute == _minute && (!Obs.IsVisible || _clients == _stream.Server.Clients)) return;
        _minute = minute;
        Refresh();
    }

    // ---------- tamanho ----------

    // Sobra sempre espaço para os desbloqueios: o que passar disso rola.
    void LiveLeft_SizeChanged(object sender, SizeChangedEventArgs e) => NowArea.MaxHeight = Math.Max(170, LiveLeft.ActualHeight * 0.62);

    // A prévia usa a largura toda, sem passar dela: o que sobra de altura fica embaixo dos modelos.
    void Center_SizeChanged(object sender, SizeChangedEventArgs e) => PreviewRow.MaxHeight = Math.Max(1, Center.ActualWidth * StreamLayout.Height / StreamLayout.Width);

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        var (low, narrow) = (ActualHeight < 740, ActualWidth < 1340);
        Pages.Margin = new(low ? 12 : 16);
        (ListColumn.Width, OptionsColumn.Width) = (new(narrow ? 236 : 248), new(narrow ? 308 : 332));
        Center.Margin = new(low ? 12 : 16, 0, low ? 12 : 16, 0);
        foreach (var item in _items.Values) item.Height = low ? 30 : 36;
        // pouca altura: os modelos ficam só com o nome
        foreach (var picture in Models.Children.OfType<Button>().Select(b => ((StackPanel)b.Content).Children[0])) picture.Visibility = Show(!low);
        TryLabel.Visibility = Show(!narrow);
    }

    // ---------- mudar ----------

    void Choose(string kind) => _items[kind].IsChecked = true;

    void Item_Checked(object sender, RoutedEventArgs e)
    {
        _kind = (string)((FrameworkElement)sender).DataContext;
        if (CardStyles.Formats.ContainsKey(_kind)) Look.Select(_kind);
        Preview.Selected = _kind;
        Scroll?.ScrollToTop();
        Refresh();
    }

    void Page_Checked(object sender, RoutedEventArgs e)
    {
        if (Obs == null) return; // ainda abrindo
        (Build.Visibility, Live.Visibility, Obs.Visibility) = (Show(sender == TabBuild), Show(sender == TabLive), Show(sender == TabObs));
        _copied = false;
        Refresh();
    }

    void Switch_Click(object sender, RoutedEventArgs e)
    {
        var (o, kind, on) = (_stream.Options, (string)((FrameworkElement)sender).DataContext, ((CheckBox)sender).IsChecked == true);
        StreamLayout.Toggle(o, kind, on);
        if (on) Choose(kind); // o que acabou de entrar é o que se quer ajustar
        _stream.OptionsChanged();
    }

    void Option_Click(object sender, RoutedEventArgs e)
    {
        if (sender == Size1080 || sender == Size1440) { Refresh(); return; }
        var (o, tag) = (_stream.Options, ((FrameworkElement)sender).Tag as string);
        if (sender == Wide || sender == Tall) StreamLayout.SetRatio(o, "game", sender == Wide);
        else if (sender == CamWide || sender == CamTall) StreamLayout.SetRatio(o, "webcam", sender == CamWide);
        else if (sender == Turn3 || sender == Turn5 || sender == Turn10) o.Turn = int.Parse(tag!);
        else if (sender == MasteryFrame || sender == MasteryFull) o.FullMastery = sender == MasteryFull;
        else if (sender == CoverAll || sender == CoverGame) o.MasteryOnGame = sender == CoverGame;
        else if (sender == CornerSquare || sender == CornerRound || sender == CornerRounder) o.Corners = tag!;
        else o.Crown = tag!;
        _stream.OptionsChanged();
    }

    void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_filling || _stream == null) return;
        _stream.Options.Opacity = (int)Math.Round(e.NewValue);
        _stream.OptionsChanged();
    }

    void Slot_Click(object sender, RoutedEventArgs e)
    {
        var o = _stream.Options;
        var before = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) = (ShowNext.IsChecked == true, ShowMissable.IsChecked == true, ShowHunting.IsChecked == true, ShowLast.IsChecked == true);
        // Pelo menos uma: um card vazio não faz sentido.
        if (o.Slots() == 0) (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) = before;
        _stream.OptionsChanged();
    }

    void Restore_Click(object sender, RoutedEventArgs e) => _stream.Arrange();

    void Layer_Click(object sender, RoutedEventArgs e)
    {
        StreamLayout.Move(_stream.Options, _kind, forward: sender == Forward);
        _stream.OptionsChanged();
    }

    void Previous_Click(object sender, RoutedEventArgs e) => _stream.SwapPrevious();

    /// <summary>A borda deste espaço em todas as áreas, inclusive nos cards.</summary>
    void BorderAll_Click(object sender, RoutedEventArgs e)
    {
        var (o, from) = (_stream.Options, _stream.Options.SpaceOf(_kind));
        foreach (IBorder to in CardStyles.Spaces.Select(o.SpaceOf).Concat<IBorder>(CardStyles.Formats.Keys.Select(o.StyleOf))) CardStyles.CopyBorder(from, to);
        _stream.OptionsChanged();
    }

    void AlertStyle_Click(object sender, RoutedEventArgs e) => Choose("targets");

    void Hunt_Click(object sender, RoutedEventArgs e)
    {
        var item = (AchievementItem)((FrameworkElement)sender).DataContext;
        _model.ToggleHunt(item);
        if (!item.IsHunting || _stream.Options.ShowHunting) return;
        // escolheu uma: o card precisa mostrá-la
        _stream.Options.ShowHunting = true;
        _stream.OptionsChanged();
    }

    /// <summary>Do "No card agora", pula a conquista; da lista, traz de volta uma pulada.</summary>
    void Skip_Click(object sender, RoutedEventArgs e)
    {
        var context = ((FrameworkElement)sender).DataContext;
        _model.ToggleSkip(context as AchievementItem ?? ((Slot)context).Item);
    }

    /// <summary>Volta a última pulada; de novo, a anterior.</summary>
    void UndoSkip_Click(object sender, RoutedEventArgs e) { if (_model.LastSkipped is { } last) _model.ToggleSkip(last); }

    void HuntTab_Click(object sender, RoutedEventArgs e) => Refresh();
    void BringAll_Click(object sender, RoutedEventArgs e) => _model.BringAllBack();
    void UndoBringAll_Click(object sender, RoutedEventArgs e) => _model.UndoBringAll();

    void HuntFilter_Changed(object sender, TextChangedEventArgs e) => Refresh();

    void Toggle_Click(object sender, RoutedEventArgs e) => _stream.SetEnabled(!_stream.IsRunning);

    void Back_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    void Try_Click(object sender, RoutedEventArgs e)
    {
        if (sender == TestMastery || sender == LiveTestMastery) _stream.TestMastery();
        else _stream.TestAlert(sender == TestMany || sender == LiveTestMany ? 3 : 1);
    }

    void Open_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo(_stream.Address) { UseShellExecute = true });

    void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_stream.Address);
            _copied = true;
            Refresh();
        }
        catch (COMException) { /* outro programa está usando a área de transferência */ }
    }
}
