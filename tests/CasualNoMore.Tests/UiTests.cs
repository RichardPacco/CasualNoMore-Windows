using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CasualNoMore;

namespace CasualNoMore.Tests;

/// <summary>Abre as janelas reais fora da tela. Com CNM_SHOTS definido, salva capturas nessa pasta.</summary>
[Collection("Idioma")] // o idioma é global: não rodar junto com os outros testes de texto
public class UiTests
{
    [Fact]
    public void Telas_funcionam()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                App.SkipStartup = true; // nunca abrir com os dados reais do usuário
                new App().InitializeComponent();
                Theme.WindowsIsLight = () => false;
                Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Run();
            }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(100)), "A interface travou.");
        if (error != null) throw new Exception(error.ToString());
    }

    static void Run()
    {
        using var folder = new TempFolder();
        var shots = Environment.GetEnvironmentVariable("CNM_SHOTS");
        var site = new FakeSite();
        site.Games[1] =
        [
            FakeSite.Item(1, "missable", title: "Resgate silencioso", description: "Salve o prisioneiro antes que o alarme toque na fase 2", points: 10, awarded: 21, awardedHardcore: 12),
            FakeSite.Item(2, "missable", title: "Antes da ponte cair", description: "Pegue o amuleto da ponte antes de vencer o chefe", awarded: 34),
            FakeSite.Item(3, "missable", title: "Ninguém para trás", description: "Chegue ao capítulo 5 com todos os aliados vivos", points: 25, awarded: 8, awardedHardcore: 4),
            FakeSite.Item(4, title: "Colecionador", description: "Encontre todos os segredos", points: 25, awarded: 3, awardedHardcore: 1),
            FakeSite.Item(5, title: "Velocista", description: "Termine a fase 3 em menos de 2 minutos", points: 10, awarded: 18, awardedHardcore: 9, softcore: "2026-12-20 10:00:00"),
            FakeSite.Item(6, "win_condition", title: "Fim da jornada", description: "Termine o jogo", points: 50, awarded: 1, awardedHardcore: 0),
            FakeSite.Item(7, "progression", title: "Primeiros passos", description: "Complete a primeira fase", points: 3, awarded: 81, awardedHardcore: 60, hardcore: "2026-12-23 22:37:00"),
            FakeSite.Item(8, "progression", title: "A torre", description: "Chegue ao topo da torre", awarded: 40, awardedHardcore: 30),
        ];
        var settings = new Settings(folder.Path) { Data = { Sound = false } };
        Lang.Use("pt");
        Theme.Use(settings.Data);
        var images = new ImageCache(Path.Combine(folder.Path, "img"), shots == null ? site : null);
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, site), settings.Data);
        var window = Show(new MainWindow(watcher, settings, images));
        var model = (MainViewModel)window.DataContext;
        Wait(() => model.Rows.Count > 0);
        Assert.Equal((3, 4, 1), (model.Missable.Count, model.LockedCount, model.UnlockedCount));

        foreach (var item in new[] { model.Missable[0], model.Rows[0], model.Rows[2] }) model.TogglePin(item);
        Assert.Equal(3, settings.PinsOf(1).Count);
        site.Games[1][1]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        _ = watcher.RefreshAsync();
        Wait(() => model.Banner != "");
        Assert.Contains("Antes da ponte cair", model.Banner);
        Assert.Equal((2, 2), (model.Missable.Count, model.UnlockedCount));
        if (shots != null) { Pause(2500); Save(window, shots, "main"); }

        // Clicar no cartão abre os comentários; clicar no alfinete, não; Esc fecha
        site.Comments[1] =
        [
            FakeSite.Comment("Exploradora", "O alarme só toca se você passar pela porta da frente. Dá para entrar pelo telhado subindo nas caixas à esquerda.", "2026-11-02T14:10:00Z"),
            FakeSite.Comment("Server", "Exploradora edited this achievement's logic."),
            FakeSite.Comment("RetroFan", "Consegui na terceira tentativa!", "2026-08-19T21:45:00Z"),
            .. Enumerable.Range(1, 14).Select(i => FakeSite.Comment($"Jogador{i}", "Dica: salve antes de entrar na fase, porque depois não dá para voltar.", "2025-03-10T09:00:00Z")),
        ];
        var card = Find<AchievementCard>(window, c => c.DataContext == model.Pinned[0]);
        Click(Find<System.Windows.Controls.Primitives.ToggleButton>(card, _ => true), Mouse.MouseUpEvent);
        Assert.False(model.Comments.IsOpen);
        Click(card, Mouse.MouseUpEvent);
        Wait(() => model.Comments.Items.Count == 10);
        Pause(150);
        var panel = Find<CommentsPanel>(window, _ => true);
        Assert.True(panel.IsVisible);
        Assert.Equal(2, (int)((FrameworkElement)window.FindName("PinnedCards")).Tag);
        if (shots != null) { Pause(500); Save(window, shots, "comments"); }
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        Pause(100);
        Assert.False(panel.IsVisible);
        Assert.Equal(3, (int)((FrameworkElement)window.FindName("PinnedCards")).Tag);

        // Atualizar: gira enquanto a consulta não termina, ignora cliques repetidos e para no fim
        var gate = site.Gates[1] = new();
        var spin = (RotateTransform)((UIElement)window.FindName("RefreshGlyph")).RenderTransform;
        var calls = site.Calls.Count;
        var refresh = model.RefreshNowAsync();
        _ = model.RefreshNowAsync();
        Pause(1100);
        Assert.Equal((true, "Atualizando..."), (model.IsRefreshing, model.RefreshText));
        Assert.Equal(calls + 2, site.Calls.Count);
        var angle = spin.Angle;
        Pause(150);
        if (SystemParameters.ClientAreaAnimation) Assert.NotEqual(angle, spin.Angle);
        if (shots != null) Save(window, shots, "refreshing");
        gate.SetResult();
        site.Gates.Clear();
        Wait(() => refresh.IsCompleted);
        Pause(50);
        Assert.Equal((false, "Atualizar", 0.0), (model.IsRefreshing, model.RefreshText, spin.Angle));

        // Limpar só mexe no jogo atual, e Desfazer devolve as mesmas
        settings.SetPins(99, [1]);
        var before = settings.PinsOf(1).Order().ToArray();
        model.ClearPins();
        Assert.Equal((0, true, false, true), (model.Pinned.Count, model.NoPins, model.CanClearPins, model.CanUndoClear));
        Assert.Empty(new Settings(folder.Path).PinsOf(1));
        Assert.Single(new Settings(folder.Path).PinsOf(99));
        Pause(100);
        if (shots != null) Save(window, shots, "cleared");
        model.UndoClearPins();
        Assert.Equal(before, new Settings(folder.Path).PinsOf(1).Order());
        Assert.Equal((3, true, false), (model.Pinned.Count, model.CanClearPins, model.CanUndoClear));
        model.ClearPins();
        model.TogglePin(model.Rows[0]); // fixar outra encerra o Desfazer
        Assert.False(model.CanUndoClear);
        settings.SetPins(1, [.. before]);
        model.TogglePin(model.Rows[1]);
        model.TogglePin(model.Rows[1]);
        Assert.Equal(3, model.Pinned.Count);

        model.ShowUnlocked = true;
        Assert.Equal([2, 7], model.Rows.Select(r => r.Id));
        Pause(100);
        SwitchWindows(window, light: false);
        if (shots != null) Save(window, shots, "dark");
        SwitchWindows(window, light: true);
        if (shots != null) Save(window, shots, "light");
        model.HideUnlocked = true;
        Assert.False(model.ShowUnlocked);
        model.Filter = "torre";
        Assert.Equal([8], model.Rows.Select(r => r.Id));
        Assert.Equal(3, model.Pinned.Count);
        Assert.Contains("filtro", model.MissableHint);
        model.Filter = "";
        model.FollowCurrent = false;
        _ = watcher.WatchAsync(3);
        Wait(() => model.RowsHint.Contains("não tem conquistas"));
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
        (window.Width, window.Height) = (window.MinWidth, window.MinHeight);
        Pause(200);
        if (shots != null)
        {
            Save(window, shots, "small");
            _ = model.Comments.OpenAsync(model.Missable[0]);
            Pause(300);
            Save(window, shots, "small_comments");
            model.Comments.Close();
        }

        CheckSettings(window, model, settings, folder.Path, shots);

        var picker = Show(new GameWindow(watcher.Api, settings, images));
        var games = (ListBox)picker.FindName("Games");
        var source = (ComboBox)picker.FindName("SourceBox");
        Wait(() => games.Items.Count == 1 && source.Items.Count == 3);
        source.SelectedIndex = 2;
        Wait(() => games.Items.Count == 2);
        if (shots != null) Save(picker, shots, "picker");
        ((TextBox)picker.FindName("SearchBox")).Text = "avent";
        Assert.Single(games.Items);
        picker.Close();

        var login = Show(new LoginWindow(settings, "keyRevoked", site));
        ((TextBox)login.FindName("UserBox")).Text = "jogador";
        var key = (PasswordBox)login.FindName("KeyBox");
        key.Password = "errada";
        Assert.False(Result(login.TryLoginAsync()));
        Pause(50);
        if (shots != null) Save(login, shots, "login");
        key.Password = FakeSite.Key;
        Assert.True(Result(login.TryLoginAsync()));
        Assert.Equal(FakeSite.Key, new Settings(folder.Path).Key);
        login.Close();
        window.Close();
    }

    static void CheckSettings(MainWindow window, MainViewModel model, Settings settings, string folder, string? shots)
    {
        Settings Saved() => new(folder);
        var options = Show(new SettingsWindow(settings));
        T Find<T>(string name) => (T)options.FindName(name);
        Pause(150);
        if (shots != null) Save(options, shots, "settings");

        // tempo de atualização: vale na hora, sem botão de salvar
        Find<ComboBox>("UnlockBox").SelectedItem = new Interval(5);
        model.IntervalsChanged();
        Assert.Equal(5, Saved().Data.UnlockSeconds);
        Assert.EndsWith("5 segundos", model.IntervalText);

        // idioma: textos das telas, dos cartões, dos horários e das listas
        Find<LanguageSelector>("Languages").En.IsChecked = true;
        Assert.Equal("en", Saved().Data.Language);
        Assert.Equal("Settings", options.Title);
        Assert.EndsWith("5 seconds", model.IntervalText);
        Assert.StartsWith("Updated at", model.Status);
        Assert.Equal("Locked", model.Rows[0].Status);
        Assert.Contains("achievements", model.DoneText);
        Assert.Equal("5 seconds", Find<ComboBox>("UnlockBox").SelectedItem!.ToString());

        // cores: fundo fixo ignora o Windows; a barra escolhe o tom; a branca fica fora dela
        options.Pick(background: "forest");
        SendTheme(window, light: true);
        Assert.Equal("#FF0A1411", window.Background.ToString());
        Assert.Equal("#FF0A1411", options.Background.ToString());
        options.PickHueAt(Find<Slider>("HueBar").ActualWidth);
        Assert.Equal(("359", "Custom"), (settings.Data.Accent, Find<TextBlock>("AccentName").Text));
        options.PickHueAt(-50);
        Assert.Equal("0", settings.Data.Accent);
        Find<Slider>("HueBar").Value = 300; // teclado
        Assert.Equal("300", settings.Data.Accent);
        Pause(150);
        if (shots != null) { Save(options, shots, "settings_en"); Save(window, shots, "forest_en"); }
        options.Pick(accent: "white", background: "light");
        Assert.Equal("Black", Find<TextBlock>("AccentName").Text);
        Assert.Equal("#FF1E293B", window.FindResource("Accent").ToString());
        var bar = Find<Slider>("HueBar");
        Assert.Equal(Visibility.Hidden, ((UIElement)bar.Template.FindName("Marker", bar)).Visibility);
        Pause(100);
        if (shots != null) Save(options, shots, "settings_white");
        options.Pick("210", "light");
        Assert.Equal(Visibility.Visible, ((UIElement)bar.Template.FindName("Marker", bar)).Visibility);
        options.Pick("white", "windows");
        Assert.Equal(Visibility.Hidden, Find<Button>("RestoreColors").Visibility);
        options.Close();
        Assert.Equal(("white", "windows"), (Saved().Data.Accent, Saved().Data.Background));
    }

    static void SendTheme(Window window, bool light)
    {
        Theme.WindowsIsLight = () => light;
        SendMessage(new WindowInteropHelper(window).Handle, 0x001A, 0, "ImmersiveColorSet");
        Pause(500);
    }

    static T Find<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject
    {
        IEnumerable<DependencyObject> All(DependencyObject node) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(node))
            .Select(i => VisualTreeHelper.GetChild(node, i)).SelectMany(c => All(c).Prepend(c));
        return All(root).OfType<T>().First(match);
    }

    static void Click(UIElement target, RoutedEvent routed) =>
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });

    static T Show<T>(T window) where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        (window.Left, window.Top, window.ShowActivated, window.ShowInTaskbar) = (-6000, -6000, false, false);
        window.Show();
        return window;
    }

    static T Result<T>(Task<T> task) { Wait(() => task.IsCompleted); return task.Result; }

    static void Pause(int ms) { var end = Environment.TickCount64 + ms; Pump(() => Environment.TickCount64 >= end, ms + 1000); }
    static void Wait(Func<bool> done) => Assert.True(Pump(done, 8000), "Tempo esgotado.");

    static bool Pump(Func<bool> done, int timeout)
    {
        var end = Environment.TickCount64 + timeout;
        while (!done())
        {
            if (Environment.TickCount64 > end) return false;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(5);
        }
        return true;
    }

    static void Save(Window window, string folder, string name)
    {
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(Capture(window)) } };
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    /// <summary>Barra de título desenhada pelo Windows + conteúdo pelo WPF (fora da tela o Windows não o desenha).</summary>
    static BitmapSource Capture(Window window)
    {
        var frame = CaptureFrame(window);
        var content = (FrameworkElement)window.Content;
        var client = (UIElement)VisualTreeHelper.GetChild(window, 0);
        GetWindowRect(new WindowInteropHelper(window).Handle, out var r);
        var origin = client.PointToScreen(new Point());
        var offset = new Point(origin.X - r.Left, origin.Y - r.Top);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(frame, new Rect(0, 0, frame.PixelWidth, frame.PixelHeight));
            dc.DrawRectangle(window.Background, null, new Rect(offset, client.RenderSize));
            dc.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(new Point(offset.X + content.Margin.Left, offset.Y + content.Margin.Top), content.RenderSize));
        }
        var bitmap = new RenderTargetBitmap(frame.PixelWidth, frame.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    static BitmapSource CaptureFrame(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        GetWindowRect(handle, out var r);
        var screen = GetDC(0);
        var dc = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, r.Right - r.Left, r.Bottom - r.Top);
        var old = SelectObject(dc, bitmap);
        PrintWindow(handle, dc, 2);
        SelectObject(dc, old);
        try { return Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
        finally { DeleteObject(bitmap); DeleteDC(dc); _ = ReleaseDC(0, screen); }
    }

    static int Brightness(BitmapSource image, int x, int y)
    {
        var pixel = new byte[4];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return (pixel[0] + pixel[1] + pixel[2]) / 3;
    }

    /// <summary>Simula o aviso que o Windows manda ao trocar entre claro e escuro.</summary>
    static void SwitchWindows(Window window, bool light)
    {
        SendTheme(window, light);
        var image = Capture(window);
        // No Windows 11 a barra é translúcida e não sai na captura: confere só o pedido feito ao sistema.
        var windows11 = Environment.OSVersion.Version.Build >= 22000;
        if (windows11)
        {
            _ = DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 20, out var dark, sizeof(int));
            Assert.Equal(light ? 0 : 1, dark);
        }
        foreach (var y in windows11 ? [image.PixelHeight - 60] : new[] { 12, image.PixelHeight - 60 }) // barra de título e conteúdo
        {
            var value = Brightness(image, image.PixelWidth / 2, y);
            Assert.True(light ? value > 200 : value < 60, $"claro={light} y={y} brilho={value}");
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct Area { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)] static extern nint SendMessage(nint h, int m, nint w, string l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int attribute, out int value, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Area r);
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint flags);
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
}
