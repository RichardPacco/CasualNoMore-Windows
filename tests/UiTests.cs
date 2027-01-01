using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CasualNoMore;

namespace CasualNoMore.Tests;

/// <summary>Abre as janelas reais fora da tela. Com CNM_SHOTS definido, salva capturas nessa pasta.</summary>
[Collection("Idioma")] // o idioma é global: não rodar junto com os outros testes de texto
public partial class UiTests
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
        Assert.True(thread.Join(TimeSpan.FromSeconds(600)), "A interface travou.");
        if (error != null) throw new Exception(error.ToString());
    }

    static void Run()
    {
        if (Environment.GetEnvironmentVariable("CNM_VITRINE") is { Length: > 0 } showcase) { Showcase(showcase); return; }
        HelpTip.Invisible = true;
        Motion.Forced = false; // só a parte que olha o movimento o liga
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
        // as mesmas verificações valem nos dois temas: CNM_TEMA=site roda tudo no do site
        var settings = new Settings(folder.Path) { Data = { Sound = false, Skin = Skin.Normalize(Environment.GetEnvironmentVariable("CNM_TEMA")) } };
        settings.Data.Play.Open = settings.Data.Play.AutoOpen = false; // começa pela lista
        ScreenGuard.Ask = _ => 0; // nem mexe na energia do computador
        Lang.Use("pt");
        Theme.Use(settings.Data);
        var images = new ImageCache(Path.Combine(folder.Path, "img"), shots == null ? site : null);
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, site), settings.Data);
        var window = Show(new MainWindow(watcher, settings, images, () => DateTime.UtcNow + Later, Player) { Beep = () => Beeps++, Maximize = () => { }, NewTray = () => Tray, ShowNative = _ => { } }); // maximizar a traria para a tela da pessoa
        (window.Width, window.Height) = (1360, 860); // o tamanho inicial depende do monitor; o do GitHub é menor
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
        Skins(window, settings, shots, "lista");

        // Clicar no cartão abre os comentários; clicar no alfinete, não; Esc fecha
        site.Comments[1] =
        [
            FakeSite.Comment("Exploradora", "O alarme só toca se você passar pela porta da frente. Dá para entrar pelo telhado subindo nas caixas à esquerda.", "2026-11-02T14:10:00Z"),
            FakeSite.Comment("Server", "Exploradora edited this achievement's logic."),
            FakeSite.Comment("RetroFan", "Consegui na terceira tentativa!", "2026-08-19T21:45:00Z"),
            .. Enumerable.Range(1, 14).Select(i => FakeSite.Comment($"Jogador{i}", "Dica: salve antes de entrar na fase, porque depois não dá para voltar.", "2025-03-10T09:00:00Z")),
        ];
        var card = Find<AchievementCard>(window, c => c.DataContext == model.Pinned[0]);
        Click(Find<ToggleButton>(card, _ => true), Mouse.MouseUpEvent);
        Assert.False(model.Comments.IsOpen);
        Click(card, Mouse.MouseUpEvent);
        Wait(() => model.Comments.Items.Count == 10);
        Pause(150);
        var panel = Find<CommentsPanel>(window, _ => true);
        Assert.True(panel.IsVisible);
        Assert.Equal(2, (int)((FrameworkElement)window.FindName("PinnedCards")).Tag);
        if (shots != null) { Pause(500); Save(window, shots, "comments"); }
        Escape(window);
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
        Assert.Equal(calls + 3, site.Calls.Count);
        var angle = spin.Angle;
        if (SystemParameters.ClientAreaAnimation) Assert.True(Pump(() => spin.Angle != angle, 3000), "o ícone não girou");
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
        Assert.Equal((0, false, true), (model.Pinned.Count, model.CanClearPins, model.CanUndoClear));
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

        // CNM_PARTE roda só um dos grupos, para dividir em processos ao mesmo tempo; sem ela, roda tudo
        var group = Environment.GetEnvironmentVariable("CNM_PARTE");
        if (string.IsNullOrEmpty(group) || group == "lista")
        {
            CheckMastery(window, model, watcher, site, shots);
            CheckLayouts(window, model, watcher, site, settings, folder.Path, shots);
            CheckSettings(window, model, watcher, site, settings, folder.Path, shots);
            CheckTips(window, watcher, settings, shots);
            CheckTray(window, model, watcher, site, settings);
            CheckSound(window, model, watcher, site, settings, shots);
            CheckProfile(window, model, watcher, site, settings, shots);
        }
        if (string.IsNullOrEmpty(group) || group.StartsWith("colecao")) CheckCollection(window, model, watcher, site, settings, shots);
        if (string.IsNullOrEmpty(group) || group == "quero") CheckWant(window, model, watcher, site, settings, shots);
        if (string.IsNullOrEmpty(group) || group == "mural") CheckFeed(window, model, watcher, site, settings, shots);
        if (string.IsNullOrEmpty(group) || group == "set") CheckScene(Path.Combine(folder.Path, "img"), shots);
        if (string.IsNullOrEmpty(group) || group.StartsWith("jogando")) CheckPlay(window, model, watcher, site, settings, shots);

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
        // sem o X de limpar, inclusive depois de trocar o tema com a janela aberta
        var user = (TextBox)login.FindName("UserBox");
        bool ClearShown() { user.Focus(); Pause(50); return FindAll<Button>(user).Any(b => b.IsVisible); }
        Assert.False(ClearShown());
        var theme = settings.Data.Background;
        settings.Data.Background = Theme.IsLight ? "black" : "light";
        Theme.Sync();
        Assert.False(ClearShown());
        if (shots != null) Save(login, shots, "login_outro_tema");
        settings.Data.Background = theme;
        Theme.Sync();
        Pause(50);
        // a explicação da chave fica atrás do botão, e a janela cresce para ela caber inteira
        var (help, how) = ((TextBlock)login.FindName("Help"), (Button)login.FindName("HelpButton"));
        void ToggleHelp() { how.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(50); }
        Assert.False(help.IsVisible);
        var closed = login.ActualHeight;
        foreach (var language in new[] { "pt", "en" })
        {
            Lang.Use(language);
            ToggleHelp();
            Assert.True(help.IsVisible && login.ActualHeight > closed && LayoutInformation.GetLayoutClip(help) == null);
            if (shots != null) Save(login, shots, "login_ajuda_" + language);
            ToggleHelp();
            Assert.Equal((false, closed), (help.IsVisible, login.ActualHeight));
        }
        Lang.Use("pt");
        key.Password = FakeSite.Key;
        Assert.True(Result(login.TryLoginAsync()));
        Assert.Equal(FakeSite.Key, new Settings(folder.Path).Key);
        login.Close();
        // Sair, no menu do ícone da bandeja, fecha o app sem abrir a janela, e o ícone some
        settings.Data.ToTray = true;
        window.WindowState = WindowState.Minimized;
        Wait(() => window.InTray);
        var gone = false;
        window.Closed += (_, _) => gone = true;
        Tray.Exit();
        Assert.True(gone && Tray.Log[^1] == "fim" && window.WindowState == WindowState.Minimized);

        // limpar o app: volta tudo ao de fábrica, sem a conta, as imagens nem as cores escolhidas
        (settings.Data.Background, settings.Data.Language, settings.Data.Play.Zoom) = ("forest", Lang.OfWindows == "pt" ? "en" : "pt", 60);
        settings.Save();
        Lang.Use(settings.Data.Language);
        Theme.Use(settings.Data);
        var pictures = Path.Combine(folder.Path, "desktop_images");
        Directory.CreateDirectory(pictures);
        File.WriteAllText(Path.Combine(pictures, "Badge_1.png"), "x");
        var (fresh, _, clean) = Result(App.StartOverAsync(settings, images));
        Assert.True(clean && !Directory.Exists(pictures) && !File.Exists(Path.Combine(folder.Path, "desktop.json")));
        Assert.Equal((null, "", Palette.DefaultBackground, 100, Lang.OfWindows), (fresh.Key, fresh.Data.Username, fresh.Data.Background, fresh.Data.Play.Zoom, Lang.Current));
        settings.Save(); // a janela antiga não grava mais nada por cima
        Assert.False(File.Exists(Path.Combine(folder.Path, "desktop.json")));
    }

    /// <summary>
    /// 720p e 1080p, tela cheia e com a barra de tarefas (40 px), sem painel e com os comentários, e com as divisórias no mínimo,
    /// no padrão e no máximo: nada cortado, nada sobreposto e pelo menos um cartão inteiro em cada lista.
    /// </summary>
    static void CheckLayouts(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string folder, string? shots)
    {
        T Find<T>(string name) => (T)window.FindName(name);
        var (list, side) = (Find<GridSplitter>("ListSplitter"), Find<GridSplitter>("SideSplitter"));
        LongGame(site);
        site.Comments[1] = Enumerable.Range(1, 25).Select(i => FakeSite.Comment($"Jogador{i}", "Um comentário de tamanho comum, com uma dica sobre a fase.")).ToList();
        model.HideUnlocked = false;
        _ = watcher.WatchAsync(4);
        Wait(() => model.Rows.Count > 20);
        foreach (var item in model.Rows.Take(3).ToList()) model.TogglePin(item);

        foreach (var (width, height) in new[] { (1280, 680), (1280, 720), (1920, 1040), (1920, 1080) })
        {
            (window.Width, window.Height) = (width, height);
            foreach (var panel in new[] { null, "CommentsArea" })
            {
                var comments = panel == "CommentsArea";
                if (comments) _ = model.Comments.OpenAsync(model.Rows[0]); else model.Comments.Close();
                Wait(() => !comments || model.Comments.Items.Count == 10);
                Pause(60);
                var name = $"{width}x{height} {panel}";
                Assert.Equal(((double)width, (double)height), (window.ActualWidth, window.ActualHeight));
                CheckFits(window, panel, name + " padrão");
                if (shots != null) Save(window, shots, $"tela_{width}x{height}_{panel}");
                foreach (var pixels in new[] { -3000, 3000 })
                {
                    var before = Find<FrameworkElement>("MissableArea").ActualWidth;
                    Drag(list, pixels);
                    if (panel != null) Drag(side, pixels);
                    var after = Find<FrameworkElement>("MissableArea").ActualWidth;
                    Assert.True(pixels < 0 ? after < before || after < 281 : after > before, name); // 280 já é o mínimo
                    CheckFits(window, panel, $"{name} arrastado {pixels}");
                    if (shots != null && panel != null && height is 680 or 1040) Save(window, shots, $"tela_{width}x{height}_{panel}_arrastado{pixels}");
                    DoubleClick(list);
                    DoubleClick(side);
                }
            }
        }
        // um nome de jogo comprido aparece inteiro quando há lugar: a barra de progresso cede espaço
        site.Title = "The Adventures of a Rather Long Named Duck";
        _ = watcher.RefreshAsync();
        Wait(() => model.GameTitle == site.Title);
        (window.Width, window.Height) = (1360, 860);
        Pause(60);
        var title = Find<TextBlock>("GameName");
        var needed = new TextBlock { Text = title.Text, FontFamily = title.FontFamily, FontSize = title.FontSize, FontWeight = title.FontWeight };
        needed.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(needed.DesiredSize.Width <= title.ActualWidth + 0.5, $"o nome do jogo pede {needed.DesiredSize.Width:0} e tem {title.ActualWidth:0}");
        CheckHeader(window, "nome comprido");
        if (shots != null) Save(window, shots, "nome_comprido");
        site.Title = "";
        _ = watcher.RefreshAsync();
        Wait(() => model.GameTitle != title.Text || model.GameTitle.StartsWith("Jogo de exemplo"));
        (window.Width, window.Height) = (1920, 1080);

        _ = model.Comments.OpenAsync(model.Rows[0]);
        Pause(60);

        // a largura escolhida fica salva, sobrevive a fechar o painel e a uma janela menor
        var start = Find<FrameworkElement>("CommentsArea").ActualWidth;
        Drag(side, -200);
        Assert.Equal((350.0, 550.0), (start, Find<FrameworkElement>("CommentsArea").ActualWidth));
        Drag(list, 100);
        var chosen = Find<FrameworkElement>("CommentsArea").ActualWidth;
        Assert.Equal(550, chosen, 1.0);
        Assert.Equal(chosen, new Settings(folder).Data.CommentsWidth, 1.0);
        Assert.True(new Settings(folder).Data.ListSplit > Settings.DefaultSplit);
        model.Comments.Close();
        window.Width = window.MinWidth;
        _ = model.Comments.OpenAsync(model.Rows[0]);
        Pause(60);
        CheckFits(window, "CommentsArea", "janela mínima com painel largo");
        Assert.True(Find<FrameworkElement>("CommentsArea").ActualWidth < chosen);
        window.Width = 1920;
        Pause(60);
        Assert.Equal(chosen, Find<FrameworkElement>("CommentsArea").ActualWidth, 1.0);
        DoubleClick(side);
        Assert.Equal(Settings.DefaultComments, Find<FrameworkElement>("CommentsArea").ActualWidth, 1.0);
        DoubleClick(list);
        model.Comments.Close();

        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count is > 0 and < 10);
    }

    /// <summary>As explicações ficam atrás do "?": abrem com o mouse ou o teclado, um clique as fixa, e o texto cabe inteiro.</summary>
    static void CheckTips(MainWindow window, Watcher watcher, Settings settings, string? shots)
    {
        (window.Width, window.Height) = (1360, 860);
        void Hover(HelpTip tip, bool over) => tip.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = over ? Mouse.MouseEnterEvent : Mouse.MouseLeaveEvent });
        List<HelpTip> Tips(DependencyObject root) => FindAll<HelpTip>(root).Where(t => t.IsVisible).ToList();

        // com o mouse em cima, depois de um instante; sai e some
        var (pins, missable) = (Tips(window)[0], Tips(window)[1]);
        Assert.Equal((Lang.T("pinHelp"), Lang.T("missableHelp")), (pins.Text, missable.Text));
        Hover(pins, true);
        Assert.False(pins.IsOpen);
        Wait(() => pins.IsOpen);
        Hover(pins, false);
        Assert.False(pins.IsOpen);
        Hover(pins, true);
        Hover(pins, false); // só passou por cima
        Pause(300);
        Assert.False(pins.IsOpen);

        // clicada, continua aberta sem o mouse; Esc fecha só a dica
        missable.Press();
        Hover(missable, false);
        Assert.True(missable.IsOpen && missable.Pinned);
        Lang.Use("en");
        Assert.Contains("you can only earn", missable.Text);
        Lang.Use("pt");
        Assert.True(missable.IsOpen);
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Assert.Equal((false, false), (missable.IsOpen, missable.Pinned));
        // outro clique nela, um clique fora, mover a janela ou ela sumir da tela também fecham
        missable.Press();
        missable.Press();
        Assert.False(missable.IsOpen);
        missable.Press();
        window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        Assert.False(missable.IsOpen);
        missable.Press();
        window.Left += 10;
        Pause(30);
        Assert.False(missable.IsOpen);
        missable.Press();
        var area = (FrameworkElement)window.FindName("MissableArea");
        area.Visibility = Visibility.Collapsed;
        Pause(30);
        Assert.False(missable.IsOpen);
        area.Visibility = Visibility.Visible;
        Pause(30);

        // todas as dicas, nos dois idiomas: com texto, sem corte e com contraste para ler
        var all = new Dictionary<string, List<string>> { ["pt"] = [], ["en"] = [] };
        foreach (var (lang, texts) in all)
        {
            Lang.Use(lang);
            void Collect(DependencyObject root) { Pause(40); texts.AddRange(Tips(root).Select(t => t.Text)); }
            Collect(window);
            var options = Show(new SettingsWindow(settings, new(settings, new FakePlayer())));
            Collect(options);
            if (shots != null) Save(options, shots, "configuracoes_" + lang);
            options.Close();
            var column = new StackPanel { Background = (Brush)window.FindResource("Ground") };
            HelpTip.Invisible = false; // só desenhadas, sem abrir
            foreach (var text in texts.Distinct())
            {
                var bubble = new HelpTip { Text = text }.Bubble();
                bubble.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
                bubble.Arrange(new(bubble.DesiredSize));
                bubble.UpdateLayout();
                Assert.InRange(bubble.DesiredSize.Width, 60, 340);
                Assert.InRange(bubble.DesiredSize.Height, 30, 330);
                Assert.Null(LayoutInformation.GetLayoutClip(Find<TextBlock>(bubble, _ => true)));
                bubble.Margin = new(12, 12, 12, 0);
                bubble.HorizontalAlignment = HorizontalAlignment.Left;
                column.Children.Add(bubble);
            }
            HelpTip.Invisible = true;
            // as dicas comuns, de botões e números, usam o mesmo balão
            var tool = new ToolTip { Content = string.Join(" ", Enumerable.Repeat("texto comprido", 20)) };
            tool.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Assert.InRange(tool.DesiredSize.Width, 200, 340);
            Assert.InRange(tool.DesiredSize.Height, 60, 330);
            if (shots != null)
            {
                column.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
                column.Arrange(new(column.DesiredSize));
                column.UpdateLayout();
                var image = new RenderTargetBitmap((int)column.ActualWidth, (int)column.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(column);
                using var file = File.Create(Path.Combine(shots, $"dicas_{lang}.png"));
                new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } }.Save(file);
            }
        }
        Assert.Equal(all["pt"].Count, all["en"].Count);
        Assert.Equal(Skin.Now.IsSite ? 6 : 7, all["pt"].Distinct().Count()); // nenhuma ficou fora do alcance; a cor de destaque é só do tema do app
        Lang.Use("pt");
    }

    static readonly FakePlayer Player = new();
    static readonly FakeTray Tray = new();
    static int Beeps;

    /// <summary>O som da conquista: a linha nas Configurações, em cada situação e idioma, e o que toca quando sai uma.</summary>
    static void CheckSound(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        Lang.Use("pt");
        var sound = new UnlockSound(settings, Player);
        var options = Show(new SettingsWindow(settings, sound));
        T Find<T>(string name) => (T)options.FindName(name);
        bool Shown(string name) => Find<UIElement>(name).IsVisible;
        void Hit(string name) { Assert.True(Shown(name), name); Find<Button>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(40); }
        void Fits(string where)
        {
            foreach (var language in new[] { "en", "pt" })
            {
                Lang.Use(language);
                Pause(60);
                Assert.True(options.ActualHeight <= 680, $"{where}: {options.ActualHeight} de altura não cabe em 720p");
                Assert.All(FindAll<TextBlock>(options).Where(t => t.IsVisible && t.TextTrimming == TextTrimming.None), t => Assert.True(LayoutInformation.GetLayoutClip(t) == null, $"{where}: {t.Text} cortado"));
                if (shots != null) Save(options, shots, $"som_{where}_{language}");
            }
        }
        string Put(string name, byte[] bytes) { var path = Path.Combine(settings.Folder, name); File.WriteAllBytes(path, bytes); return path; }
        void Use(string path) { Result(sound.UseAsync(path)); Pause(40); }

        settings.Data.Sound = true;
        Assert.Equal(("O som do Windows", "Escolher arquivo...", false, false, false), (Find<TextBlock>("SoundName").Text, (string)Find<Button>("SoundPick").Content, Shown("SoundPlay"), Shown("SoundRemove"), Shown("SoundLevel")));
        Fits("nenhum");
        Use(Put("Uma música com um nome bem comprido, daquelas com artista, álbum, faixa e ano (versão ao vivo, remasterizada).wav", FakePlayer.Wave(0.2)));
        Assert.True(Shown("SoundPlay") && Shown("SoundRemove") && Shown("SoundLevel") && !Shown("SoundNote"));
        Fits("comprido");
        Hit("SoundPlay");
        Assert.Equal(("Parar", "toca .wav 80"), ((string)Find<Button>("SoundPlay").Content, Player.Log[^1]));
        Find<DragBar>("SoundBar").PickAt(0);
        Assert.Equal(("5%", 5, "volume 5"), (Find<TextBlock>("SoundPercent").Text, new Settings(settings.Folder).Data.UnlockSound.Volume, Player.Log[^1]));
        Hit("SoundPlay");
        Assert.Equal(("Ouvir", null), ((string)Find<Button>("SoundPlay").Content, Player.File));
        Use(Put("foto.mp3", [1, 2, 3]));
        Assert.Equal((Lang.T("soundBadType"), true), (Find<TextBlock>("SoundNote").Text, sound.Has));
        Fits("errado");
        settings.Data.Sound = false;
        Use(Put("vitoria.wav", FakePlayer.Wave(0.3)));
        Assert.Equal(Lang.T("soundIsOff"), Find<TextBlock>("SoundNote").Text);
        Fits("desligado");
        settings.Data.Sound = true;
        // fechar as Configurações cala o que a pessoa estava ouvindo
        Hit("SoundPlay");
        options.Close();
        Pause(40);
        Assert.Null(Player.File);

        // sai uma conquista: toca o escolhido; com Som desligado, nada; e, se ele não tocar, o do Windows
        void Win(int id)
        {
            (Player.Log, var before) = ([], watcher.Game!.Achievements.Count);
            site.Games[1].Add(FakeSite.Item(id));
            _ = watcher.RefreshAsync();
            Wait(() => watcher.Game!.Achievements.Count == before + 1);
            site.Games[1][^1]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            _ = watcher.RefreshAsync();
            Wait(() => watcher.Game!.Achievements[id].Unlocked);
            Pause(30);
        }
        window.ShowPlay(false);
        _ = watcher.WatchAsync(1);
        Wait(() => watcher.Game?.Id == 1);
        Beeps = 0;
        Win(9101);
        Assert.Equal((1, "toca .wav 5", 0), (Player.Log.Count(l => l.StartsWith("toca")), Player.Log.First(l => l.StartsWith("toca")), Beeps));
        model.Sound = false; // no meio: para
        Assert.Null(Player.File);
        Win(9102);
        Assert.Equal((false, 0), (Player.Log.Any(l => l.StartsWith("toca")), Beeps));
        model.Sound = true;
        Player.Broken = true;
        Win(9103);
        Assert.Equal(1, Beeps);
        Player.Broken = false;
        _ = sound.ClearAsync();
        Win(9104);
        Assert.Equal((false, 2), (Player.Log.Any(l => l.StartsWith("toca")), Beeps));
        model.Sound = false;
        site.Games[1].RemoveAll(a => (int)a["ID"]! > 9000);
        _ = watcher.RefreshAsync();
        Wait(() => !watcher.Game!.Achievements.ContainsKey(9101));
        model.HideBanner();
        Lang.Use("pt");
    }

    /// <summary>Quanto o relógio do app está adiantado.</summary>
    static TimeSpan Later;

    /// <summary>
    /// O perfil: abre e fecha pelo avatar sem mexer na barra nem no rodapé, cabe em cada janela nos dois idiomas, cada parte liga e desliga,
    /// e acompanhar um jogo, trocar de usuário e uma conquista nova funcionam dali.
    /// </summary>
    static void CheckProfile(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        var (view, profile, o) = ((ProfileView)window.FindName("ProfileArea"), window.UserProfile, settings.Data.Profile);
        T Part<T>(string name) => (T)view.FindName(name);
        bool Shown(string name) => Part<UIElement>(name).IsVisible;
        void Press(string name)
        {
            var button = view.FindName(name) as ButtonBase ?? (ButtonBase)window.FindName(name);
            Assert.True(button.IsVisible && button.IsEnabled, name + " não está à vista");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(40);
        }
        var keyboard = 0;
        window.TakeKeyboard = () => keyboard++;
        (window.Width, window.Height) = (1360, 860);
        Lang.Use("pt");
        settings.Data.Username = "jogador";
        string[] names = ["Corrida do deserto", "Reino de vidro", "Mestre das runas", "Piratas do norte", "Aventura na torre", "Trilha da serra", "O jogo de nome mais comprido de toda a coleção, com subtítulo e tudo"];
        site.Progress = [.. names.Select((n, i) => FakeSite.Progressed(200 + i, n, 30 - 2 * i, 33)), FakeSite.Progressed(1, "Jogo de exemplo 1", 5, 8, "beaten-hardcore"), .. Enumerable.Range(300, 24).Select(i => FakeSite.Progressed(i, "Masterizado " + i, 20, 20, "mastered", "2026-11-03T02:52:34+00:00"))];
        var today = DateTime.UtcNow;
        site.Won.Clear();
        for (var i = 0; i < 90; i++) for (var k = 0; k < i * 7 % 10 - 2; k++) site.Won.Add((today.AddDays(-i).AddMinutes(-k - 1).ToString("yyyy-MM-dd HH:mm:ss"), 5000 + 100 * i + k, true));
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0 && profile.User != null);
        Pause(60);

        // o avatar abre e fecha; a barra e o rodapé não saem do lugar, e volta para a aba de antes
        string Bar() => string.Join("|", new[] { "Header", "Footer" }.SelectMany(n => FindAll<FrameworkElement>((DependencyObject)window.FindName(n))).Where(e => e.IsVisible && e.Name != "" && e.Name != "CountdownText" && Parent<RadioButton>(e) == null)
            .Select(e => $"{e.Name} {e.TransformToAncestor(window).Transform(new())} {e.RenderSize}"));
        var bar = Bar();
        var asked = site.Calls.Count(c => c is "GetUserCompletionProgress" or "GetAchievementsEarnedBetween");
        Press("UserArea");
        Wait(() => profile.Games != null && profile.Earned != null);
        Pause(60);
        Assert.True(view.IsVisible && !((UIElement)window.FindName("Home")).IsVisible && bar == Bar(), "a barra ou o rodapé mudaram com o perfil aberto");
        Assert.Equal((false, false, true, false), (((RadioButton)window.FindName("TabPlay")).IsChecked, ((RadioButton)window.FindName("TabList")).IsChecked, ((UIElement)window.FindName("OptionsButton")).IsEnabled, ((UIElement)window.FindName("HideUnlockedBox")).IsEnabled));
        Assert.Equal(asked + 2, site.Calls.Count(c => c is "GetUserCompletionProgress" or "GetAchievementsEarnedBetween"));
        Assert.Equal("Perfil de Jogador", System.Windows.Automation.AutomationProperties.GetName((DependencyObject)window.FindName("UserArea")));
        Press("UserArea");
        Assert.True(!view.IsVisible && ((UIElement)window.FindName("Home")).IsVisible && ((RadioButton)window.FindName("TabList")).IsChecked == true);
        Press("UserArea");
        Escape(window);
        Assert.False(view.IsVisible);
        Press("UserArea");
        ((RadioButton)window.FindName("TabList")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.False(view.IsVisible);
        Press("UserArea");

        // o que aparece
        string Numbers() => string.Join(" ", FindAll<TextBlock>(Part<DependencyObject>("Numbers")).Where(t => t.IsVisible && t.Text != "?").Select(t => t.Text));
        Assert.Equal("1.240 pontos 4.210º entre 98.300 24 masterizados 1 zerado", Numbers());
        Assert.Equal(("Termino tudo o que começo", "No RetroAchievements desde março de 2019"), (Part<TextBlock>("Motto").Text, Part<TextBlock>("Since").Text));
        var near = Part<ItemsControl>("Near").Items.Cast<ProfileView.GameRow>().ToList();
        Assert.True(near.Count >= 4 && near[0].Title == "Corrida do deserto" && near[1] is { Title: "Jogo de exemplo 1", Left: "faltam 3", Count: "5/8", IsCurrent: true }, string.Join(", ", near.Select(n => n.Title + " " + n.Left)));
        var map = Part<ActivityMap>("Map");
        Assert.Equal(-1, map.DayAt(new(2, 2)));
        Assert.Matches("^\\d+ de \\w+: (nenhuma conquista|1 conquista|\\d+ conquistas)$", map.Words(map.DayAt(new(60, 60))));

        void Fits(string where)
        {
            Pause(60);
            CheckHeader(window, where);
            var room = Part<ScrollViewer>("Scroll");
            Assert.True(room.ExtentWidth <= room.ViewportWidth + 0.5, $"{where}: mais largo que a janela");
            var cards = new[] { "Identity", "NearArea", "ShelfArea", "ActivityArea", "LatestArea" }.Where(Shown).Select(n => (Name: n, E: Part<FrameworkElement>(n))).Select(c => (c.Name, c.E, Area: c.E.TransformToAncestor(view).TransformBounds(new(c.E.RenderSize)))).ToList();
            foreach (var (name, e, area) in cards)
            {
                foreach (var other in cards.Where(c => c.Name != name)) Assert.False(Rect.Inflate(area, -0.6, -0.6).IntersectsWith(other.Area), $"{where}: {name} sobre {other.Name}");
                foreach (var text in FindAll<TextBlock>(e).Where(t => t.IsVisible && t.ActualWidth > 0 && t.Text != ""))
                {
                    var at = text.TransformToAncestor(view).TransformBounds(new(text.RenderSize));
                    Assert.True(Rect.Inflate(area, 0.6, 0.6).Contains(at), $"{where}: \"{text.Text}\" para fora de {name}, em {at} de {area}");
                    Assert.True(text.TextTrimming != TextTrimming.None || LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
                }
            }
            // numa janela larga e alta, a página cabe sem rolar
            if (view.ActualWidth >= 1000 && view.ActualHeight >= 640) Assert.True(room.ScrollableHeight < 1, $"{where}: rola {room.ScrollableHeight:0} sem precisar");
        }
        foreach (var language in new[] { "en", "pt" })
            foreach (var (w, h) in new[] { (1360, 860), (1920, 1080), (1120, 700), (900, 700), (600, 1000), (500, 480) })
            {
                Lang.Use(language);
                (window.Width, window.Height) = (w, h);
                Pause(40);
                Fits($"perfil {language} {w}x{h}");
                if (shots != null) { Pause(200); Save(window, shots, $"perfil_{language}_{w}x{h}"); }
            }
        (window.Width, window.Height) = (1920, 1080);
        Pause(60);
        Assert.True(Part<ItemsControl>("Near").Items.Count >= 7, "uma janela maior mostra mais jogos");
        (window.Width, window.Height) = (1360, 860);
        Pause(60);

        // Ver todos os masterizados: a página cresce e rola
        var some = Part<ItemsControl>("Shelf").Items.Count;
        Press("ShelfAll");
        Assert.Equal((24, true), (Part<ItemsControl>("Shelf").Items.Count, some < 24));
        Pause(60);
        if (shots != null) Save(window, shots, "perfil_todos");
        Press("ShelfAll");
        Assert.Equal(some, Part<ItemsControl>("Shelf").Items.Count);

        // Atualizar, na própria tela: pede tudo de novo, mostra que está pedindo e diz a hora; se falhar, avisa, e o que havia continua
        var (update, said) = (Part<RefreshButton>("Update"), Part<TextBlock>("UpdateNote"));
        Assert.StartsWith("Atualizado às ", said.Text);
        asked = site.Calls.Count;
        Press("Update");
        Assert.True(update.IsBusy && !update.IsEnabled);
        Assert.Contains("Atualizando...", FindAll<TextBlock>(update).Select(t => t.Text));
        Fits("atualizando");
        Wait(() => !update.IsBusy);
        Assert.True(site.Calls.Count >= asked + 5, "a lista de jogos, a atividade, o perfil, o jogo e os desbloqueios");
        site.Offline = true;
        Press("Update");
        Wait(() => profile.Stale != null && !update.IsBusy);
        Pause(40);
        Assert.StartsWith("Não deu para atualizar. ", said.Text);
        Assert.True(Part<ItemsControl>("Near").Items.Count > 0 && update.IsEnabled);
        foreach (var (w, h) in new[] { (500, 480), (1360, 860) }) { (window.Width, window.Height) = (w, h); Pause(60); Fits($"perfil sem internet {w}x{h}"); if (shots != null) Save(window, shots, $"perfil_falhou_{w}"); }
        site.Offline = false;
        Press("Update");
        Wait(() => profile.Stale == null && !profile.IsLoading && !update.IsBusy);
        Pause(40);
        Assert.StartsWith("Atualizado às ", said.Text);

        // as opções empurram a página, e cada parte some sozinha
        Press("OptionsButton");
        Fits("opções do perfil");
        if (shots != null) Save(window, shots, "perfil_opcoes");
        void Flip(string name) { var box = FindAll<CheckBox>(Part<StackPanel>("OptionList")).Single(c => c.Name == "Set_" + name); box.IsChecked = box.IsChecked != true; box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(40); }
        foreach (var (name, area) in new[] { ("profileNumbers", "Numbers"), ("nearDone", "NearArea"), ("activity", "ActivityArea"), ("latest", "LatestArea"), ("masteredGames", "ShelfArea") })
        {
            Assert.True(Shown(area), area);
            Flip(name);
            Assert.False(Shown(area), area);
            Fits("sem " + name);
            if (name is "nearDone" or "latest") Flip(name); // sozinha e junto com outras
        }
        Assert.True(new Settings(settings.Folder).Data.Profile is { Numbers: false, Near: true, Activity: false, Latest: true, Mastered: false });
        Fits("só dois");
        (o.Numbers, o.Near, o.Mastered, o.Activity, o.Latest) = (true, true, true, true, true);
        profile.Save();
        Escape(window); // fecha as opções, e não o perfil
        Assert.True(!Shown("Drawer") && view.IsVisible);

        // acompanhar um jogo: vai para as outras abas, e o botão vira "na tela agora"
        var second = FindAll<Button>(Part<ItemsControl>("Near")).First(b => b.DataContext is ProfileView.GameRow { Title: "Corrida do deserto" });
        site.Games[200] = [FakeSite.Item(2001)];
        second.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Wait(() => watcher.Game?.Id == 200);
        Pause(60);
        Assert.True(view.IsVisible && Part<ItemsControl>("Near").Items.Cast<ProfileView.GameRow>().Single(g => g.IsCurrent).Id == 200 && !model.FollowCurrent);

        // uma conquista nova não fecha o perfil: o aviso aparece na faixa, por cima dele
        site.Games[200].Add(FakeSite.Item(2002, title: "A do perfil"));
        _ = watcher.RefreshAsync();
        Wait(() => watcher.Game!.Achievements.Count == 2);
        site.Games[200][1]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        _ = watcher.RefreshAsync();
        Wait(() => model.Banner.Contains("A do perfil"));
        Pause(60);
        Assert.True(view.IsVisible && ((UIElement)window.FindName("Notices")).IsVisible && FindAll<TextBlock>((DependencyObject)window.FindName("Notices")).Any(t => t.IsVisible && t.Text.Contains("A do perfil")));
        Fits("com a faixa");
        model.HideBanner();

        // trocar de usuário: pede o teclado, confere o nome, e fechar desiste
        var opened = "";
        view.OpenSite = address => opened = address;
        Press("SiteButton");
        Assert.Equal("https://retroachievements.org/user/Jogador", opened);
        Assert.Equal(0, keyboard);
        Press("SwitchOpen");
        Assert.Equal((1, true, false), (keyboard, view.IsTyping, Part<Button>("SwitchButton").IsEnabled)); // o nome atual não é troca
        site.Friend = "Fulana";
        Part<TextBox>("UserBox").Text = " Ninguém ";
        Press("SwitchButton");
        Wait(() => Part<TextBlock>("UserMessage").Text == "O RetroAchievements não encontrou o usuário Ninguém.");
        if (shots != null) Save(window, shots, "perfil_trocar");
        Escape(window);
        Assert.True(!view.IsTyping && view.IsVisible);
        Press("SwitchOpen");
        Assert.Equal(("", "jogador"), (Part<TextBlock>("UserMessage").Text, Part<TextBox>("UserBox").Text));
        Part<TextBox>("UserBox").Text = "fulana";
        Press("SwitchButton");
        Wait(() => model.UserName == "Fulana" && !view.IsTyping && profile.Games != null && profile.User != null);
        Pause(60);
        Assert.Equal(("Fulana", false), (Part<TextBlock>("UserName").Text, Shown("Motto"))); // ela não tem lema
        Assert.DoesNotContain("jogador", File.ReadAllText(Path.Combine(settings.Folder, "desktop.json")), StringComparison.OrdinalIgnoreCase); // sem guardar quem estava antes

        // sem jogos, com erro e sem posição
        (site.Progress, site.Rank) = ([], null);
        site.Won.Clear();
        _ = watcher.RefreshAsync();
        _ = profile.LoadAsync(true);
        Wait(() => profile.Games is { Count: 0 } && profile.User!.Rank == 0);
        Pause(60);
        Assert.True(Shown("NoGames") && !Shown("Body") && !Numbers().Contains("entre"));
        Fits("sem jogos");
        if (shots != null) Save(window, shots, "perfil_vazio");
        site.Failing = "GetUserCompletionProgress";
        (site.Friend, settings.Data.Username) = ("", "jogador");
        _ = watcher.SwitchAsync(watcher.Api.For("jogador"));
        Wait(() => profile.GamesError != null && !profile.IsLoading);
        Pause(60);
        Assert.Equal((Lang.T("errServer"), true, true), (Part<TextBlock>("NearNote").Text, Shown("NearRetry"), Shown("ActivityRoom")));
        Fits("com erro");
        site.Failing = "";
        site.Progress = [FakeSite.Progressed(1, "Jogo de exemplo 1", 5, 8)];
        Press("NearRetry");
        Wait(() => profile.Games?.Count == 1);
        Pause(40);
        Assert.Equal((false, "Nenhum ainda."), (Shown("NearRetry"), Part<TextBlock>("ShelfNote").Text));

        // outro tema, e a dica de cada "?"
        SendTheme(window, light: !Theme.IsLight);
        if (shots != null) Save(window, shots, "perfil_tema");
        Skins(window, settings, shots, "perfil");
        SendTheme(window, light: !Theme.IsLight);
        Assert.All(FindAll<HelpTip>(view), t => Assert.False(string.IsNullOrEmpty(t.Text)));
        site.Rank = 4210;
        window.ShowProfile(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
    }

    /// <summary>
    /// Quero jogar: a barra e o rodapé não mudam, cada janela mostra a lista sem nada cortado, as colunas ficam embaixo dos títulos, e a ordem, os filtros,
    /// a ficha, as opções, a busca e cada situação da lista funcionam.
    /// </summary>
    static void CheckWant(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        var (view, want, o) = ((WantView)window.FindName("WantArea"), window.Want, settings.Data.Want);
        T Part<T>(string name) => (T)view.FindName(name);
        bool Shown(string name) => Part<UIElement>(name).IsVisible;
        void Hit(ButtonBase button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, $"{button.Name} {button.Content} não está à vista");
            if (button is ToggleButton toggle) toggle.IsChecked = button is RadioButton || toggle.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(50);
        }
        void Press(string name) => Hit(view.FindName(name) as ButtonBase ?? window.FindName(name) as ButtonBase ?? FindAll<ButtonBase>(view).First(b => b.Name == name && b.IsVisible));
        // o relógio anda, e o da janela chama a busca
        void Pass(int seconds) { for (var i = 0; i < seconds; i++) { Later += TimeSpan.FromSeconds(1); want.Tick(); Pause(1); } Pause(30); }
        (window.Width, window.Height) = (1360, 860);
        Lang.Use("pt");
        settings.Data.Username = "jogador";
        (string Name, string Console, int Points, int Set, double Mastery, int Samples, double Beat, int Players, int Missable)[] games =
        [
            ("Légua", "Master System", 150, 15, 1.8, 90, 1.1, 1260, 0), ("Garimpo", "Game Boy", 180, 18, 2.2, 130, 1.4, 2977, 0), ("Farol cego", "Game Boy Advance", 275, 22, 3.4, 210, 2.1, 4025, 0),
            ("Noventa segundos", "Arcade", 300, 20, 4.7, 66, 0.6, 3301, 0), ("Bigorna azul", "Mega Drive/Genesis", 400, 28, 6.5, 300, 3.2, 5230, 0), ("~Hack~ Maré baixa", "Game Boy Color", 310, 27, 8.1, 3, 4.6, 214, 0),
            ("Couraça", "SNES/Super Famicom", 450, 36, 9.2, 412, 5.1, 6118, 0), ("Hotel Vésper", "PlayStation 2", 470, 40, 12, 88, 7.5, 2210, 5), ("Deriva", "Dreamcast", 385, 31, 14, 4, 8.4, 640, 1),
            ("Jardim vertical", "Nintendo 64", 420, 34, 16, 120, 9.8, 3488, 0), ("Fio de prata", "SNES/Super Famicom", 600, 52, 19, 240, 12, 4100, 3), ("O jogo de nome mais comprido de toda a coleção, com subtítulo, parte dois e tudo [Subset - Sem levar dano]", "NES/Famicom", 1000, 120, 1240, 9, 610, 98300, 112),
            ("Atlas de cinzas", "PlayStation 2", 755, 62, 48, 51, 31, 1890, 12), ("Ciclo da maré", "Nintendo DS", 500, 45, 0, 0, 22, 95, 2), ("Ninguém ainda", "3DO Interactive Multiplayer", 90, 9, 0, 0, 0, 3, 0),
        ];
        var others = Enumerable.Range(1, 25).Select(i => (Name: $"Jogo da estante {i}", Console: "PlayStation Portable", Points: 200 + i, Set: 20, Mastery: 60.0 + i, Samples: 50, Beat: 20.0 + i, Players: 900 + i, Missable: 0));
        site.Wanted = games.Concat(others).Select((g, i) => FakeSite.Want(400 + i, g.Name, g.Points, g.Set, g.Console)).Append(FakeSite.Want(490, "Sem conquistas ainda", 0, 0)).ToList();
        site.Numbers.Clear();
        foreach (var (g, i) in games.Concat(others).Select((g, i) => (g, i)))
            site.Numbers[400 + i] = FakeSite.Number((g.Mastery, g.Samples), (g.Beat, g.Samples), g.Players, Enumerable.Range(0, g.Set).Select(k => (Retro: g.Points / g.Set * (k == 0 ? 9 : 1), Awarded: Math.Max(1, g.Players / (k + 2)), Missable: k < g.Missable)).ToArray());
        site.Hashes[400] = [FakeSite.Hash("Légua (Brazil) (Rev 1) (Translation Patch by Someone With A Long Name).sms", "0f1e2d3c4b5a69788796a5b4c3d2e1f0", "nointro", "rapatches"), .. Enumerable.Range(1, 6).Select(i => FakeSite.Hash($"Légua (World) (Rev {i}).sms", $"{i}28abb48b33871c909403c90b9b0{i}a4c", "nointro"))];
        (o.Open, o.Card, o.Auto, o.Order, o.Down, o.Columns) = (false, true, true, WantOrder.Mastery, false, [.. WantOptions.DefaultColumns]);
        window.ShowPlay(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
        (site.Seen, site.Presence) = (null, "");
        Later += TimeSpan.FromHours(1); // ninguém está jogando
        window.Play.Tick();
        site.Asked.Clear();
        Pause(60);

        // a aba abre a lista e já vai buscando; a barra e o rodapé ficam onde estavam
        string Bar() => string.Join("|", new[] { "Header", "Footer" }.SelectMany(n => FindAll<FrameworkElement>((DependencyObject)window.FindName(n))).Where(e => e.IsVisible && e.Name != "" && e.Name != "CountdownText" && Parent<RadioButton>(e) == null)
            .Select(e => $"{e.Name} {e.TransformToAncestor(window).Transform(new())} {e.RenderSize}"));
        var bar = Bar();
        Press("TabWant");
        Wait(() => want.Games != null);
        Pause(80);
        Assert.True(view.IsVisible && !((UIElement)window.FindName("Home")).IsVisible && bar == Bar(), "a barra ou o rodapé mudaram com Quero jogar aberta");
        Assert.Equal((true, true, false), (((RadioButton)window.FindName("TabWant")).IsChecked, ((UIElement)window.FindName("OptionsButton")).IsEnabled, ((UIElement)window.FindName("HideUnlockedBox")).IsEnabled));
        Assert.True(new Settings(settings.Folder).Data is { Want.Open: true, Play.Open: false }); // é a que abre na próxima vez
        Pass(8);
        Assert.True(Shown("Strip") && Shown("StripStop") && !Shown("StripGo") && Part<TextBlock>("StripTitle").Text.StartsWith("Buscando os dados de cada jogo: ") && Part<TextBlock>("StripTitle").Text.EndsWith(" de 40"), Part<TextBlock>("StripTitle").Text);
        Assert.False(Part<Button>("UpdateAll").IsEnabled);
        var rows = Part<ListBox>("Rows");
        IEnumerable<WantView.Row> List() => rows.Items.Cast<WantView.Row>();
        Assert.Contains(List(), r => r.Cells[0].Value == "...");
        Fits("buscando");
        if (shots != null) { Pause(400); Save(window, shots, "quero_buscando"); }

        // parar, e buscar o resto
        Press("StripStop");
        Assert.True(Shown("StripGo") && !Shown("StripStop") && Part<Button>("StripGo").Content.Equals("Buscar os que faltam") && Part<TextBlock>("StripTitle").Text.EndsWith(" de 40 jogos com os dados"), Part<TextBlock>("StripTitle").Text);
        Assert.DoesNotContain(List(), r => r.Cells[0].Value == "...");
        Fits("parada");
        Press("StripGo");
        // começou a jogar: espera, e a pessoa pode insistir
        site.Seen = DateTime.UtcNow + Later;
        _ = watcher.RefreshAsync();
        Wait(() => window.Play.Session.IsPlaying);
        Pass(1);
        Assert.True(Shown("StripGo") && Shown("StripStop") && Part<TextBlock>("StripTitle").Text.StartsWith("Esperando você parar de jogar"), Part<TextBlock>("StripTitle").Text);
        Fits("esperando");
        if (shots != null) Save(window, shots, "quero_esperando");
        var asked = site.Asked.Count;
        Press("StripGo");
        Pass(60);
        Assert.Equal((false, 40, true), (want.Fetcher.IsRunning, want.Known.Have, site.Asked.Count > asked));
        Assert.False(Shown("Strip"));

        // a tabela: a ordem, as colunas embaixo dos títulos e a ficha do primeiro
        Assert.Equal(("Légua", "~1,8 h", "~1,1 h", "150", "83"), (List().First().Name, List().First().Cells[0].Value, List().First().Cells[1].Value, List().First().Cells[2].Value, List().First().Cells[3].Value));
        Assert.Equal("Ninguém ainda", List().Last().Name);
        Assert.Equal("40 jogos", Part<TextBlock>("Count").Text);
        WantView.Card Side() => (WantView.Card)Part<ContentControl>("SideContent").Content;
        Assert.Equal(("Légua", "Dados de hoje", false), (Side().Name, Side().When, Side().IsCurrent));
        // os hashes do primeiro, que já vieram: o nome, de onde vem e o hash
        ContentControl Sheet() => Part<ContentControl>("SideContent");
        List<Border> Files() => FindAll<Border>(Sheet()).Where(b => b.IsVisible && b.Name == "Back" && b.DataContext is WantView.HashLine).ToList();
        Assert.True(Side().Hashes is { Count: "7", Lines.Count: 4, More: "Mostrar os outros 3", CanRetry: false, Message: "" }, $"{Side().Hashes}");
        Assert.Equal(("Légua (Brazil) (Rev 1) (Translation Patch by Someone With A Long Name).sms", "No-Intro, RAPatches"), (Side().Hashes!.Lines[0].Name, Side().Hashes!.Lines[0].Source));
        void HashesFit(string where)
        {
            var area = FindAll<StackPanel>(view).Single(p => p.Name == "HashArea" && p.IsVisible);
            foreach (var text in FindAll<TextBlock>(area).Where(t => t.IsVisible && t.Text != ""))
            {
                Assert.True(LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
                var at = text.TransformToAncestor(area).TransformBounds(new(text.RenderSize));
                Assert.True(at.Left >= -0.6 && at.Right <= area.ActualWidth + 0.6, $"{where}: \"{text.Text}\" passa da ficha");
            }
        }
        HashesFit("hashes");
        Assert.Equal(4, Files().Count);
        if (shots != null) { Find<ScrollViewer>(Sheet(), _ => true).ScrollToEnd(); Pause(200); Save(window, shots, "quero_hashes"); }
        FindAll<Button>(Sheet()).Single(b => b.Name == "HashMore").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pause(60);
        Assert.Equal((7, 7, ""), (Files().Count, Side().Hashes!.Lines.Count, Side().Hashes!.More));
        Find<ScrollViewer>(Sheet(), _ => true).ScrollToEnd();
        Pause(40);
        rows.SelectedIndex = 1; // outro jogo: a ficha volta ao alto, e diz o que houve com os dele
        Pause(60);
        Assert.Equal((0.0, "Buscando..."), (Find<ScrollViewer>(Sheet(), _ => true).VerticalOffset, Side().Hashes!.Message));
        site.Failing = "GetGameHashes";
        Pass(1);
        Assert.True(Side().Hashes is { CanRetry: true, Lines.Count: 0, Message.Length: > 10 });
        HashesFit("com erro");
        site.Failing = "";
        FindAll<Button>(Sheet()).Single(b => b.Name == "HashRetry" && b.IsVisible).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Wait(() => Side().Hashes!.Message == "O site ainda não tem nenhum arquivo registrado para este jogo.");
        HashesFit("sem nenhum");
        rows.SelectedIndex = 0;
        Pause(60);
        Press("Head_missable");
        Press("Head_missable");
        Assert.Equal(("Perdíveis ↓", "112", WantView.Look.Danger), (FindAll<Button>(Part<StackPanel>("Heads")).Single(b => b.Name == "Head_missable").Content, List().First().Cells[5].Value, List().First().Cells[5].Look));
        if (shots != null) { Pause(300); Save(window, shots, "quero_perdiveis"); }
        Press("Head_name");
        Assert.Equal("Atlas de cinzas", List().First().Name);
        Press("Head_mastery");

        // escolher outro na lista muda a ficha, e a rolagem não volta ao começo
        rows.SelectedIndex = 7;
        Pause(60);
        Assert.Equal(("Hotel Vésper", true, 1), (Side().Name, List().ElementAt(7).IsPicked, List().Count(r => r.IsPicked)));
        var scroll = Find<ScrollViewer>(rows, _ => true);
        scroll.ScrollToVerticalOffset(300);
        Pause(60);
        Later += TimeSpan.FromDays(3);
        site.Numbers[407] = FakeSite.Number((11, 90), (7, 90), 2300, (900, 30, true));
        asked = site.Asked.Count;
        Press("UpdateOne");
        Wait(() => want.Updating == 0);
        Pause(60);
        Assert.Equal((asked + 1, "Atualizado agora", "~11 h", 300.0), (site.Asked.Count, Side().When, Side().Mastery.Value, Math.Round(scroll.VerticalOffset)));
        Assert.Matches(@"^Dados de \d+ de \w+ de \d{4}$", Card(0).When);
        WantView.Card Card(int index) { rows.SelectedIndex = index; Pause(50); return Side(); }

        // cada janela, nos dois idiomas
        var opened = "";
        view.OpenSite = address => opened = address;
        foreach (var language in new[] { "en", "pt" })
            foreach (var (w, h) in new[] { (1360, 860), (1920, 1080), (1280, 720), (1120, 700), (900, 700), (600, 1000), (500, 620) })
            {
                Lang.Use(language);
                (window.Width, window.Height) = (w, h);
                Pause(80);
                Fits($"quero {language} {w}x{h}");
                Assert.Equal((w >= 1360, w >= 900), (Shown("Side"), Shown("ColumnHeads")));
                if (shots != null) { Pause(250); Save(window, shots, $"quero_{language}_{w}x{h}"); }
                if (Shown("Side")) continue;
                // sem a ficha ao lado, um clique a abre embaixo do jogo, e outro fecha
                site.Hashes[List().ElementAt(4).Id] = site.Hashes[400];
                Open(4);
                Pass(1);
                Assert.True(List().ElementAt(4).IsOpen && List().Count(r => r.IsOpen) == 1);
                Fits($"quero {language} {w}x{h} aberto");
                HashesFit($"quero {language} {w}x{h} aberto");
                if (shots != null) Save(window, shots, $"quero_{language}_{w}x{h}_ficha");
                Open(4);
                Assert.DoesNotContain(List(), r => r.IsOpen);
            }
        void Open(int index)
        {
            rows.ScrollIntoView(rows.Items[index]);
            Pause(50);
            var box = (ListBoxItem)rows.ItemContainerGenerator.ContainerFromIndex(index);
            Click(Find<Grid>(box, g => g.MinHeight > 40), UIElement.MouseLeftButtonUpEvent);
            Pause(60);
        }

        // estreita: a ordem vem da lista, e o dado dela aparece em cada jogo
        (window.Width, window.Height) = (600, 1000);
        Pause(80);
        Assert.Equal(("~1,8 h", "83 pontos/h"), (List().First().Cells.Single().Value, List().First().Cells.Single().Note));
        var sort = Part<ComboBox>("SortBox");
        sort.SelectedItem = sort.Items.Cast<WantView.Choice>().Single(c => c.Value == "players");
        Pause(60);
        void AtTop() => Assert.True(scroll.VerticalOffset < 1 && Math.Abs(((ListBoxItem)rows.ItemContainerGenerator.ContainerFromIndex(0)).TransformToAncestor(rows).Transform(new()).Y) < 1, $"a lista não voltou ao começo: {scroll.VerticalOffset}");
        AtTop();
        Assert.Equal(("98.300", "Jogadores", "112 perdíveis", "↓"), (List().First().Cells.Single().Value, List().First().Cells.Single().Note, List().First().Missable, Part<Button>("SortTurn").Content));
        Fits("estreita por jogadores");
        if (shots != null) Save(window, shots, "quero_estreita_jogadores");
        Press("SortTurn");
        AtTop();
        Assert.Equal("3", List().First().Cells.Single().Value);
        sort.SelectedItem = sort.Items.Cast<WantView.Choice>().Single(c => c.Value == "mastery");
        // com o teclado: Enter abre, e Esc fecha
        Pause(60);
        var first = (ListBoxItem)rows.ItemContainerGenerator.ContainerFromIndex(0);
        first.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Pause(50);
        Assert.True(List().First().IsOpen);
        site.Games[400] = [FakeSite.Item(4001)];
        Press("Track");
        Wait(() => settings.Data.GameId == 400);
        Assert.False(model.FollowCurrent);
        Pause(80);
        Assert.True(view.IsVisible && List().First().Details!.IsCurrent, "o jogo acompanhado aparece como o da tela");
        Hit(FindAll<Button>(rows).First(b => b.IsVisible && b.Content is "Ver no site"));
        Assert.Equal("https://retroachievements.org/game/400", opened);
        Escape(window);
        Assert.False(List().First().IsOpen);
        (window.Width, window.Height) = (1360, 860);
        Pause(80);

        // os filtros
        scroll.ScrollToVerticalOffset(400);
        Pause(40);
        Press("Limit_10");
        AtTop();
        Assert.Equal(("7 de 40", 7), (Part<TextBlock>("Count").Text, List().Count()));
        Press("NoMissable");
        var consoles = Part<ComboBox>("ConsoleBox");
        Assert.Equal(("Todos os consoles", "3DO Interactive Multiplayer (1)"), (((WantView.Choice)consoles.Items[0]).Text, ((WantView.Choice)consoles.Items[1]).Text));
        consoles.SelectedItem = consoles.Items.Cast<WantView.Choice>().Single(c => c.Value == "SNES");
        Pause(60);
        Assert.Equal("Couraça", List().Single().Name);
        Fits("com filtros");
        if (shots != null) Save(window, shots, "quero_filtros");
        Skins(window, settings, shots, "quero");
        Part<TextBox>("FindBox").Text = "nada disso";
        Pause(60);
        Assert.True(Shown("MessageArea") && !Shown("Side") && !Shown("Header") && Part<TextBlock>("MessageTitle").Text == "Nenhum jogo passa nesses filtros");
        Fits("sem nada nos filtros");
        if (shots != null) Save(window, shots, "quero_sem_nada");
        Press("MessageButton");
        Assert.Equal((40, "", false, true), (List().Count(), Part<TextBox>("FindBox").Text, Part<ToggleButton>("NoMissable").IsChecked, FindAll<RadioButton>(Part<StackPanel>("LimitChoices")).First().IsChecked));
        Part<TextBox>("FindBox").Text = "mare";
        Pause(60);
        Assert.Equal(2, List().Count());
        Escape(window); // limpa a busca
        Assert.Equal((40, true), (List().Count(), view.IsVisible));

        // Me surpreenda: escolhe, mostra e rola até ele
        view.Draw = count => count - 1;
        Press("Surprise");
        Pause(60);
        Assert.Equal(List().Last().Name, Side().Name);
        Assert.True(scroll.VerticalOffset > 500, "não rolou até o sorteado");

        // o que aparece: cada opção muda só a sua parte
        Press("OptionsButton");
        Fits("opções de quero jogar");
        if (shots != null) { Pause(200); Save(window, shots, "quero_opcoes"); }
        string Columns() => string.Join(" ", FindAll<Button>(Part<StackPanel>("Heads")).Select(b => (string)b.Tag));
        void Flip(string name) => Hit(FindAll<CheckBox>(Part<StackPanel>("OptionList")).Single(c => c.Name == "Set_" + name));
        string Notes() => string.Join("|", FindAll<TextBlock>(Part<StackPanel>("OptionList")).Select(t => t.Text));
        Assert.Contains("Sem lugar nesta largura: Jogadores.", Notes());
        foreach (var column in new[] { "players", "rarest", "beat" }) { Assert.Contains(column, Columns() + " players"); Flip("want_" + column); Assert.DoesNotContain(column, Columns()); }
        Assert.DoesNotContain("Sem lugar", Notes());
        Flip("want_ratio");
        Assert.Equal("mastery points rate retro missable ratio", Columns());
        Fits("outras colunas");
        Flip("wantHacks");
        Flip("wantSubsets");
        Flip("wantWithoutSet");
        Pause(60);
        Assert.Equal((39, "Sem conquistas ainda"), (List().Count(), List().Last().Name));
        Hit(FindAll<RadioButton>(Part<StackPanel>("OptionList")).Single(r => r.Name == "Fetch_ask"));
        Assert.True(new Settings(settings.Folder).Data.Want is { Hacks: false, Subsets: false, Empty: true, Auto: false, Columns.Count: 6 });
        Flip("wantCard");
        SlideAt(Part<SizeSlider>("SizeOption"), () => o.Zoom, 80);
        Escape(window); // fecha as opções, e não a aba
        Pause(80);
        Assert.True(!Shown("Drawer") && view.IsVisible && !Shown("Side"));
        (o.Card, o.Hacks, o.Subsets, o.Empty, o.Auto, o.Columns) = (true, true, true, false, true, [.. WantOptions.DefaultColumns]);
        want.Save();
        Pause(60);

        // o tamanho: a letra cresce na proporção, nada é cortado, e o que não cabe na janela vale até onde dá
        double Letter() => FindAll<TextBlock>(rows).First(t => t.IsVisible && t.Text == List().First().Name).TransformToAncestor(view).TransformBounds(new(0, 0, 0, 14)).Height;
        foreach (var (w, h, percent, whole, table) in new[]
                 {
                     (2560, 1405, 150, true, true), (2560, 1405, 200, true, true), (2560, 1405, 80, true, true), (1920, 1080, 130, true, true), (1360, 860, 125, true, true), (1360, 860, 200, false, false),
                     (1360, 860, 80, true, true), (900, 700, 120, true, false), (600, 1000, 150, false, false), (500, 620, 200, false, false), (500, 620, 80, true, false),
                 })
        {
            (window.Width, window.Height, o.Zoom) = (w, h, percent);
            want.Save();
            Pause(80);
            scroll.ScrollToTop();
            Fits($"quero {percent}% {w}x{h}");
            var shown = Math.Min(percent, Math.Max(100, 100 * Math.Min(view.ActualWidth / 480, view.ActualHeight / 345)));
            Assert.Equal(whole, shown >= percent);
            Assert.True(Math.Abs(Letter() / 14 * 100 - shown) <= 1 && Shown("ColumnHeads") == table, $"{percent}% em {w}x{h}: ficou em {Letter() / 14:P0}, com tabela {Shown("ColumnHeads")}");
            TipsGrow(Part<FrameworkElement>("Page"), Letter() / 14, $"quero {percent}% {w}x{h}");
            if (shots != null) { Pause(200); Save(window, shots, $"quero_{percent}_{w}x{h}"); }
        }
        // arrastar com as opções abertas muda a lista na hora, e o painel não sai do lugar
        (window.Width, window.Height, o.Zoom) = (2560, 1405, 100);
        want.Save();
        Press("OptionsButton");
        Rect Panel() { var drawer = Part<FrameworkElement>("Drawer"); return drawer.TransformToAncestor(view).TransformBounds(new(drawer.RenderSize)); }
        var (panel, letter) = (Panel(), Letter());
        Part<SizeSlider>("SizeOption").PickAt(150);
        Pause(80);
        Assert.True(Letter() > letter && Panel() == panel, $"{letter} para {Letter()}, painel de {panel} para {Panel()}");
        if (shots != null) { Pause(200); Save(window, shots, "quero_tamanho"); }
        Press("SizeBack");
        Escape(window);
        (window.Width, window.Height) = (1360, 860);
        Pause(80);

        // todos de novo
        Assert.Contains("dos 40 jogos", (string)Part<Button>("UpdateAll").ToolTip);
        asked = site.Asked.Count;
        Press("UpdateAll");
        Pass(3);
        Assert.True(Shown("Strip") && site.Asked.Count >= asked + 3);
        Assert.DoesNotContain(List(), r => r.Name == "Légua" && r.Cells[0].Value == "..."); // o que havia continua à vista
        // sem internet no meio: diz por quê, e continua de onde parou
        site.Failing = "GetGameProgression";
        Pass(8);
        Assert.Equal((Lang.T("errServer"), "Continuar"), (Part<TextBlock>("StripText").Text, Part<Button>("StripGo").Content));
        Fits("parou por erro");
        site.Failing = "";
        Press("StripGo");
        Assert.True(want.Fetcher.IsRunning);
        Press("StripStop");

        // outro tema
        SendTheme(window, light: !Theme.IsLight);
        Pause(60);
        if (shots != null) Save(window, shots, "quero_tema");
        SendTheme(window, light: !Theme.IsLight);
        Assert.All(FindAll<HelpTip>(view), t => Assert.False(string.IsNullOrEmpty(t.Text)));

        // a de outra pessoa é particular, e o botão leva à troca de usuário
        window.TakeKeyboard = () => { };
        site.Friend = "Fulana";
        _ = watcher.SwitchAsync(watcher.Api.For("Fulana"));
        Wait(() => want.IsPrivate && model.UserName == "Fulana");
        Pause(60);
        Assert.Equal(("A lista de Fulana é particular", false, false), (Part<TextBlock>("MessageTitle").Text, Shown("Toolbar"), Shown("Strip")));
        Fits("particular");
        if (shots != null) Save(window, shots, "quero_particular");
        Press("MessageButton");
        var profile = (ProfileView)window.FindName("ProfileArea");
        Assert.True(profile.IsVisible && profile.IsTyping);
        Escape(window);
        Escape(window);
        Assert.True(view.IsVisible, "fechar o perfil volta para Quero jogar");
        // vazia e com erro
        site.Wanted = [];
        site.Failing = "GetUserWantToPlayList";
        _ = watcher.SwitchAsync(watcher.Api.For("jogador"));
        Wait(() => want.Error?.Kind == ApiErrorKind.Server && !want.IsLoading);
        Pause(60);
        Assert.Equal((Lang.T("errServer"), "Tentar de novo"), (Part<TextBlock>("MessageTitle").Text, Part<Button>("MessageButton").Content));
        site.Failing = "";
        Press("MessageButton");
        Wait(() => want.Games is { Count: 0 });
        Pause(60);
        Assert.Equal("A lista está vazia", Part<TextBlock>("MessageTitle").Text);
        Fits("vazia");
        if (shots != null) Save(window, shots, "quero_vazia");
        (site.Friend, site.Presence) = ("", "Capítulo 2, explorando a torre");
        site.Numbers.Clear();
        window.ShowPlay(false);
        Assert.False(want.IsOpen);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);

        void Fits(string where)
        {
            Pause(60);
            CheckHeader(window, where);
            var room = new Rect(view.RenderSize);
            Rect At(FrameworkElement e) => e.TransformToAncestor(view).TransformBounds(new(e.RenderSize));
            bool Seen(Rect area) { var list = At(rows); return area.Top >= list.Top - 0.5 && area.Bottom <= list.Bottom + 0.5; }
            foreach (var text in FindAll<TextBlock>(view).Where(t => t.IsVisible && t.ActualWidth > 0 && t.Text != "" && Parent<ComboBox>(t) == null))
            {
                var area = At(text);
                Assert.True(area.Left >= -0.5 && area.Right <= room.Right + 0.5, $"{where}: \"{text.Text}\" para fora da janela, em {area} de {room}");
                var row = Parent<ListBoxItem>(text);
                if (row != null && !Seen(At(row))) continue; // a parte que rola
                Assert.True(text.TextTrimming != TextTrimming.None || LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
                // nem por quem está em volta: um grupo mais largo que o lugar dele aparece pela metade. O que rola na vertical só é visto na largura
                for (var around = VisualTreeHelper.GetParent(text); around != view; around = VisualTreeHelper.GetParent(around))
                    if (around is FrameworkElement box && LayoutInformation.GetLayoutClip(box) is { } clip)
                    {
                        var seen = box.TransformToAncestor(view).TransformBounds(clip.Bounds);
                        Assert.True(area.Left >= seen.Left - 0.6 && area.Right <= seen.Right + 0.6, $"{where}: \"{text.Text}\" cortado por {box.GetType().Name} {box.Name}: {area} em {seen}");
                    }
            }
            // nada em cima de nada, no alto e dentro de cada linha
            void Apart(IEnumerable<FrameworkElement> all, string what)
            {
                var areas = all.Where(e => e.IsVisible && e.ActualWidth > 0).Select(e => (e, Area: Rect.Inflate(At(e), -0.6, -0.6))).ToList();
                for (var i = 0; i < areas.Count; i++)
                    for (var k = i + 1; k < areas.Count; k++)
                        Assert.False(areas[i].Area.IntersectsWith(areas[k].Area), $"{where}: em {what}, {areas[i].e.Name} {(areas[i].e as TextBlock)?.Text} sobre {areas[k].e.Name} {(areas[k].e as TextBlock)?.Text}");
            }
            Apart(Part<WrapPanel>("Filters").Children.Cast<FrameworkElement>().Append(Part<Grid>("FindArea")).Append(Part<Button>("UpdateAll")).Append(Part<Button>("Surprise")), "os filtros");
            foreach (var row in FindAll<ListBoxItem>(rows).Where(r => r.IsVisible)) Apart(FindAll<TextBlock>(row).Where(t => t.Text != ""), "uma linha");
            if (!Shown("Rows")) return;
            var viewport = Find<ScrollViewer>(rows, _ => true).ViewportWidth;
            Assert.All(FindAll<ListBoxItem>(rows), r => Assert.True(Math.Abs(r.ActualWidth - viewport) < 1, $"{where}: linha de {r.ActualWidth:0} numa lista de {viewport:0}"));
            var visible = FindAll<ListBoxItem>(rows).Where(r => Seen(At(r))).ToList();
            if (where.EndsWith("aberto"))
            {
                // a ficha pode ser mais alta que a lista, e aí rola; o nome do jogo aberto continua à vista
                var name = Find<TextBlock>(FindAll<ListBoxItem>(rows).Single(r => ((WantView.Row)r.DataContext).IsOpen), _ => true);
                Assert.True(Seen(At(name)), $"{where}: o nome ficou em {At(name)}, fora da lista em {At(rows)}");
                return;
            }
            Assert.True(visible.Count >= Math.Min(2, rows.Items.Count), $"{where}: só {visible.Count} jogos à vista");
            Assert.All(visible, r => Assert.True(Find<TextBlock>(r, _ => true).ActualWidth is > 60 or 0 || ((WantView.Row)r.DataContext).Name.Length < 14, $"{where}: nome sem lugar"));
            if (!Shown("ColumnHeads")) return;
            // cada número embaixo do título da coluna, com e sem a barra de rolagem
            var heads = Part<StackPanel>("Heads").Children.Cast<Button>().Select(b => Math.Round(At(b).Right)).ToList();
            var cells = FindAll<StackPanel>(visible[0]).Where(p => p.DataContext is WantView.Cell && p.Orientation == Orientation.Vertical).Select(p => Math.Round(At(p).Right)).ToList();
            Assert.True(heads.Zip(cells).All(p => Math.Abs(p.First - p.Second) <= 1) && heads.Count == cells.Count, $"{where}: títulos em {string.Join(" ", heads)}, números em {string.Join(" ", cells)}");
        }
    }

    /// <summary>
    /// A Coleção nas três visões, em cada janela, nos dois idiomas e nos tamanhos dos extremos, com nomes curtos e compridos: nada cortado, nada para fora e
    /// nada em cima de nada. Trocar de visão, ordenar e filtrar não consultam o site.
    /// </summary>
    static void CheckCollection(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        var (view, games, o) = ((CollectionView)window.FindName("CollectionArea"), window.Collection, settings.Data.Collection);
        T Part<T>(string name) => (T)view.FindName(name);
        bool Shown(string name) => Part<UIElement>(name).IsVisible;
        void Hit(ButtonBase button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, $"{button.Name} {button.Content} não está à vista");
            if (button is ToggleButton toggle) toggle.IsChecked = button is RadioButton || toggle.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(60);
        }
        void Press(string name) => Hit(view.FindName(name) as ButtonBase ?? window.FindName(name) as ButtonBase ?? FindAll<ButtonBase>(view).First(b => b.Name == name && b.IsVisible));
        void Pick(string box, string value) { var all = Part<ComboBox>(box); all.SelectedItem = all.Items.Cast<WantView.Choice>().Single(c => c.Value == value); Pause(60); }
        int Requests() => site.Calls.Count(c => c is "GetUserCompletionProgress" or "GetGameInfoAndUserProgress");
        (window.Width, window.Height) = (1360, 860);
        Lang.Use("pt");
        settings.Data.Username = "jogador";
        Later += TimeSpan.FromMinutes(11); // o perfil pode ter buscado os jogos há pouco, e a resposta vale para os dois
        var now = DateTime.UtcNow + Later;
        string Ago(double days) => now.AddDays(-days).ToString("yyyy-MM-ddTHH:mm:ss+00:00");
        object Playing(int id, string title, int have, int total, double days, string console) => FakeSite.Progressed(id, title, have, total, null, null, console, Ago(days));
        object Beaten(int id, string title, int have, int total, double days, string console) => FakeSite.Progressed(id, title, have, total, "beaten-hardcore", Ago(days), console, Ago(days));
        object Mastered(int id, string title, int total, double days, string console, int added = 0) => FakeSite.Progressed(id, title, total, total + added, "mastered", Ago(days), console, Ago(days));
        string[] consoles = ["PlayStation", "PlayStation", "PlayStation 2", "SNES/Super Famicom", "SNES/Super Famicom", "Nintendo 64", "Mega Drive/Genesis", "Game Boy Advance", "GameCube", "Dreamcast"];
        site.Progress =
        [
            Playing(501, "Aventura na torre", 31, 40, 0, "PlayStation 2"), Beaten(502, "Corrida do deserto", 27, 30, 1, "Nintendo 64"), Mastered(503, "Cavaleiro de areia", 36, 3, "SNES/Super Famicom"),
            Playing(504, "Reino de vidro [Subset - Relíquias]", 2, 34, 9, "SNES/Super Famicom"), Mastered(505, "Estrela perdida", 45, 11, "Mega Drive/Genesis", 3), Mastered(506, "~Hack~ Reino de vidro", 1, 17, "SNES/Super Famicom"),
            Playing(507, "O jogo de nome mais comprido de toda a coleção, com subtítulo, parte dois e tudo [Subset - Sem levar dano]", 118, 1200, 22, "3DO Interactive Multiplayer"),
            Beaten(508, "Piratas do norte", 52, 60, 33, "Dreamcast"), FakeSite.Progressed(509, "Só em softcore", 0, 20, "completed", Ago(5)), FakeSite.Progressed(510, "Set desfeito", 0, 0, "mastered", Ago(2000), "Wii", Ago(2000)),
            .. Enumerable.Range(0, 50).Select(i => Mastered(520 + i, $"Jogo da estante {i + 1}", 20 + i, 40 + i * 47, consoles[i % consoles.Length])),
        ];
        site.Games[503] = [.. Enumerable.Range(1, 36).Select(i => FakeSite.Item(50300 + i, hardcore: $"2026-0{1 + i % 3}-{1 + i % 27:00} 10:00:00", awarded: 4 + i, awardedHardcore: i, title: $"Conquista número {i}"))];
        site.Games[501] = [.. Enumerable.Range(1, 40).Select(i => FakeSite.Item(50100 + i, hardcore: i <= 31 ? $"2026-02-{1 + i % 27:00} 10:00:00" : null))];
        site.Games[504] = [FakeSite.Item(50401, hardcore: "2026-02-03 10:00:00"), FakeSite.Item(50402)];
        site.Playtime = 34920;
        (o.Open, o.View, o.Order, o.Down, o.Group, o.Oldest, o.Zoom) = (false, "list", "last", true, "console", false, 100);
        window.ShowPlay(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
        Pause(60);

        // a aba fica entre Lista e Quero jogar, e a barra e o rodapé, onde estavam
        Assert.Equal(["TabPlay", "TabList", "TabCollection", "TabWant", "TabFeed"], ((StackPanel)window.FindName("Screens")).Children.Cast<FrameworkElement>().Select(t => t.Name));
        string Bar() => string.Join("|", new[] { "Header", "Footer" }.SelectMany(n => FindAll<FrameworkElement>((DependencyObject)window.FindName(n))).Where(e => e.IsVisible && e.Name != "" && e.Name != "CountdownText" && Parent<RadioButton>(e) == null)
            .Select(e => $"{e.Name} {e.TransformToAncestor(window).Transform(new())} {e.RenderSize}"));
        var (bar, asked) = (Bar(), Requests());
        Press("TabCollection");
        Wait(() => games.IsReady);
        Pause(80);
        Assert.True(view.IsVisible && !((UIElement)window.FindName("Home")).IsVisible && bar == Bar(), "a barra ou o rodapé mudaram com a Coleção aberta");
        Assert.Equal((true, true, false), (((RadioButton)window.FindName("TabCollection")).IsChecked, ((UIElement)window.FindName("OptionsButton")).IsEnabled, ((UIElement)window.FindName("HideUnlockedBox")).IsEnabled));
        Assert.True(new Settings(settings.Folder).Data is { Collection.Open: true, Want.Open: false, Play.Open: false, Feed.Open: false }); // é a que abre na próxima vez
        Assert.Equal(asked + 1, Requests());

        // a lista: a situação, a contagem e a data de cada um; quem só jogou em softcore não aparece
        var rows = Part<ListBox>("Rows");
        IEnumerable<CollectionView.Item> List() => rows.Items.Cast<CollectionView.Item>();
        CollectionView.Item Of(int id) => List().Single(i => i.Id == id);
        string Filters() => string.Join("|", Part<StackPanel>("StandingChoices").Children.Cast<RadioButton>().Select(b => b.Content));
        Assert.Equal((59, "Todos 59|Em andamento 3|Zerados 2|Masterizados 54"), (List().Count(), Filters()));
        Assert.Equal(["Aventura na torre", "Corrida do deserto", "Cavaleiro de areia", "Reino de vidro", "Estrela perdida"], List().Take(5).Select(i => i.Name));
        Assert.Equal(("31 de 40", "hoje", "Em andamento", ""), (Of(501).Count, Of(501).When, Of(501).State, Of(501).Tag));
        Assert.Equal(("27 de 30", "ontem", "Zerado"), (Of(502).Count, Of(502).When, Of(502).State));
        Assert.Equal(("Todas as 36", "Masterizado", true), (Of(503).Count, Of(503).State, Of(503).IsWhole));
        Assert.Equal(("Subset: Relíquias", "45 de 48", "3 novas", "Masterizado"), (Of(504).Tag, Of(505).Count, Of(505).Added, Of(505).State));
        Assert.Equal(("1 conquista", "Hack", ""), (Of(506).Count, Of(506).Tag, Of(510).Count));
        var marks = Part<ItemsControl>("MarkList").Items.Cast<CollectionView.MarkLine>().Select(m => m.Number);
        Assert.Equal(["50º", "25º", "10º", "1º"], marks);
        Assert.Equal(54, Part<ItemsControl>("YearList").Items.Cast<CollectionView.YearLine>().Sum(y => int.Parse(y.Text)));
        Fits("a lista");
        if (shots != null) { Pause(500); Save(window, shots, "colecao_lista"); }

        // ordenar: cada ordem começa pelo lado que interessa, e a seta inverte
        var scroll = Find<ScrollViewer>(rows, _ => true);
        foreach (var (order, first, back) in new[] { ("name", "Aventura na torre", "Set desfeito"), ("size", "O jogo de nome", "Set desfeito"), ("left", "Corrida do deserto", "O jogo de nome"), ("console", "O jogo de nome", "Set desfeito"), ("progress", "Cavaleiro de areia", "Reino de vidro"), ("last", "Aventura na torre", "Jogo da estante 50") })
        {
            scroll.ScrollToVerticalOffset(500);
            Pause(30);
            Pick("SortBox", order);
            Assert.True(List().First().Name.StartsWith(first) && scroll.VerticalOffset < 1, $"{order}: {List().First().Name} em {scroll.VerticalOffset}");
            Press("SortTurn");
            Assert.True(List().First().Name.StartsWith(back), $"{order} invertida: {List().First().Name}");
        }
        Press("SortTurn");
        Assert.True(new Settings(settings.Folder).Data.Collection is { Order: "last", Down: true });

        // filtrar: pela situação, pelo console e pelo nome, juntos
        Press("Only_colBeaten");
        Assert.Equal(["Corrida do deserto", "Piratas do norte"], List().Select(i => i.Name));
        Press("Only_colAll");
        Assert.Equal("Todos os consoles", ((WantView.Choice)Part<ComboBox>("ConsoleBox").Items[0]).Text);
        Pick("ConsoleBox", "SNES");
        Assert.Equal((13, "Todos 13|Em andamento 1|Zerados 0|Masterizados 12"), (List().Count(), Filters()));
        Part<TextBox>("FindBox").Text = "reliquias";
        Pause(60);
        Assert.Equal("Reino de vidro", List().Single().Name);
        Fits("com filtros");
        Press("Only_masteredGames");
        Assert.True(Shown("MessageArea") && !Shown("Rows") && !Shown("Side") && Part<TextBlock>("MessageTitle").Text == "Nenhum jogo passa nesses filtros");
        Fits("sem nada nos filtros");
        if (shots != null) Save(window, shots, "colecao_sem_nada");
        Press("MessageButton");
        Assert.Equal((59, "", true), (List().Count(), Part<TextBox>("FindBox").Text, FindAll<RadioButton>(Part<StackPanel>("StandingChoices")).First().IsChecked));
        Part<TextBox>("FindBox").Text = "torre";
        Pause(60);
        Escape(window); // limpa a busca
        Assert.Equal((59, true, asked + 1), (List().Count(), view.IsVisible, Requests()));

        // abrir um jogo: uma consulta, só na primeira vez
        void Open(int id)
        {
            rows.ScrollIntoView(Of(id));
            Pause(50);
            Click(Find<Grid>((ListBoxItem)rows.ItemContainerGenerator.ContainerFromItem(Of(id)), g => g.Name == "Whole"), UIElement.MouseLeftButtonUpEvent);
            Pause(80);
        }
        var opened = "";
        view.OpenSite = address => opened = address;
        site.Gates[503] = new();
        Open(503);
        Assert.Equal(("Carregando...", 0, false), (Of(503).Details!.Message, Of(503).Details!.Badges.Count, Of(503).Details!.CanRetry));
        site.Gates[503].SetResult();
        site.Gates.Clear();
        Wait(() => Of(503).Details!.Badges.Count == 36);
        Pause(60);
        Assert.Equal((asked + 2, "9 h 42"), (Requests(), Of(503).Details!.Facts[0].Value));
        Assert.Equal(("da primeira à última conquista", "5,0%", "a sua mais rara: Conquista número 1"), (Of(503).Details!.Facts[1].Label, Of(503).Details!.Facts[2].Value, Of(503).Details!.Facts[2].Label));
        Fits("a lista aberto");
        if (shots != null) { Pause(700); Save(window, shots, "colecao_lista_aberto"); }
        Skins(window, settings, shots, "colecao_lista");
        Hit(FindAll<Button>(rows).First(b => b.IsVisible && b.Content is "Ver no site"));
        Assert.Equal("https://retroachievements.org/game/503", opened);
        Open(501);
        Wait(() => Of(501).Details is { Badges.Count: 40 });
        Assert.Equal((31, 9, "primeira conquista", false), (Of(501).Details!.Badges.Count(b => b.Unlocked), Of(501).Details!.Badges.Skip(31).Count(b => !b.Unlocked), Of(501).Details!.Facts[1].Label, Of(503).IsOpen));
        Open(503);
        Assert.Equal((asked + 3, true), (Requests(), Of(503).IsOpen));
        // a dica de uma conquista: o título, a descrição e a data se distinguem, e nada é cortado. Só desenhada, sem abrir na tela da pessoa
        site.Games[503][0]["Description"] = "Derrote os quatro reis numa batalha em que todos lutam contra todos, com o primeiro jogador no lugar do herói e os outros na ordem da lista.";
        void Tip(int id, int index, string name, string data)
        {
            Pause(40);
            var badge = FindAll<Border>((ListBoxItem)rows.ItemContainerGenerator.ContainerFromItem(Of(id))).Where(b => b.ToolTip is ToolTip && b.DataContext is CollectionView.Badge).ElementAt(index);
            var (tip, about) = ((ToolTip)badge.ToolTip, (CollectionView.Badge)badge.DataContext);
            tip.PlacementTarget = badge;
            tip.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            tip.Arrange(new(tip.DesiredSize));
            tip.UpdateLayout();
            var texts = FindAll<TextBlock>(tip).ToList();
            Assert.Equal([about.Title, about.Description, about.When], texts.Select(t => t.Text));
            Assert.Equal(3, texts.Select(t => (t.FontSize, t.FontWeight, ((SolidColorBrush)t.Foreground).Color)).Distinct().Count());
            Assert.Equal(3, texts.Select(t => ((SolidColorBrush)t.Foreground).Color).Distinct().Count());
            Assert.Equal(((SolidColorBrush)window.FindResource(data)).Color, ((SolidColorBrush)texts[2].Foreground).Color);
            Assert.All(texts, t => Assert.Null(LayoutInformation.GetLayoutClip(t)));
            Assert.InRange(tip.DesiredSize.Width, 90, 341);
            if (shots == null) return;
            var image = new RenderTargetBitmap((int)Math.Ceiling(tip.ActualWidth * 2), (int)Math.Ceiling(tip.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            image.Render(tip);
            using var file = File.Create(Path.Combine(shots, $"dica_{name}.png"));
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } }.Save(file);
        }
        _ = games.RefreshAsync();
        Wait(() => !games.IsLoading && Of(503).Details is { Badges.Count: 36 } card && card.Badges[0].Description.StartsWith("Derrote"));
        asked += 3; // a lista, este jogo e, ao abrir de novo, o outro
        foreach (var light in new[] { Theme.IsLight, !Theme.IsLight })
        {
            SendTheme(window, light);
            Tip(503, 0, "ganha_" + (light ? "claro" : "escuro"), "WhenInk");
        }
        SendTheme(window, !Theme.IsLight);

        // a ordem das conquistas: guardada, para qualquer jogo e sem consultar
        string[] Order(int id) => [.. Of(id).Details!.Badges.Select(b => b.Tip.Split('\n')[0])];
        string Chosen() => Part<StackPanel>("SetChoices").Children.Cast<RadioButton>().Single(b => b.IsVisible && b.IsChecked == true).Name;
        Assert.Equal(["Set_newest", "Set_site", "Set_unlocked"], Part<StackPanel>("SetChoices").Children.Cast<RadioButton>().Select(b => b.Name));
        Assert.DoesNotContain(FindAll<RadioButton>(rows), b => b.IsVisible); // fora do jogo, porque vale para todos
        var bySite = Order(503);
        Assert.Equal(Enumerable.Range(1, 36).Select(i => $"Conquista número {i}"), bySite);
        Assert.Equal("Set_unlocked", Chosen());
        Press("Set_newest");
        Assert.Equal(site.Games[503].OrderByDescending(a => (string)a["DateEarnedHardcore"]!, StringComparer.Ordinal).ThenBy(a => (int)a["ID"]!).Select(a => (string)a["Title"]!), Order(503));
        Assert.Equal(("Set_newest", "newest"), (Chosen(), new Settings(settings.Folder).Data.Collection.SetOrder));
        Fits("com as mais recentes aberto");
        if (shots != null) { Pause(300); Save(window, shots, "colecao_recentes"); }
        Open(501); // as que faltam ficam no fim
        Tip(501, 39, "falta", "Dim");
        Assert.Equal((31, "Set_newest"), (Of(501).Details!.Badges.TakeWhile(b => b.Unlocked).Count(), Chosen()));
        Press("Set_site"); // ou no lugar delas
        Assert.Equal(Enumerable.Range(1, 40).Select(i => $"Conquista {50100 + i}"), Order(501));
        Open(503);
        Press("Set_unlocked");
        Assert.Equal((asked + 3, "unlocked"), (Requests(), new Settings(settings.Folder).Data.Collection.SetOrder));
        Assert.Equal(bySite, Order(503));
        // o erro diz por quê, e dá para tentar de novo
        site.Failing = "GetGameInfoAndUserProgress";
        Open(504);
        Assert.Equal((Lang.T("errServer"), true), (Of(504).Details!.Message, Of(504).Details!.CanRetry));
        Fits("com erro aberto");
        site.Failing = "";
        Press("DetailsRetry");
        Wait(() => Of(504).Details!.Badges.Count == 2);
        // acompanhar o põe nas outras abas, e ele passa a ser o da tela
        Press("Track");
        Wait(() => settings.Data.GameId == 504 && model.Rows.Count > 0);
        Pause(60);
        Assert.True(view.IsVisible && Of(504).IsCurrent && !model.FollowCurrent);
        _ = watcher.WatchAsync(1);
        Wait(() => settings.Data.GameId == 1 && model.Rows.Count > 0);

        // trocar de visão: o jogo aberto continua aberto, e nada é consultado
        asked = Requests();
        Press("View_shelf");
        IEnumerable<CollectionView.Item> Tiles() => rows.Items.Cast<CollectionView.Row>().SelectMany(r => r is CollectionView.ShelfRow s ? s.Blocks.SelectMany(b => b.Items) : ((CollectionView.MonthRow)r).Items);
        CollectionView.Item Tile(int id) => Tiles().Single(i => i.Id == id);
        CollectionView.Item? Below() => Part<ContentControl>("PickedGame").Content as CollectionView.Item;
        Assert.Equal((59, 504, true, true), (Tiles().Count(), Below()!.Id, Shown("PickedMore"), Shown("GroupBox")));
        Fits("a estante aberto");
        if (shots != null) { Pause(400); Save(window, shots, "colecao_estante_aberto"); }
        Skins(window, settings, shots, "colecao_estante");
        Escape(window);
        Assert.Equal((false, 504), (Shown("PickedMore"), Below()!.Id));
        Escape(window);
        Assert.True(Below() == null && Shown("PickedHint") && view.IsVisible);
        Fits("a estante");
        if (shots != null) Save(window, shots, "colecao_estante");
        // passar o mouse mostra qual é; sair volta ao escolhido; a estante não anda
        var button = (int id) => FindAll<Button>(rows).First(b => b.IsVisible && b.DataContext == Tile(id));
        void Over(int id) { button(id).RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent }); Pause(40); }
        void Leave() { rows.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent }); Pause(40); }
        var still = rows.RenderSize;
        Over(507);
        Assert.Equal((507, still), (Below()!.Id, rows.RenderSize));
        Fits("com o mouse em cima");
        Leave();
        Assert.Null(Below());
        Hit(button(503));
        Over(505);
        Assert.Equal((505, false, true), (Below()!.Id, Tile(505).IsPicked, Tile(503).IsPicked));
        Leave();
        Press("PickedOpen");
        Over(505); // com as conquistas à vista, não troca
        Assert.Equal((503, true, asked), (Below()!.Id, Shown("PickedMore"), Requests()));
        Leave();
        Press("PickedOpen");
        Assert.False(Shown("PickedMore"));
        // as prateleiras: por console, por ano e sem separar; a ordem vale dentro delas
        IEnumerable<CollectionView.Block> Blocks() => rows.Items.Cast<CollectionView.ShelfRow>().SelectMany(r => r.Blocks);
        Assert.Equal(("SNES", "13"), (Blocks().First().Title, Blocks().First().Count));
        Pick("GroupBox", "year");
        Assert.Equal([.. Blocks().Select(b => b.Title).Where(t => t != "").OrderDescending()], Blocks().Select(b => b.Title).Where(t => t != ""));
        Fits("a estante por ano");
        if (shots != null) Save(window, shots, "colecao_estante_ano");
        Pick("GroupBox", "none");
        Pick("SortBox", "name");
        Assert.Equal(("", 501, 510), (Blocks().First().Title, Tiles().First().Id, Tiles().Last().Id));
        Fits("a estante sem separar");
        Pick("GroupBox", "console");
        Pick("SortBox", "last");

        // a linha do tempo: os em andamento, e um mês depois do outro
        Press("View_timeline");
        IEnumerable<CollectionView.MonthRow> Line() => rows.Items.Cast<CollectionView.MonthRow>();
        Assert.Equal(("Em andamento", "3 jogos", 59, false, true), (Line().First().Title, Line().First().Text, Tiles().Count(), Shown("SortBox"), Shown("Rail")));
        Assert.Equal(("50º", "25º", ""), (Tiles().Single(i => i.Mark == "50º").Mark, Tiles().Single(i => i.Mark == "25º").Mark, Tile(501).Mark));
        Assert.Equal(503, Below()!.Id); // o escolhido na estante
        Fits("a linha do tempo com um jogo");
        Escape(window);
        Assert.False(Shown("PickedArea"));
        Fits("a linha do tempo");
        if (shots != null) { Pause(300); Save(window, shots, "colecao_linha"); }
        Skins(window, settings, shots, "colecao_linha");
        var years = Part<ItemsControl>("RailList").Items.Cast<CollectionView.YearLine>().ToList();
        Assert.Equal((56, true), (years.Sum(y => int.Parse(y.Text)), years[0].IsHere));
        var far = years[2].Year;
        Hit(FindAll<Button>(Part<ItemsControl>("RailList")).First(b => b.DataContext == years[2]));
        var place = ((ListBoxItem)rows.ItemContainerGenerator.ContainerFromItem(Line().First(r => r.Year == far))).TransformToAncestor(rows).Transform(new()).Y;
        Assert.True(Math.Abs(place) < 2 && Part<ItemsControl>("RailList").Items.Cast<CollectionView.YearLine>().Single(y => y.IsHere).Year == far, $"{far} ficou em {place}");
        Press("SortTurn");
        Assert.Equal((569, "Em andamento", "Mais antigos primeiro  ↑"), (Tiles().First().Id, Line().Last(r => r.Title != "").Title, Part<Button>("SortTurn").Content));
        Assert.True(scroll.VerticalOffset < 1 && new Settings(settings.Folder).Data.Collection is { Oldest: true, View: "timeline" });
        Press("SortTurn");
        Assert.Equal(asked, Requests());

        // as partes demoradas se dividem entre colecao1, colecao2 e colecao3
        var part = Environment.GetEnvironmentVariable("CNM_PARTE") ?? "";
        bool Runs(int number) => !part.StartsWith("colecao") || part.EndsWith(number.ToString());
        // os que não estão à vista não existem na tela
        void Reveal(int id) { rows.ScrollIntoView(rows.Items.Cast<CollectionView.Row>().First(r => r is CollectionView.ShelfRow s ? s.Blocks.Any(b => b.Items.Any(i => i.Id == id)) : ((CollectionView.MonthRow)r).Items.Any(i => i.Id == id))); Pause(40); }

        // cada visão em cada janela, nos dois idiomas, fechada e com um jogo aberto
        foreach (var language in new[] { "en", "pt" }.Where(l => Runs(l == "en" ? 1 : 2)))
            foreach (var (w, h) in new[] { (1360, 860), (1920, 1080), (1280, 720), (1120, 700), (900, 700), (600, 1000), (500, 620) })
                foreach (var look in new[] { "list", "shelf", "timeline" })
                {
                    Lang.Use(language);
                    (window.Width, window.Height) = (w, h);
                    Press("View_" + look);
                    scroll.ScrollToTop();
                    Pause(50);
                    var name = $"{look} {language} {w}x{h}";
                    Fits(name);
                    Assert.Equal((look == "list" && w >= 1120, look == "timeline" && w >= 900), (Shown("Side"), Shown("Rail")));
                    if (shots != null) { Pause(150); Save(window, shots, $"colecao_{look}_{language}_{w}x{h}"); }
                    if (language == "en") continue;
                    if (look == "list") Open(503); else { Reveal(503); Hit(button(503)); Press("PickedOpen"); }
                    Fits(name + " aberto");
                    if (shots != null) { Pause(150); Save(window, shots, $"colecao_{look}_{language}_{w}x{h}_aberto"); }
                    Escape(window);
                    if (look != "list") Escape(window);
                    Assert.Equal((0, view.IsVisible), (games.Opened, true));
                }

        Lang.Use("pt");
        // numa janela estreita, a ordem das conquistas vem de uma lista, também com o jogo no lugar dos outros
        (window.Width, window.Height) = (500, 620);
        Press("View_shelf");
        Assert.True(Shown("SetBox") && !Shown("SetWide"));
        Reveal(503);
        Hit(button(503));
        Press("PickedOpen");
        Assert.True(Shown("BackSetBox") && !Shown("SetBox"));
        Pick("BackSetBox", "newest");
        Assert.Equal(("newest", false), (o.SetOrder, Below()!.Details!.Badges[0].Tip.StartsWith("Conquista número 1\n")));
        Press("Back");
        Pick("SetBox", "unlocked");
        Assert.Equal(("unlocked", true), (new Settings(settings.Folder).Data.Collection.SetOrder, Shown("Rows")));

        // com o teclado: Enter abre na lista
        (window.Width, window.Height) = (1360, 860);
        Press("View_list");
        var head = (ListBoxItem)rows.ItemContainerGenerator.ContainerFromIndex(0);
        head.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Pause(50);
        Assert.True(List().First().IsOpen);
        Escape(window);

        // o tamanho: a letra cresce na proporção, e o que não cabe na janela vale até onde dá
        foreach (var look in Runs(3) ? new[] { "list", "shelf", "timeline" } : [])
        {
            Press("View_" + look);
            foreach (var (w, h, percent) in new[] { (2560, 1405, 150), (2560, 1405, 200), (1920, 1080, 130), (1360, 860, 200), (1360, 860, 80), (900, 700, 120), (500, 620, 200), (500, 620, 80) })
            {
                (window.Width, window.Height, o.Zoom) = (w, h, percent);
                games.Save();
                Pause(60);
                scroll.ScrollToTop();
                Fits($"{look} {percent}% {w}x{h}");
                TipsGrow(Part<FrameworkElement>("Page"), Part<ScaleTransform>("Zoom").ScaleX, $"{look} {percent}% {w}x{h}");
                var shown = Math.Min(percent, Math.Max(100, 100 * Math.Min(view.ActualWidth / 480, view.ActualHeight / 345)));
                var letter = Part<ComboBox>("ConsoleBox").TransformToAncestor(view).TransformBounds(new(0, 0, 0, 100)).Height;
                Assert.True(Math.Abs(letter - shown) <= 1, $"{look} {percent}% em {w}x{h}: ficou em {letter}%");
                if (shots != null) { Pause(120); Save(window, shots, $"colecao_{look}_{percent}_{w}x{h}"); }
            }
        }
        // com um jogo aberto, a mesma dica de conquista abre grande, pequena e normal, conforme o tamanho da hora
        (window.Width, window.Height) = (2560, 1405);
        Press("View_list");
        foreach (var percent in new[] { 200, 80, 100 })
        {
            o.Zoom = percent;
            games.Save();
            Pause(60);
            scroll.ScrollToTop();
            if (!Of(503).IsOpen) { Open(503); Wait(() => Of(503).Details is { Badges.Count: 36 }); }
            Pause(60);
            Assert.NotEmpty(FindAll<Border>(rows).Where(b => b.ToolTip is ToolTip));
            TipsGrow(Part<FrameworkElement>("Page"), percent / 100.0, $"jogo aberto em {percent}%");
            if (shots == null) continue;
            var badge = FindAll<Border>(rows).First(b => b.ToolTip is ToolTip);
            var big = (ToolTip)badge.ToolTip;
            big.Opacity = 1;
            big.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            big.Arrange(new(big.DesiredSize));
            big.UpdateLayout();
            var room = new DrawingVisual();
            using (var d = room.RenderOpen()) d.DrawRectangle(new VisualBrush(big), null, new(big.DesiredSize));
            var image = new RenderTargetBitmap((int)Math.Ceiling(big.DesiredSize.Width), (int)Math.Ceiling(big.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
            image.Render(room);
            using var file = File.Create(Path.Combine(shots, $"dica_em_{percent}.png"));
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } }.Save(file);
        }
        Open(503);
        (window.Width, window.Height, o.Zoom) = (1360, 860, 100);
        Press("View_list");

        // o que aparece: cada opção muda só a sua parte
        Press("OptionsButton");
        (window.Width, window.Height) = (1920, 1080);
        Pause(80);
        Fits("opções da coleção");
        if (shots != null) { Pause(150); Save(window, shots, "colecao_opcoes"); }
        void Flip(string name) => Hit(FindAll<CheckBox>(Part<StackPanel>("OptionList")).Single(c => c.Name == "Set_" + name));
        Flip("colMarks");
        Assert.Equal((false, true, true), (Shown("MarksArea"), Shown("YearsArea"), Shown("Side")));
        Flip("colYears");
        Assert.False(Shown("Side"));
        Flip("wantSubsets");
        Assert.Equal(57, List().Count());
        Assert.True(new Settings(settings.Folder).Data.Collection is { Marks: false, Years: false, Subsets: false });
        SlideAt(Part<SizeSlider>("SizeOption"), () => o.Zoom, 80);
        Escape(window);
        Assert.True(!Shown("Drawer") && view.IsVisible);
        (o.Marks, o.Years, o.Subsets, o.Zoom) = (true, true, true, 100);
        games.Save();
        (window.Width, window.Height) = (1360, 860);
        Pause(80);

        // atualizar: busca de novo; sem resposta, o que havia continua à vista, com o motivo
        asked = Requests();
        Press("Update");
        Wait(() => !games.IsLoading);
        Assert.Equal(asked + 1, Requests());
        Assert.StartsWith("Atualizado às ", Part<TextBlock>("UpdateNote").Text);
        site.Failing = "GetUserCompletionProgress";
        _ = games.RefreshAsync();
        Wait(() => !games.IsLoading);
        Pause(40);
        Assert.Equal((59, "Não deu para atualizar. " + Lang.T("errServer")), (List().Count(), Part<TextBlock>("UpdateNote").Text));
        Fits("com o erro");
        foreach (var (w, h) in new[] { (900, 700), (500, 620), (1360, 860) }) // em qualquer janela
        {
            (window.Width, window.Height) = (w, h);
            Pause(80);
            Assert.True(Shown("UpdateNote"), $"o erro não aparece em {w}x{h}");
            Fits($"com o erro {w}x{h}");
            if (shots != null) Save(window, shots, $"colecao_erro_{w}x{h}");
        }
        // o perfil usa a mesma resposta
        site.Failing = "";
        _ = games.RefreshAsync();
        Wait(() => !games.IsLoading);
        asked = Requests();
        window.ShowProfile(true);
        Pause(60);
        window.ShowProfile(false);
        Assert.True(view.IsVisible && asked == Requests(), "o perfil consultou de novo os jogos da Coleção");

        SendTheme(window, light: !Theme.IsLight);
        Pause(60);
        if (shots != null) { Press("View_timeline"); Pause(200); Save(window, shots, "colecao_tema"); Press("View_shelf"); Pause(200); Save(window, shots, "colecao_tema_estante"); Press("View_list"); Pause(200); Save(window, shots, "colecao_tema_lista"); }
        SendTheme(window, light: !Theme.IsLight);
        Assert.All(FindAll<HelpTip>(view).Where(t => t.IsVisible), t => Assert.False(string.IsNullOrEmpty(t.Text)));

        // uma coleção enorme: sair da aba solta as imagens, e voltar cai no mesmo lugar
        var few = site.Progress;
        site.Progress = Enumerable.Range(0, 1200).Select(i => (object)new { GameID = 3000 + i, Title = $"Jogo {i}", ImageIcon = $"/Images/9{i:00000}.png", ConsoleName = consoles[i % 10], MaxPossible = 10, NumAwardedHardcore = 10, MostRecentAwardedDate = Ago(i), HighestAwardKind = "mastered", HighestAwardDate = Ago(i) }).ToList();
        if (Runs(3) && shots == null)
        {
            _ = games.RefreshAsync();
            Wait(() => List().Count() == 1200);
            scroll.ScrollToVerticalOffset(30000);
            Pause(80);
            var (place2, first2) = (Math.Round(scroll.VerticalOffset), games.Picture("/Images/900000.png"));
            window.ShowPlay(false);
            Assert.Null(rows.ItemsSource);
            Press("TabCollection");
            Pause(80);
            Assert.Equal((1200, place2), (List().Count(), Math.Round(scroll.VerticalOffset)));
            Assert.NotSame(first2, games.Picture("/Images/900000.png"));
            Fits("uma coleção enorme");
        }
        site.Progress = few;

        // outro usuário, sem nada; com erro
        site.Friend = "Fulana";
        site.Progress = [];
        _ = watcher.SwitchAsync(watcher.Api.For("Fulana"));
        Wait(() => games.IsReady && model.UserName == "Fulana");
        Pause(60);
        Assert.Equal(("Nenhum jogo ainda", "Escolher jogo", false), (Part<TextBlock>("MessageTitle").Text, Part<Button>("MessageButton").Content, Shown("Toolbar")));
        Fits("vazia");
        if (shots != null) Save(window, shots, "colecao_vazia");
        site.Failing = "GetUserCompletionProgress";
        _ = watcher.SwitchAsync(watcher.Api.For("jogador"));
        Wait(() => games.Error != null && !games.IsLoading);
        Pause(60);
        Assert.Equal((Lang.T("errServer"), "Tentar de novo"), (Part<TextBlock>("MessageTitle").Text, Part<Button>("MessageButton").Content));
        site.Failing = "";
        Press("MessageButton");
        Wait(() => games.IsReady);
        site.Friend = "";
        site.Playtime = 0;
        window.ShowPlay(false);
        Assert.False(games.IsOpen);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);

        void Fits(string where)
        {
            Pause(60);
            CheckHeader(window, where);
            var room = new Rect(view.RenderSize);
            Rect At(FrameworkElement e) => e.TransformToAncestor(view).TransformBounds(new(e.RenderSize));
            bool Seen(Rect area) { var list = At(rows); return area.Top >= list.Top - 0.5 && area.Bottom <= list.Bottom + 0.5; }
            foreach (var text in FindAll<TextBlock>(view).Where(t => t.IsVisible && t.ActualWidth > 0 && t.Text != "" && Parent<ComboBox>(t) == null))
            {
                var area = At(text);
                Assert.True(area.Left >= -0.5 && area.Right <= room.Right + 0.5, $"{where}: \"{text.Text}\" para fora da janela, em {area} de {room}");
                var row = Parent<ListBoxItem>(text);
                if (row != null && !Seen(At(row))) continue; // a parte que rola
                Assert.True(text.TextTrimming != TextTrimming.None || LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
                for (var around = VisualTreeHelper.GetParent(text); around != view; around = VisualTreeHelper.GetParent(around))
                    if (around is FrameworkElement box && LayoutInformation.GetLayoutClip(box) is { } clip)
                    {
                        var seen = box.TransformToAncestor(view).TransformBounds(clip.Bounds);
                        Assert.True(area.Left >= seen.Left - 0.6 && area.Right <= seen.Right + 0.6, $"{where}: \"{text.Text}\" cortado por {box.GetType().Name} {box.Name}: {area} em {seen}");
                    }
            }
            void Apart(IEnumerable<FrameworkElement> all, string what)
            {
                var areas = all.Where(e => e.IsVisible && e.ActualWidth > 0).Select(e => (e, Area: Rect.Inflate(At(e), -0.6, -0.6))).ToList();
                for (var i = 0; i < areas.Count; i++)
                    for (var k = i + 1; k < areas.Count; k++)
                        Assert.False(areas[i].Area.IntersectsWith(areas[k].Area), $"{where}: em {what}, {areas[i].e.Name} {(areas[i].e as TextBlock)?.Text} sobre {areas[k].e.Name} {(areas[k].e as TextBlock)?.Text}");
            }
            Apart(Part<WrapPanel>("Filters").Children.Cast<FrameworkElement>().Append(Part<Grid>("SetArea")).Distinct().Append(Part<Grid>("FindArea")).Append(Part<DockPanel>("UpdateArea")).Append((FrameworkElement)Part<StackPanel>("ViewChoices").Parent), "os filtros");
            foreach (var row in FindAll<ListBoxItem>(rows).Where(r => r.IsVisible)) Apart(FindAll<TextBlock>(row).Where(t => t.Text != ""), "uma linha");
            Apart(FindAll<TextBlock>(Part<Border>("PickedArea")).Where(t => t.Text != "" && Parent<ScrollViewer>(t) == null), "o jogo escolhido");
            foreach (var one in FindAll<Button>(view).Where(b => b.IsVisible && (Parent<ListBoxItem>(b) is not { } row || Seen(At(row)))))
                Assert.True(At(one).Right <= room.Right + 0.5 && At(one).Left >= -0.5, $"{where}: o botão {one.Name} {one.Content} saiu da janela");
            Assert.True(Shown("Rows") || Shown("MessageArea") || Shown("Back") && Shown("PickedArea"), $"{where}: a página ficou vazia");
            if (!Shown("Rows")) return;
            var list = Find<ScrollViewer>(rows, _ => true);
            Assert.All(FindAll<ListBoxItem>(rows), r => Assert.True(Math.Abs(r.ActualWidth - list.ViewportWidth) < 1, $"{where}: linha de {r.ActualWidth:0} numa lista de {list.ViewportWidth:0}"));
            var open = where.EndsWith("aberto");
            Assert.True(list.ViewportHeight >= 100, $"{where}: sobraram {list.ViewportHeight:0} de altura para os jogos");
            if (open || o.View != "list") return;
            var visible = FindAll<ListBoxItem>(rows).Count(r => Seen(At(r)));
            if (shots != null && visible < 2) Save(window, shots, "poucos_jogos");
            Assert.True(visible >= Math.Min(where == "com o erro 500x620" ? 1 : 2, rows.Items.Count), $"{where}: só {visible} jogos à vista"); // na menor janela, o aviso ocupa o lugar de um
        }
    }

    /// <summary>O Mural em cada janela, nos dois idiomas e nos tamanhos dos extremos, com nomes curtos e compridos: nada cortado, nada para fora e nada em cima de nada.</summary>
    static void CheckFeed(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        var (view, feed, o) = ((FeedView)window.FindName("FeedArea"), window.Feed, settings.Data.Feed);
        T Part<T>(string name) => (T)view.FindName(name);
        bool Shown(string name) => Part<UIElement>(name).IsVisible;
        void Hit(ButtonBase button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, $"{button.Name} {button.Content} não está à vista");
            if (button is ToggleButton toggle) toggle.IsChecked = button is RadioButton || toggle.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(50);
        }
        void Press(string name) => Hit(view.FindName(name) as ButtonBase ?? window.FindName(name) as ButtonBase ?? FindAll<ButtonBase>(view).First(b => b.Name == name && b.IsVisible));
        void Pass(int seconds) { for (var i = 0; i < seconds; i++) { Later += TimeSpan.FromSeconds(1); feed.Tick(); Pause(1); } Pause(40); }
        (window.Width, window.Height) = (1360, 860);
        Lang.Use("pt");
        settings.Data.Username = "jogador";
        window.ShowPlay(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);

        // o próximo meio-dia: as conquistas caem sempre nos mesmos dias, e o relógio não volta
        var noon = (DateTime.UtcNow + Later).ToLocalTime().AddHours(12).Date.AddHours(12);
        Later += noon - (DateTime.UtcNow + Later).ToLocalTime();
        DateTime At(double hours) => noon.AddHours(-hours).ToUniversalTime();
        site.Follows.Clear();
        site.Periods.Clear();
        site.Follows.AddRange([new("P1", "Exploradora", 9000, 0), new("P2", "Zeca", 120, 40), new("P3", "UmNomeDeUsuarioBemComprido", 98300, 0), .. Enumerable.Range(1, 14).Select(i => new Followed("Q" + i, "Jogador" + i, i, 0))]);
        site.WonBy["jogador"] = [new(At(1.2), 1, Title: "Resgate silencioso", Description: "Salve o prisioneiro antes que o alarme toque na fase 2")];
        site.WonBy["P1"] =
        [
            new(At(0.4), 11, Title: "Sem olhar para trás", Description: "Atravesse a ponte sem parar", Points: 5, Game: 2, GameTitle: "Couraça", Console: "SNES/Super Famicom"),
            new(At(0.9), 12, Title: "Colecionadora", Description: "Encontre todos os segredos da floresta", Points: 25, Game: 2, GameTitle: "Couraça", Console: "SNES/Super Famicom"),
            new(At(26), 13, Title: "Primeiro passo", Description: "Termine o tutorial", Points: 1, Game: 2, GameTitle: "Couraça", Console: "SNES/Super Famicom"),
        ];
        site.WonBy["P2"] = [new(At(2.5), 21, Hardcore: false, Title: "Maré cheia", Description: "", Game: 5, GameTitle: "~Hack~ Maré baixa", Console: "Game Boy Color")];
        site.WonBy["P3"] = [new(At(3), 31, Title: "A conquista de título mais comprido de toda a coleção, que não caberia numa linha só de uma janela estreita (parte dois)", Points: 100, Game: 6, Console: "NES/Famicom",
            Description: "Termine a fase 7 sem levar dano, sem usar nenhum item, com todos os aliados vivos e em menos de quatro minutos no relógio do jogo, a partir do começo da fase [Desativado com trapaças]",
            GameTitle: "O jogo de nome mais comprido de toda a coleção, com subtítulo, parte dois e tudo [Subset - Sem levar dano]"),
            .. Enumerable.Range(0, 40).Select(i => new FakeSite.Win(At(50 + i * 12), 100 + i, GameTitle: "Deriva", Console: "Dreamcast", Description: $"Tarefa {i}"))];
        (o.Open, o.Zoom, o.Text, o.Softcore, o.Auto) = (false, 100, true, true, true);
        o.Hidden.Clear();

        // a aba abre e busca; a barra e o rodapé ficam onde estavam
        string Bar() => string.Join("|", new[] { "Header", "Footer" }.SelectMany(n => FindAll<FrameworkElement>((DependencyObject)window.FindName(n))).Where(e => e.IsVisible && e.Name != "" && e.Name != "CountdownText" && Parent<RadioButton>(e) == null)
            .Select(e => $"{e.Name} {e.TransformToAncestor(window).Transform(new())} {e.RenderSize}"));
        window.Play.Tick();
        Pause(80); // a barra de progresso e o tempo de jogo terminam de mudar
        var bar = Bar();
        Press("TabFeed");
        Wait(() => feed.Following != null);
        Pass(3);
        Assert.True(view.IsVisible && !((UIElement)window.FindName("Home")).IsVisible);
        Assert.True(bar == Bar(), "a barra ou o rodapé mudaram com o Mural aberto: " + string.Join("; ", bar.Split('|').Except(Bar().Split('|')).Concat(Bar().Split('|').Except(bar.Split('|')))));
        Assert.True(new Settings(settings.Folder).Data is { Feed.Open: true, Want.Open: false, Play.Open: false }); // é a que abre na próxima vez
        Assert.True(Shown("Strip") && Shown("StripBar") && !Shown("StripGo") && Part<TextBlock>("StripTitle").Text.EndsWith("18 pessoas") && Part<TextBlock>("StripTitle").Text.StartsWith("Buscando o que há de novo"), Part<TextBlock>("StripTitle").Text);
        if (shots != null) { Pause(300); Save(window, shots, "mural_buscando"); }
        Pass(20);
        Assert.False(feed.IsRunning || Shown("Strip"));
        var rows = Part<ListBox>("Rows");
        string Kinds(int count) => string.Join(" ", rows.Items.Cast<FeedView.Row>().Take(count).Select(r => r switch { FeedView.DayRow d => d.Text, FeedView.PersonRow p => p.Name, FeedView.UnlockRow u => u.Unlock.Id.ToString(), _ => "fim" }));
        Assert.Equal("Hoje Exploradora 11 12 Jogador 1 Zeca 21 UmNomeDeUsuarioBemComprido 31 Ontem Exploradora 13", Kinds(13));
        FeedView.UnlockRow Row(int id) => rows.Items.OfType<FeedView.UnlockRow>().Single(r => r.Unlock.Id == id);
        Assert.Equal(("5 pontos", "Couraça · SNES", true), (Row(11).Points, Row(11).Game, Row(1).IsCurrent));
        Assert.Equal("Maré baixa · Hack · Game Boy Color", Row(21).Game);
        Assert.Equal(("1 ponto", false), (Row(13).Points, Row(21).Hardcore));
        Assert.StartsWith("Exploradora desbloqueou Sem olhar para trás em Couraça, ", Row(11).Spoken);
        Assert.StartsWith("Desde ", Part<TextBlock>("Since").Text);
        Assert.Contains("atualizado às ", Part<TextBlock>("Since").Text);
        Assert.Equal("18", Part<TextBlock>("PeopleCount").Text);

        // abrir uma: acompanhar o jogo ou ver no site
        var opened = "";
        view.OpenSite = address => opened = address;
        void Open(int id) { Click(FindAll<Grid>(rows).First(g => g.Name == "Whole" && ((FeedView.UnlockRow)g.DataContext).Unlock.Id == id), Mouse.MouseUpEvent); Pause(60); }
        bool Seen(string name) => FindAll<FrameworkElement>(rows).Any(e => e.Name == name && e.IsVisible);
        Click(FindAll<Grid>(rows).First(g => g.Name == "Whole" && ((FeedView.UnlockRow)g.DataContext).Unlock.Id == 11), Mouse.MouseUpEvent);
        Pause(60);
        Assert.True(Row(11).IsOpen && Seen("Track") && !Seen("Now"));
        if (shots != null) { Pause(300); Save(window, shots, "mural_aberta"); }
        Skins(window, settings, shots, "mural");
        Press("Site");
        Assert.Equal("https://retroachievements.org/achievement/11", opened);
        Press("Track");
        Wait(() => watcher.Game?.Id == 2);
        Pause(60);
        Assert.Equal((false, true, false), (settings.Data.FollowCurrent, Row(11).IsCurrent, Seen("Track")));
        Open(1); // abrir outra fecha a de antes
        Assert.Equal((false, true), (Row(11).IsOpen, Row(1).IsOpen));
        Escape(window);
        Assert.True(!Row(1).IsOpen && view.IsVisible);
        _ = watcher.WatchAsync(1);
        Wait(() => watcher.Game?.Id == 1);

        // cada janela, nos dois idiomas, no tamanho de fábrica e nos extremos
        foreach (var (w, h) in new[] { (1360, 860), (1920, 1080), (1120, 700), (900, 700), (600, 1000), (500, 620) })
            foreach (var language in new[] { "en", "pt" })
                foreach (var zoom in new[] { 100, 80, 200 })
                {
                    if (zoom != 100 && language == "en") continue;
                    Lang.Use(language);
                    o.Zoom = zoom;
                    (window.Width, window.Height) = (w, h);
                    feed.Save();
                    Pause(70);
                    var where = $"{w}x{h} {language} {zoom}%";
                    CheckHeader(window, "mural " + where);
                    Fits(where);
                    if (zoom != 100) continue;
                    Click(FindAll<Grid>(rows).First(g => g.Name == "Whole"), Mouse.MouseUpEvent);
                    Pause(50);
                    Fits(where + " aberta");
                    if (shots != null && language == "pt") { Pause(150); Save(window, shots, $"mural_{w}x{h}"); }
                    Escape(window);
                    if (Shown("PeopleButton"))
                    {
                        Press("PeopleButton");
                        Assert.True(Shown("PeopleArea") && !Shown("Wall"));
                        Fits(where + " pessoas");
                        if (shots != null && language == "pt") { Pause(150); Save(window, shots, $"mural_pessoas_{w}x{h}"); }
                        Escape(window);
                    }
                    Assert.True(Shown("Wall") && !Shown("PeopleArea") == Shown("PeopleButton"), where);
                    Press("OptionsButton");
                    Assert.True(Shown("Drawer"));
                    Fits(where + " opções");
                    if (shots != null && language == "pt" && w is 1360 or 500) { Pause(150); Save(window, shots, $"mural_opcoes_{w}x{h}"); }
                    Escape(window);
                    Assert.False(Shown("Drawer"));
                }
        (o.Zoom, window.Width, window.Height) = (100, 1360, 860);
        feed.Save();
        Pause(80);

        // o outro tema
        SendTheme(window, light: !Theme.IsLight);
        Fits("outro tema");
        if (shots != null) { Pause(200); Save(window, shots, "mural"); }
        SendTheme(window, light: !Theme.IsLight);

        // as pessoas: esconder, mostrar e ninguém
        void Person(string name) => Hit(FindAll<CheckBox>(Part<ItemsControl>("PeopleList")).Single(c => ((FeedView.PersonLine)c.DataContext).Name == name));
        Person("Exploradora");
        Assert.Equal("Hoje Jogador 1 Zeca 21", Kinds(5));
        Assert.Equal("17 de 18", Part<TextBlock>("PeopleCount").Text);
        Press("HideAll");
        Assert.True(Shown("MessageArea") && !Shown("Rows") && Part<TextBlock>("MessageTitle").Text == "Ninguém escolhido");
        if (shots != null) Save(window, shots, "mural_ninguem");
        var asked = site.Periods.Count;
        Press("MessageButton");
        Pass(3);
        Assert.Equal(("Hoje Exploradora 11 12", asked), (Kinds(4), site.Periods.Count)); // já estava tudo em dia

        // as opções
        Press("OptionsButton");
        Press("Set_feedSoftcore");
        Assert.DoesNotContain(rows.Items.OfType<FeedView.UnlockRow>(), r => !r.Hardcore);
        Press("Set_feedSoftcore");
        Press("Set_feedText");
        Assert.Equal("", Row(11).Description);
        Press("Set_feedText");
        SlideAt(Part<SizeSlider>("SizeOption"), () => o.Zoom, FeedOptions.LeastZoom);
        o.Zoom = 100;
        feed.Save();
        Press("CloseOptions");

        // descer busca as mais antigas; o que chega em cima não tira a pessoa do lugar
        var scroll = Find<ScrollViewer>(rows, _ => true);
        site.WonBy["P2"].AddRange(Enumerable.Range(0, 30).Select(i => new FakeSite.Win(At(24 * 35 + i), 300 + i, GameTitle: "Bigorna azul", Console: "Mega Drive")));
        Assert.False(Shown("ToTop"));
        scroll.ScrollToBottom();
        Pause(60);
        scroll.ScrollToBottom();
        Wait(() => feed.IsRunning && feed.IsOlder);
        Pass(2);
        Assert.StartsWith("Buscando as mais antigas: ", rows.Items.OfType<FeedView.EndRow>().Single().Text);
        Assert.True(Shown("ToTop") && !Shown("Strip"));
        if (shots != null) { Pause(200); Save(window, shots, "mural_descendo"); }
        Pass(20);
        Assert.Contains(rows.Items.OfType<FeedView.UnlockRow>(), r => r.Unlock.Id == 300);
        Assert.Equal("Buscar mais antigas", rows.Items.OfType<FeedView.EndRow>().Single().Button);
        scroll.ScrollToVerticalOffset(1200);
        Pause(80);
        // qual é a primeira à vista, e em que altura: mais de um ponto de diferença já seria um pulo
        (int, double) First() => FindAll<Grid>(rows).Where(g => g.Name == "Whole" && g.IsVisible).Select(g => (((FeedView.UnlockRow)g.DataContext).Unlock.Id, Y: g.TransformToAncestor(rows).Transform(new()).Y)).Where(g => g.Y >= 0).MinBy(g => g.Y);
        var first = First();
        site.WonBy["P1"].Add(new(At(-0.1), 14, Title: "Chegou agora", Game: 2, GameTitle: "Couraça", Console: "SNES"));
        site.Follows[0] = site.Follows[0] with { Points = 9010 };
        Later += TimeSpan.FromMinutes(20);
        _ = feed.LoadAsync(true);
        Pass(4);
        Assert.Equal("Hoje Exploradora 14", Kinds(3));
        Assert.True(first.Item1 == First().Item1 && Math.Abs(first.Item2 - First().Item2) <= 1, $"a lista pulou de {first} para {First()}");
        Press("ToTop");
        Pause(60);
        Assert.True(scroll.VerticalOffset < 1 && !Shown("ToTop"));
        // no alto, o que chega aparece
        site.WonBy["P1"].Add(new(At(-0.2), 15, Title: "E mais uma", Game: 2, GameTitle: "Couraça", Console: "SNES"));
        site.Follows[0] = site.Follows[0] with { Points = 9020 };
        Press("RefreshButton"); // o botão da barra também atualiza o mural
        Wait(() => !feed.IsLoading);
        Pass(4);
        Assert.Equal(("Hoje Exploradora 15 14", true), (Kinds(4), scroll.VerticalOffset < 1));

        // o botão da própria tela, com o que o usuário acabou de ganhar
        site.WonBy["jogador"].Add(new(At(-0.3), 16, Title: "A minha"));
        var update = Part<RefreshButton>("Update");
        Wait(() => !update.IsBusy);
        Press("Update");
        Assert.True(update.IsBusy && !update.IsEnabled);
        Pass(4);
        Wait(() => !update.IsBusy);
        Assert.Equal("Hoje Jogador 16", Kinds(3));

        // sem internet: o que já veio continua, com o aviso e o botão
        site.Offline = true;
        _ = feed.LoadAsync(true);
        Wait(() => feed.Error != null);
        Pause(50);
        Assert.True(Shown("Strip") && Shown("StripGo") && Shown("Rows") && Part<TextBlock>("StripTitle").Text == "Não deu para atualizar o mural");
        Fits("sem internet");
        if (shots != null) Save(window, shots, "mural_sem_internet");
        site.Offline = false;
        Press("StripGo");
        Wait(() => !feed.IsLoading);
        Pass(3);
        Assert.False(Shown("Strip"));

        // quem não segue ninguém
        site.Follows.Clear();
        site.WonBy["jogador"].Clear();
        o.Hidden.Clear();
        feed.IsOpen = false;
        _ = watcher.SwitchAsync(watcher.Api.For("jogador"));
        feed.IsOpen = true;
        Wait(() => !feed.IsLoading);
        Pass(3);
        Assert.Equal("Você ainda não segue ninguém", Part<TextBlock>("MessageTitle").Text);
        if (shots != null) Save(window, shots, "mural_vazio");
        Press("MessageButton");
        Assert.Equal("https://retroachievements.org", opened);
        site.WonBy.Clear();
        window.ShowPlay(false);
        settings.Data.FollowCurrent = false;
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);

        void Fits(string where)
        {
            Assert.Null(LayoutInformation.GetLayoutClip(Part<FrameworkElement>("Page")));
            var screen = Rect.Inflate(new Rect(view.RenderSize), 0.6, 0.6);
            Rect Area(FrameworkElement e) => e.TransformToAncestor(view).TransformBounds(new Rect(e.RenderSize));
            var viewport = Find<ScrollViewer>(rows, _ => true);
            foreach (var text in FindAll<TextBlock>(view).Where(t => t.IsVisible && t.Text != "" && t.ActualWidth > 0 && t.Text[0] is < '\uE000' or > '\uF8FF')) // sem as setas da barra de rolagem
            {
                var area = Area(text);
                Assert.True(area.Left >= screen.Left && area.Right <= screen.Right, $"{where}: \"{text.Text}\" para fora, em {area}");
                Assert.True(LayoutInformation.GetLayoutClip(text) == null || text.TextTrimming != TextTrimming.None, $"{where}: \"{text.Text}\" cortado");
                // o tamanho da letra na tela
                Assert.True(text.Text == "?" || text.FontSize * area.Height / text.ActualHeight >= 9.5, $"{where}: \"{text.Text}\" pequeno demais");
            }
            void Apart(IEnumerable<FrameworkElement> all, string what)
            {
                var areas = all.Where(e => e.IsVisible && e.ActualWidth > 0).Select(e => (e, Area: Rect.Inflate(Area(e), -0.6, -0.6))).Where(a => !a.Area.IsEmpty).ToList();
                for (var i = 0; i < areas.Count; i++)
                    for (var k = i + 1; k < areas.Count; k++)
                        Assert.False(areas[i].Area.IntersectsWith(areas[k].Area), $"{where}: em {what}, {areas[i].e.Name} {(areas[i].e as TextBlock)?.Text} sobre {areas[k].e.Name} {(areas[k].e as TextBlock)?.Text}");
            }
            Apart(new[] { "Since", "ToTop", "Update" }.Select(Part<FrameworkElement>), "o alto do mural");
            Apart(new[] { "PeopleButton", "Strip", "PeopleArea", "Wall" }.Select(Part<FrameworkElement>), "a página");
            Apart(FindAll<ButtonBase>(Part<Border>("PeopleArea")).Where(b => Parent<ScrollBar>(b) == null).Cast<FrameworkElement>().Concat(FindAll<TextBlock>(Part<Border>("PeopleArea")).Where(t => Parent<ButtonBase>(t) == null && Parent<HelpTip>(t) == null)).Where(e => Area(e).Bottom < screen.Bottom - 20), "as pessoas");
            Assert.True(!Shown("PeopleArea") || Area(Part<FrameworkElement>("PeopleArea")).Bottom <= screen.Bottom, $"{where}: as pessoas passam do rodapé");
            if (!Shown("Rows")) return;
            foreach (var row in FindAll<ListBoxItem>(rows).Where(r => r.IsVisible))
            {
                Assert.True(Math.Abs(row.ActualWidth - viewport.ViewportWidth) < 1, $"{where}: linha de {row.ActualWidth:0} numa lista de {viewport.ViewportWidth:0}");
                Apart(FindAll<TextBlock>(row).Where(t => t.Text != ""), "uma linha");
            }
            Assert.True(FindAll<Grid>(rows).Any(g => g.Name == "Whole" && Area(g).Top >= Area(rows).Top - 1 && Area(g).Top < Area(rows).Bottom - 30), $"{where}: nenhuma conquista à vista");
        }
    }

    /// <summary>
    /// A tela Jogando, em cada formato e situação, nos dois idiomas, com textos curtos e com os mais compridos do site: nada cortado, nada para fora
    /// e letra que dá para ler. E os botões, as opções, o momento da conquista, a sessão que acaba e o que ela pede à janela.
    /// </summary>
    static void CheckPlay(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string? shots)
    {
        var (view, play, o) = ((PlayView)window.FindName("PlayArea"), window.Play, settings.Data.Play);
        T Part<T>(string name) => (T)view.FindName(name);
        bool Shown(string name) => Part<UIElement>(name).IsVisible;
        // o que é da janela: a barra e o rodapé, iguais nas duas abas
        T Shared<T>(string name) => (T)window.FindName(name);
        // como um clique de verdade: o botão apertado pede o teclado, e a janela não pode tomá-lo do jogo
        void Press(string name)
        {
            var button = view.FindName(name) as ButtonBase ?? Shared<ButtonBase>(name);
            Assert.True(button.IsVisible && button.IsEnabled, name + " não está à vista");
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(20);
        }
        // de onde veio cada ativação. O Windows também ativa uma janela qualquer quando outra fecha: só interessa a que o app pediu
        var activated = new List<string>();
        window.Activated += (_, _) => { if (Environment.StackTrace is var from && from.Contains("SetFocus")) activated.Add(from); };
        void Key(Key key) { window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent }); Pause(30); }
        Rect Area(FrameworkElement e) => e.TransformToAncestor(view).TransformBounds(new Rect(e.RenderSize));
        const string Long = "The Legend of the Very Long Title: A Journey to the End of the World and Back Again";
        const string Longer = "Termine o último capítulo na dificuldade mais alta sem perder nenhum aliado, sem usar itens de cura e sem salvar durante as missões, começando de um jogo novo e sem trocar o controle, o idioma ou a velocidade do emulador até os créditos aparecerem";
        Dictionary<string, object?> Item(int id, string title, string text, string? type = null, int awarded = 40) => FakeSite.Item(id, type, title: title, description: text, points: 10, awarded: awarded, awardedHardcore: awarded / 2);
        site.Games[6] =
        [
            FakeSite.Item(61, title: "Primeiros passos", description: "Complete a primeira fase", points: 3, awarded: 81, hardcore: "2026-12-20 10:00:00"),
            Item(62, "Resgate silencioso", "Salve o prisioneiro antes que o alarme toque na fase 2", "missable", 21), Item(63, "Colecionador de mapas", "Encontre os oito mapas da torre", awarded: 8),
            Item(64, "Guardião da torre", "Vença o guardião no alto da torre", "progression", 46), Item(65, "Ninguém para trás", "Chegue ao capítulo 5 com todos os aliados vivos", "missable", 4),
            Item(66, "Velocista", "Termine a fase 3 em menos de 2 minutos", awarded: 18), Item(67, Long, Longer, "missable", 1), Item(68, "Fim da jornada", "Termine o jogo", "win_condition", 1),
        ];
        site.Times = [(61, 1500, 90), (62, 400 * 60, 90), (63, 415 * 60, 90), (64, 440 * 60, 90), (65, 540 * 60, 90), (66, 630 * 60, 90), (67, 900 * 60, 90)];
        (site.Playtime, site.Seen, site.LastGame) = (372 * 60, null, 6);
        PlayViewModel.CommentsPause = TimeSpan.FromMilliseconds(30);
        site.Comments[62] =
        [
            FakeSite.Comment("Exploradora", "O alarme só toca pela porta da frente. Suba nas caixas à esquerda e entre pelo telhado.", "2026-12-20T11:22:23.000000Z"),
            FakeSite.Comment("Server", "Exploradora edited this achievement's logic."),
            FakeSite.Comment("TorreAlta", "Dá para fazer sem arma nenhuma. Espere o guarda virar e passe por trás do carrinho.", "2026-11-02T20:10:00.000000Z"),
            FakeSite.Comment("Marujo", "Salve antes de descer a escada: depois dela não tem volta.", "2026-09-14T18:00:00.000000Z"),
            .. Enumerable.Range(1, 9).Select(i => FakeSite.Comment("Pessoa" + i, "Também consegui assim, na segunda tentativa.", "2025-05-04T18:00:00.000000Z")),
        ];
        site.Comments[63] = [FakeSite.Comment("Marujo", "O sétimo mapa fica atrás da cachoeira.")];
        site.Comments[67] = [FakeSite.Comment("PessoaDeNomeComprido", "https://exemplo/" + new string('a', 150) + " " + string.Join(" ", Enumerable.Repeat("palavra", 400))), FakeSite.Comment("Marujo", "Curto.")];
        site.Art = "/Images/112443.png"; // só nas capturas ela é baixada
        var language = Lang.Current;
        Lang.Use("pt");
        (window.Width, window.Height) = (1920, 1080);
        _ = watcher.WatchAsync(6);
        Wait(() => model.Locked.Count == 7);

        void Fits(string where, double least = 0)
        {
            Pause(40);
            var bounds = new Rect(view.RenderSize);
            bounds.Inflate(0.6, 0.6);
            // o que está por cima esconde o resto
            FrameworkElement[] covers = [Part<FrameworkElement>("Moment"), Part<FrameworkElement>("Drawer"), Part<FrameworkElement>("Over")];
            DependencyObject top = covers.FirstOrDefault(c => c.IsVisible) ?? view;
            var focus = Part<FrameworkElement>("FocusArea");
            foreach (var text in FindAll<TextBlock>(top).Where(t => t.IsVisible && t.ActualWidth > 0))
            {
                var words = new TextRange(text.ContentStart, text.ContentEnd).Text;
                if (words.Trim() == "" || Parent<ScrollViewer>(text) != null) continue; // a lista de opções rola
                var area = Area(text);
                Assert.True(LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{words}\" cortado");
                // alguém em volta que não coube também corta o que está dentro
                for (var up = VisualTreeHelper.GetParent(text); up is FrameworkElement box && up != view; up = VisualTreeHelper.GetParent(up))
                {
                    var seen = LayoutInformation.GetLayoutClip(box)?.Bounds ?? (box.ClipToBounds ? new Rect(box.RenderSize) : Rect.Empty);
                    if (seen.IsEmpty) continue;
                    Assert.True(Rect.Inflate(box.TransformToAncestor(view).TransformBounds(seen), 1, 1).Contains(area), $"{where}: \"{words}\" cortado por {box.GetType().Name} {box.Name}");
                }
                Assert.True(bounds.Contains(area), $"{where}: \"{words}\" para fora, em {area} de {bounds.Size}");
                if (focus.IsVisible && focus.IsAncestorOf(text)) Assert.True(Rect.Inflate(Area(focus), 0.6, 0.6).Contains(area), $"{where}: \"{words}\" para fora do quadro, em {area} de {Area(focus)}");
                var size = text.FontSize * Part<ScaleTransform>("Zoom").ScaleX ;
                if (least > 0 && words != "?" && !covers.Any(c => c.IsVisible)) Assert.True(size >= least, $"{where}: \"{words}\" com letra de {size:0.0}");
            }
            // a barra do alto, que é da janela
            var header = (FrameworkElement)window.FindName("Header");
            Assert.True(header.IsVisible != view.Small && Shared<UIElement>("Footer").IsVisible == header.IsVisible, $"{where}: barra à vista {header.IsVisible}, janela pequena {view.Small}");
            if (header.IsVisible) CheckHeader(window, where);
            // as partes em foco não se sobrepõem
            var rows = new[] { "FocusTop", "Subject", "Timing", "WarnButtons" }.Where(Shown).Select(n => (n, Area(Part<FrameworkElement>(n)))).ToList();
            if (top == view) foreach (var (a, b) in rows.Zip(rows.Skip(1))) Assert.True(a.Item2.Bottom <= b.Item2.Top + 0.6, $"{where}: {a.n} por cima de {b.n}");
            // cada comentário que aparece está inteiro na área, ou termina em "…"
            var talk = Part<FrameworkElement>("CommentsRoom");
            if (top == view && talk.IsVisible) foreach (var text in FindAll<TextBlock>(talk).Where(t => t.IsVisible && t.ActualHeight > 0)) Assert.True(Area(text).Bottom <= Area(talk).Bottom + 0.6, $"{where}: comentário para fora");
            var queue = Part<FrameworkElement>("QueueRoom");
            if (top == view && queue.IsVisible) foreach (var row in FindAll<Button>(queue)) Assert.True(Area(row).Bottom <= Area(queue).Bottom + 0.6, $"{where}: linha da fila cortada");
        }
        (int W, int H)[] sizes = [(1920, 1080), (1280, 720), (1000, 600), (2560, 1080), (1080, 1920), (600, 1000), (760, 460), (420, 280)];
        (int W, int H)[] main = [(1920, 1080), (1280, 720), (1080, 1920), (760, 460), (420, 280)];
        // põe esta em foco: fixada, passa à frente
        void Bring(int id) { Loose(); model.TogglePin(model.Find(id)!); Pause(30); }
        void Loose() { foreach (var item in model.Locked.Where(i => i.IsPinned).ToList()) model.TogglePin(item); Pause(30); }
        // jogando1, 2 e 3 dividem o trabalho demorado, que é passar por todos os tamanhos; juntos, são o mesmo que jogando
        var part = Environment.GetEnvironmentVariable("CNM_PARTE");
        var mine = part is not ("jogando2" or "jogando3");
        // falso: daqui para a frente é com as outras partes
        bool Chapter(int n)
        {
            mine = part is not { Length: 8 } || part[^1] - '0' == n;
            if (mine || part![^1] - '0' > n) return true;
            Lang.Use(language);
            PlayView.Pace = 1;
            return false;
        }
        void Everywhere(string name, double least = 0, bool all = false)
        {
            if (!mine) return;
            foreach (var lang in all ? new[] { "pt", "en" } : ["pt"])
                foreach (var (w, h) in all ? sizes : main)
                {
                    Lang.Use(lang);
                    (window.Width, window.Height) = (w, h);
                    Pause(20);
                    Fits($"{name} {lang} {w}x{h}", least);
                    if (shots != null && lang == "pt") Save(window, shots, $"jogando_{name}_{w}x{h}");
                }
            Lang.Use("pt");
            (window.Width, window.Height) = (1920, 1080);
            Pause(30);
        }

        // as abas: a lista não cabe numa janela pequena, e a janela cresce e volta sozinha
        ((RadioButton)window.FindName("TabPlay")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(view.IsVisible && !((UIElement)window.FindName("Home")).IsVisible && new Settings(settings.Folder).Data.Play.Open);
        (window.Width, window.Height) = (500, 300);
        Pause(30);
        window.ShowPlay(false);
        Pause(30);
        Assert.True(window.ActualWidth >= 1120 && window.ActualHeight >= 600);
        window.ShowPlay(true);
        Pause(30);
        Assert.Equal((500.0, 300.0), (window.ActualWidth, window.ActualHeight));
        (window.Width, window.Height) = (1920, 1080);
        Pause(60);

        // em foco, com a fila no tempo de jogo; a sessão dos testes da lista era de outro jogo e não aparece aqui
        Later = TimeSpan.FromHours(2);
        Assert.False(play.Session.IsOver);
        Wait(() => play.State == PlayState.Focus && play.Comments != null);
        if (shots != null) { Wait(() => play.Art.Source != null); Pause(1200); }
        Assert.Equal(("Resgate silencioso", "Próxima", "Costuma sair com 6 h 40 de jogo. Você está com 6 h 12."), (Plain(Part<TextBlock>("FocusTitle").Text), Part<TextBlock>("FocusLabel").Text, new TextRange(Part<TextBlock>("TimingText").ContentStart, Part<TextBlock>("TimingText").ContentEnd).Text));
        Assert.Equal(("6 h 12 de jogo", false), (Shared<TextBlock>("Clock").Text, Shown("Bottom"))); // o progresso já está na barra
        if (shots != null) Save(window, shots, "jogando_agora");
        Skins(window, settings, shots, "jogando");
        var rows = Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>().ToList();
        Assert.Equal((63, "por volta de 6 h 55"), (rows[0].Item.Id, rows[0].Note));
        // a taxa de desbloqueio embaixo de cada ícone, na cor da raridade, com e sem o tempo em que cada uma costuma sair
        void Rates()
        {
            var shown = FindAll<TextBlock>(Part<ItemsControl>("Queue")).Where(t => t.Name == "Rate").ToList();
            var coming = Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>().ToList();
            Assert.Equal(coming.Select(r => r.Item.Rarity), shown.Select(t => t.Text));
            Assert.All(shown, t => Assert.True(t.IsVisible && t.Foreground == view.FindResource("Rarity" + ((PlayViewModel.Row)t.DataContext).Item.Tier) && t.ActualWidth <= 84));
        }
        Rates();
        o.Typical = false;
        play.Save();
        Pause(60);
        Rates();
        Assert.DoesNotContain(Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>(), r => r.Note.Contains("volta de") || r.Note.Contains('%'));
        if (shots != null) Save(window, shots, "jogando_sem_tempo");
        o.Typical = true;
        play.Save();
        Pause(60);
        Assert.True(rows.Count >= 4, $"só {rows.Count} na fila");

        // as abas: a barra do alto e o rodapé são os mesmos, no mesmo lugar, e só muda o que está no meio
        string Bar() => string.Join("|", new[] { "Header", "Footer" }.SelectMany(n => FindAll<FrameworkElement>(Shared<DependencyObject>(n))).Where(e => e.IsVisible && e.Name != "" && Parent<RadioButton>(e) == null)
            .Select(e => $"{e.Name} {e.TransformToAncestor(window).Transform(new())} {e.RenderSize} {(e.Name == "CountdownText" ? "" : (e as TextBlock)?.Text)}"));
        foreach (var (w, h) in new[] { (1920, 1080), (1360, 860), (1120, 700) })
        {
            (window.Width, window.Height) = (w, h);
            Pause(40);
            var bar = Bar();
            Assert.True(bar.Contains("ProgressArea") && bar.Contains("FullButton") && bar.Contains("Clock"));
            Assert.Equal((true, false), (Shared<Button>("OptionsButton").IsEnabled, Shared<CheckBox>("HideUnlockedBox").IsEnabled)); // cada um só vale numa aba
            window.ShowPlay(false);
            Pause(40);
            Assert.Equal((false, true), (Shared<Button>("OptionsButton").IsEnabled, Shared<CheckBox>("HideUnlockedBox").IsEnabled));
            Assert.All(["OptionsButton", "HideUnlockedBox"], n => Assert.True(Shared<FrameworkElement>(n).ToolTip is null or string { Length: > 5 }));
            Assert.True(bar == Bar(), $"{w}x{h}: a barra mudou com a aba\n{bar}\n{Bar()}");
            window.ShowPlay(true);
            Pause(40);
        }
        (window.Width, window.Height) = (1920, 1080);
        Pause(40);
        // os comentários da conquista de agora: só os de gente, do mais novo para trás, e a conquista menor em cima
        var said = Part<ItemsControl>("Comments").Items.Cast<PlayView.Line>().ToList();
        Assert.True(said.Count >= 3 && said[0] is { User: "Exploradora", Date: "20/12/2026" } && said[1].User == "TorreAlta", $"{said.Count} comentários: {said.FirstOrDefault()}");
        Assert.True(Shown("AllComments") && Part<TextBlock>("CommentsHint").Text == "" && Area(Part<FrameworkElement>("FocusArea")).Height < Area(Part<FrameworkElement>("Main")).Height * 0.6);
        Everywhere("foco", least: 9.5, all: true);

        // Pular passa para a seguinte, sem ter o que escolher na fila; desfazer é por passo, e um clique traz todas
        Assert.Empty(FindAll<ButtonBase>(Part<ItemsControl>("Queue")));
        Press("SkipButton");
        Assert.Equal(("Colecionador de mapas", "Próxima", "Puladas: 1", true), (Plain(Part<TextBlock>("FocusTitle").Text), Part<TextBlock>("FocusLabel").Text, Part<TextBlock>("SkippedText").Text, Shown("SkippedButton")));
        Press("SkipButton");
        Assert.Equal(("Guardião da torre", 2), (Plain(Part<TextBlock>("FocusTitle").Text), play.SkippedCount));
        Everywhere("pulou", all: true);
        // numa janela pequena, Pular e Desfazer aparecem com o mouse em cima, junto do resto
        foreach (var lang in new[] { "pt", "en" })
            foreach (var (w, h) in new[] { (760, 460), (420, 280) })
            {
                Lang.Use(lang);
                (window.Width, window.Height) = (w, h);
                Pause(40);
                Part<UIElement>("Top").Visibility = Visibility.Visible;
                Assert.True(Shown("SmallSkip") && Shown("SmallUndo") && Shown("SmallOptions") && Shown("Bottom") && !Shown("SkipButton") && !Shared<UIElement>("Footer").IsVisible);
                Assert.Equal((Lang.T("ofTotal", 8), "1", "12%"), (Part<TextBlock>("TotalText").Text, Part<TextBlock>("DoneText").Text, Part<TextBlock>("PercentText").Text));
                // as mesmas Configurações da barra também abrem daqui
                var (menus, open) = (0, view.SettingsRequested);
                view.SettingsRequested = () => menus++;
                Press("SmallSettings");
                view.SettingsRequested = open;
                Part<UIElement>("Top").Visibility = Visibility.Visible;
                Assert.Equal((1, false), (menus, Shown("Drawer")));
                Fits($"mouse em cima {lang} {w}x{h}");
                if (shots != null && lang == "pt") Save(window, shots, $"jogando_mouse_{w}x{h}");
            }
        Lang.Use("pt");
        (window.Width, window.Height) = (1920, 1080);
        Pause(40);
        Press("UndoButton");
        Assert.Equal(("Colecionador de mapas", 1), (Plain(Part<TextBlock>("FocusTitle").Text), play.SkippedCount));
        Press("SkippedButton");
        Assert.Equal(("Resgate silencioso", 0, false), (Plain(Part<TextBlock>("FocusTitle").Text), play.SkippedCount, Shown("SkippedButton")));

        // os textos mais compridos, em cada tamanho
        Bring(67);
        Assert.Equal("Tentando agora", Part<TextBlock>("FocusLabel").Text);
        Wait(() => play.Comments != null);
        Assert.True(Part<ItemsControl>("Comments").Items.Cast<PlayView.Line>().Single().MaxHeight is > 34 and < 2000); // um só, cortado com "…" onde a área acaba
        foreach (var size in new[] { 60, 80, 100, 125, 200 })
        {
            o.Zoom = size;
            play.Save();
            window.Width = 1900; // muda a janela, para valer o tamanho novo
            Pause(20);
            Everywhere(size == 100 ? "comprido" : "comprido_" + size, all: size == 100);
        }
        o.Zoom = 100;

        // com a descrição na fila: inteira, em menos linhas, e nunca uma fila vazia por não caber
        List<PlayViewModel.Row> Coming() => Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>().ToList();
        Loose(); // a mais comprida volta para a fila
        o.QueueText = true;
        foreach (var size in new[] { 100, 200 })
        {
            o.Zoom = size;
            play.Save();
            window.Width = 1900;
            Pause(20);
            Everywhere("descricao_" + size);
        }
        o.Zoom = 100;
        play.Save();
        Everywhere("descricao", all: true);
        Assert.All(Coming(), r => Assert.True(r.Text == r.Item.Description && r.Text != ""));
        (window.Width, window.Height) = (1000, 600);
        Pause(60);
        Assert.True(!Shown("QueueArea") || Coming().Count > 0, "a fila ficou vazia");
        o.QueueText = false;
        play.Save();
        (window.Width, window.Height) = (1920, 1080);
        Pause(40);
        Assert.All(Coming(), r => Assert.Equal("", r.Text));

        // com o mesmo tamanho, uma janela maior mostra mais da fila, com a mesma letra; em tela cheia não aparecem menos que em pé e menor
        site.Games[8] = Enumerable.Range(801, 60).Select(i => Item(i, i % 7 == 0 ? Long : $"Conquista número {i}", "Vença a fase", i % 5 == 0 ? "missable" : "progression")).ToList();
        site.Times = [.. site.Times, .. Enumerable.Range(801, 60).Select(i => (i, 400 * 60 + (i - 800) * 600, 90))];
        model.FollowCurrent = false;
        _ = watcher.WatchAsync(8);
        Wait(() => play.State == PlayState.Focus && play.Waiting.Count == 60);
        (int Rows, double Letter) At(int w, int h, int size)
        {
            o.Zoom = size;
            (window.Width, window.Height) = (w - 7, h); // passa por outra largura, para valer o tamanho novo
            Pause(20);
            window.Width = w;
            Pause(40);
            Fits($"fila {size} {w}x{h}", least: 9.5);
            TipsGrow(Part<FrameworkElement>("Body"), Math.Max(0.8, Part<ScaleTransform>("Zoom").ScaleX / 0.8), $"jogando {size}% {w}x{h}");
            if (shots != null) Save(window, shots, $"jogando_fila_{size}_{w}x{h}");
            return (Part<ItemsControl>("Queue").Items.Count, Part<ScaleTransform>("Zoom").ScaleX);
        }
        foreach (var size in new[] { 60, 80, 100, 125, 160 })
        {
            var scale = Math.Round(0.8 * size / 100, 3);
            var (medium, full, huge, tall) = (At(1500, 900, size), At(1920, 1080, size), At(2560, 1440, size), At(900, 1500, size));
            Assert.True((medium.Rows < full.Rows || size == 160 && medium.Rows == full.Rows) && full.Rows < huge.Rows, // em 160%, a letra ainda está limitada pela janela
                $"{size}: {medium.Rows}, {full.Rows}, {huge.Rows} na fila");
            Assert.True(full.Rows >= tall.Rows || size >= 125, $"{size}: {full.Rows} em tela cheia e {tall.Rows} em pé");
            if (size != 160) Assert.Equal((scale, scale), (Math.Round(full.Letter, 3), Math.Round(huge.Letter, 3)));
        }
        Assert.True(At(1920, 1080, 60).Rows > At(1920, 1080, 80).Rows && At(1920, 1080, 80).Rows > At(1920, 1080, 100).Rows);
        var beside = At(1920, 1080, 100).Rows;
        o.QueueText = true;
        Assert.InRange(At(1920, 1079, 100).Rows, 3, beside - 1);
        o.QueueText = false;
        o.Focus = o.Comments = false; // só a fila: usa a largura toda
        Assert.True(At(1920, 1079, 100).Rows > beside);
        o.Focus = o.Comments = true;
        model.FollowCurrent = true;
        _ = watcher.WatchAsync(6);
        Wait(() => play.State == PlayState.Focus && play.Waiting.Count == 7);
        (window.Width, window.Height) = (1920, 1080);
        Loose();

        if (!Chapter(2)) return;

        // a perdível por perto, quando a pessoa está jogando
        Bring(63);
        site.Seen = DateTime.UtcNow + Later;
        _ = watcher.RefreshAsync();
        Wait(() => Shown("WarnBar"));
        Pause(40);
        Assert.Equal(("Resgate silencioso", "Outras perdíveis", true), (Plain(Part<TextBlock>("FocusTitle").Text), Part<TextBlock>("QueueTitle").Text, Shown("SessionArea")));
        Assert.StartsWith("Ela costuma sair daqui a uns 2", Part<TextBlock>("WarnText").Text);
        Everywhere("perdivel", all: true);
        Later += TimeSpan.FromMinutes(1); // o que se pulou antes já não se desfaz
        Press("WarnSkip");
        Assert.Equal((false, "Colecionador de mapas", 1, true), (Shown("WarnBar"), Plain(Part<TextBlock>("FocusTitle").Text), play.SkippedCount, Shown("UndoButton")));
        Fits("desfazer");
        if (shots != null) Save(window, shots, "jogando_desfazer");
        Press("UndoButton");
        Assert.Equal((0, false), (play.SkippedCount, Shown("UndoButton")));

        // ganhou: acende no próprio quadro, um clique passa para a próxima, e a sessão conta. Várias vêm uma de cada vez
        PlayView.Pace = 1000;
        var wonLabel = Lang.T("momentUnlocked");
        string Card() => Plain(Part<TextBlock>("FocusTitle").Text);
        List<string> Lined(string list) => Part<ItemsControl>(list).Items.OfType<PlayViewModel.Row>().Select(r => r.Item.Title).ToList();
        void Click() { Part<UIElement>("FocusArea").RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); Pause(30); }
        void Win(params int[] indexes)
        {
            foreach (var i in indexes) site.Games[6][i]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            _ = watcher.RefreshAsync();
            Wait(() => Shown("Ring"));
            Pause(30);
        }
        Win(2);
        Assert.Equal(("Colecionador de mapas", wonLabel, "+10 pontos", false, false), (Card(), Part<TextBlock>("FocusLabel").Text, Part<TextBlock>("PointsText").Text, Shown("FocusTurn"), Shown("SkipButton")));
        Assert.Equal((false, "Resgate silencioso", false, "O sétimo mapa fica atrás da cachoeira."), (Shown("Moment"), Lined("Queue")[0], Lined("Latest").Contains("Colecionador de mapas"), Part<ItemsControl>("Comments").Items.OfType<PlayView.Line>().Single().Text));
        Assert.Equal(new Size(Part<FrameworkElement>("FocusArea").ActualWidth, Part<FrameworkElement>("FocusArea").ActualHeight), new(Math.Round(Part<System.Windows.Shapes.Path>("Ring").Data.Bounds.Width + 6, 3), Math.Round(Part<System.Windows.Shapes.Path>("Ring").Data.Bounds.Height + 6, 3)));
        Everywhere("momento", all: true);
        Click();
        Assert.Equal(("Resgate silencioso", "Próxima", false, "1", "+10"), (Card(), Part<TextBlock>("FocusLabel").Text, Shown("Ring"), Part<TextBlock>("SessionCount").Text, Part<TextBlock>("SessionPoints").Text));
        Assert.Equal((false, "Colecionador de mapas"), (Lined("Queue").Contains("Resgate silencioso"), Lined("Latest")[0]));
        Click(); // sem nada para adiantar, o clique não faz nada
        Assert.Equal("Resgate silencioso", Card());
        Win(3, 6); // nenhuma era a da vez: aparecem, e ela volta
        Assert.Equal(("Guardião da torre", wonLabel, "1 de 2", false), (Card(), Part<TextBlock>("FocusLabel").Text, Part<TextBlock>("FocusTurn").Text, Lined("Queue").Contains("Resgate silencioso")));
        Click();
        Assert.Equal((Long, true, true, false), (Card(), Shown("Ring"), Lined("Latest").Contains("Guardião da torre"), Lined("Latest").Contains(Long)));
        Everywhere("momento_comprido");
        Click();
        Assert.Equal(("Resgate silencioso", false), (Card(), Shown("Ring")));

        // com o quadro desligado, ele aparece só para isso; trocar de aba esquece
        settings.Data.Play.Focus = false;
        play.Save();
        Assert.False(Shown("FocusArea"));
        Win(4);
        Assert.True(Shown("FocusArea"));
        window.ShowPlay(false);
        window.ShowPlay(true);
        Pause(30);
        Assert.False(Shown("FocusArea") || Shown("Ring"));
        settings.Data.Play.Focus = true;
        play.Save();
        Pause(30);

        // com movimento: a linha percorre a borda, a que saiu vai embora e a outra chega ao lugar exato
        void Lose(int index) { site.Games[6][index]["DateEarnedHardcore"] = null; _ = watcher.RefreshAsync(); Wait(() => play.Waiting.Any(i => i.Id == 61 + index)); }
        Motion.Forced = true;
        Lose(4);
        Win(4);
        var ring = Part<System.Windows.Shapes.Path>("Ring");
        Assert.True(ring.StrokeDashOffset > 0 && ring.StrokeDashArray.Count == 2, $"{ring.StrokeDashOffset}");
        for (var i = 0; shots != null && i < 5; i++) { Save(window, shots, $"jogando_borda_{i}"); Pause(130); }
        Wait(() => ring.StrokeDashArray.Count == 0);
        Click();
        for (var i = 0; shots != null && i < 6; i++) { Save(window, shots, $"jogando_troca_{i}"); Pause(60); }
        Wait(() => Card() == "Resgate silencioso" && !ring.IsVisible);
        Pause(700);
        var body = Part<FrameworkElement>("FocusBody");
        Assert.Equal((1.0, 0.0, 0.0), (body.Opacity, body.RenderTransform.Value.OffsetX, Part<FrameworkElement>("CommentsRoom").RenderTransform.Value.OffsetX));
        // interrompida no meio, nada fica pela metade
        Lose(4);
        Win(4);
        Click();
        view.CloseMoments();
        Pause(400);
        Assert.Equal((1.0, 0.0, "Resgate silencioso", false), (body.Opacity, body.RenderTransform.Value.OffsetX, Card(), ring.IsVisible));
        Motion.Forced = false;
        Lose(4);

        if (!Chapter(3)) return;

        // opções: tudo liga e desliga, vale na hora e fica salvo
        Press("OptionsButton");
        Assert.True(Shown("Drawer"));
        Press("OptionsButton"); // o mesmo botão fecha
        Assert.False(Shown("Drawer"));
        Press("OptionsButton");
        CheckBox Switch(string name) => FindAll<CheckBox>(Part<StackPanel>("OptionList")).Single(c => c.Name == "Set_" + name);
        void Flip(string name) { var box = Switch(name); box.IsChecked = box.IsChecked != true; box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(30); }
        PlayOptions Kept() => new Settings(settings.Folder).Data.Play;
        Everywhere("opcoes", all: true);
        Assert.All(FindAll<TextBlock>(Part<StackPanel>("OptionList")), t => Assert.True(LayoutInformation.GetLayoutClip(t) == null, t.Text + " cortado"));
        foreach (var (name, area) in new[] { ("upcoming", "QueueArea"), ("session", "SessionArea") })
        {
            Assert.True(Shown(area), area);
            Flip(name);
            Assert.False(Shown(area), area);
            Fits("sem " + name);
        }
        Assert.False(Kept().Queue || Kept().Session || Shown("Side"));
        Assert.False(Switch("queueText").IsEnabled); // sem a fila, não vale
        Flip("latest");
        Assert.Equal((true, 3), (Shown("LatestArea"), Part<ItemsControl>("Latest").Items.Count));
        Flip("upcoming"); Flip("session");
        Flip("queueText");
        Assert.True(Kept().QueueText && Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>().All(r => r.Text != ""));
        Fits("descrição pela opção");
        Flip("queueText");
        Assert.False(Kept().QueueText);
        Fits("com as últimas");
        Flip("tryingNow");
        Assert.True(!Shown("FocusArea") && Shown("QueueArea") && Shown("CommentsArea"));
        Assert.StartsWith("Comentários de ", Part<TextBlock>("CommentsTitle").Text); // sem a conquista à vista, diz de qual são
        Fits("sem o foco");
        Key(System.Windows.Input.Key.Escape);
        Assert.False(Shown("Drawer"));
        if (shots != null) Save(window, shots, "jogando_sem_foco");
        Press("OptionsButton");
        Flip("playComments");
        Assert.False(Shown("Main") || Shown("CommentsArea"));
        Fits("sem o foco e sem os comentários");
        Flip("tryingNow"); Flip("latest");
        Assert.True(Shown("FocusArea") && !Shown("CommentsArea"));
        Key(System.Windows.Input.Key.Escape);
        Everywhere("sem_comentarios", all: true);
        Press("OptionsButton");
        Flip("playComments");
        // o progresso só tem opção na janela pequena, onde a barra do alto não cabe
        (window.Width, window.Height) = (760, 460);
        Pause(40);
        Assert.True(Shown("Bottom"));
        Flip("playProgress");
        Assert.False(Shown("Bottom") || Kept().Progress);
        Flip("playProgress");
        (window.Width, window.Height) = (1920, 1080);
        Pause(40);
        // as horas da pessoa e o tempo típico: cada um some sozinho
        Assert.True(Shown("Track") && Shared<TextBlock>("Clock").Text != "");
        Flip("playTime");
        Assert.True(!Shown("Track") && Shown("Timing") && Shared<TextBlock>("Clock").Text == "");
        Fits("sem o tempo de jogo");
        Flip("playTypical");
        Assert.True(!Shown("Timing") && !Kept().Typical && !Kept().PlayTime);
        Fits("sem os dois tempos");
        Flip("playTime");
        Assert.True(!Shown("Timing") && Shared<TextBlock>("Clock").Text != "");
        Flip("playTypical");
        Assert.True(Shown("Timing") && Shown("Track"));
        void Pick(string name) { FindAll<RadioButton>(Part<StackPanel>("OptionList")).Single(r => r.Name == "Pick_" + name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(20); }
        Pick("Order_site");
        Assert.Equal(PlayOrder.BySite, Kept().Order);
        Pick("Order_time");
        // o tamanho vale na hora, e o painel de opções não sai do lugar enquanto a pessoa experimenta
        var panel = Area(Part<FrameworkElement>("DrawerPanel"));
        var sizeBar = Find<Slider>(Part<StackPanel>("OptionList"), _ => true);
        foreach (var size in new[] { 200, 160, 125, 85, 60 })
        {
            sizeBar.Value = size;
            Pause(20);
            var now = Area(Part<FrameworkElement>("DrawerPanel"));
            Assert.Same(sizeBar, Find<Slider>(Part<StackPanel>("OptionList"), _ => true)); // refeita, soltaria o mouse de quem arrasta
            Assert.Equal(size > 130, Find<SizeSlider>(view, _ => true).Note != ""); // diz quando a janela não comporta
            Assert.True(Kept().Zoom == size && Math.Abs(now.Left - panel.Left) < 1 && Math.Abs(now.Width - panel.Width) < 1, $"{size}: {now} era {panel}");
        }
        SlideAt(Find<SizeSlider>(view, _ => true), () => o.Zoom, 60);
        Press("CloseOptions");
        // cada dica do "?" tem texto e nome para o leitor de tela
        Assert.All(FindAll<HelpTip>(view), t => Assert.True(!string.IsNullOrEmpty(t.Text) && System.Windows.Automation.AutomationProperties.GetName(t) == "Ajuda"));

        // parou de jogar: a sessão, e um clique volta às conquistas
        Later += PlaySession.Quiet;
        Wait(() => Shown("Over"));
        Assert.StartsWith("Parado há 12 min", Part<TextBlock>("OverIdle").Text);
        bool Shaded() => Shared<UIElement>("HeaderShade").IsVisible && Shared<UIElement>("FooterShade").IsVisible;
        Assert.True(Shaded()); // a barra e o rodapé escurecem junto
        window.ShowPlay(false);
        Assert.False(Shaded());
        window.ShowPlay(true);
        Pause(40);
        Assert.True(Shaded());
        Everywhere("parado", all: true);
        Press("Over");
        Assert.True(!Shown("Over") && Shown("FocusArea") && !Shaded());
        site.Seen = DateTime.UtcNow + Later;
        _ = watcher.RefreshAsync();
        Wait(() => play.Session.IsPlaying);

        // "Ver todos" abre os comentários na Lista
        Bring(62);
        Wait(() => Shown("AllComments"));
        Press("AllComments");
        Wait(() => model.Comments.Items.Count > 1);
        Assert.True(!view.IsVisible && model.Comments.IsOpen);
        model.Comments.Close();
        window.ShowPlay(true);
        Pause(40);

        // sem jogo, sem conquistas e com tudo obtido
        var (current, times) = (settings.Data.GameId, site.Times);
        site.Times = [];
        model.FollowCurrent = false;
        _ = watcher.WatchAsync(3);
        Wait(() => play.State == PlayState.Empty);
        Assert.Equal((Lang.T("noAchievements"), Lang.T("chooseGame")), (Part<TextBlock>("NothingTitle").Text, Part<Button>("NothingButton").Content));
        Everywhere("vazio");
        settings.Data.GameId = 0;
        site.Games[7] = [FakeSite.Item(71, awarded: 2)];
        _ = watcher.WatchAsync(7);
        Wait(() => play.Focus?.Id == 71);
        Assert.False(Shown("Timing")); // sem tempo típico, não inventa
        Everywhere("sem_tempo");
        Press("SkipButton");
        Assert.Equal((PlayState.Empty, "Você pulou todas as que faltam", "Trazer de volta"), (play.State, Part<TextBlock>("NothingTitle").Text, Part<Button>("NothingButton").Content));
        Everywhere("pulou_todas");
        Press("NothingButton");
        Assert.Equal((71, 0), (play.Focus?.Id, play.SkippedCount));
        site.Games[7][0]["DateEarnedHardcore"] = "2026-12-27 20:00:00";
        _ = watcher.RefreshAsync();
        Wait(() => Shown("Ring"));
        Assert.False(Shown("Moment")); // primeiro a conquista, depois o set
        Click();
        Assert.True(Shown("Moment") && !Shown("Ring"));
        Assert.Equal([Lang.T("masteryShout"), "Jogo de exemplo 7", "1 conquista · 5 pontos"], FindAll<TextBlock>(Part<MasteryScene>("MomentScene")).Select(t => t.Text));
        Everywhere("masterizado");
        Press("Moment");
        Assert.Equal((PlayState.Mastered, false, true, false), (play.State, Shown("Moment"), Shown("Rest"), ((UIElement)window.FindName("MasteryArea")).IsVisible));
        Everywhere("completo");

        // o site com problema aparece no lugar do tempo
        site.Status = System.Net.HttpStatusCode.ServiceUnavailable;
        _ = watcher.RefreshAsync();
        Wait(() => Shared<TextBlock>("Clock").Text == Lang.T("errServer"));
        Fits("erro do site");
        if (shots != null) Save(window, shots, "jogando_erro");
        site.Status = System.Net.HttpStatusCode.OK;
        _ = watcher.RefreshAsync();
        Wait(() => model.Status == "");

        // tela cheia: sem bordas, F11 e Esc entram e saem; o clique não tira o foco do jogo, menos na barra de título ou na lista
        Key(System.Windows.Input.Key.F11);
        Assert.Equal((true, WindowStyle.None, ResizeMode.NoResize), (window.IsFull, window.WindowStyle, window.ResizeMode));
        Key(System.Windows.Input.Key.Escape);
        Assert.Equal((false, WindowStyle.SingleBorderWindow, ResizeMode.CanResize), (window.IsFull, window.WindowStyle, window.ResizeMode));
        nint Clicked(int where) => SendMessage(new WindowInteropHelper(window).Handle, 0x0021, 0, (nint)where);
        const int Client = 1, NoActivate = 3;
        Assert.Equal((NoActivate, false), ((int)Clicked(Client), (int)Clicked(2) == NoActivate));
        Assert.True(activated.Count == 0, "ativada por: " + string.Join("\n", activated));
        o.KeepFocus = false;
        Assert.NotEqual(NoActivate, (int)Clicked(Client));
        o.KeepFocus = true;
        // a tela não apaga só enquanto a pessoa joga
        var asked = new List<uint>();
        ScreenGuard.Ask = flags => { asked.Add(flags); return 0; };
        Later += PlaySession.Quiet;
        Wait(() => asked.Count == 1);
        (site.LastGame, site.Seen) = (7, DateTime.UtcNow + Later);
        _ = watcher.RefreshAsync();
        Wait(() => asked.Count == 2);
        Assert.Equal([0x80000000, 0x80000002], asked);
        window.ShowPlay(false);
        Wait(() => asked.Count == 3);
        ScreenGuard.Ask = _ => 0;
        Assert.NotEqual(NoActivate, (int)Clicked(Client));

        // começou a jogar com a lista aberta: vai para Jogando, se a pessoa quiser
        void StopAndPlay()
        {
            Later += PlaySession.Quiet;
            Wait(() => !play.Session.IsPlaying);
            play.Tick(); // sem esperar a próxima batida da janela
            site.Seen = DateTime.UtcNow + Later;
            _ = watcher.RefreshAsync();
            Wait(() => play.Session.IsPlaying);
            play.Tick();
            Pause(30);
        }
        StopAndPlay();
        Assert.False(view.IsVisible); // desligado neste teste
        (o.AutoOpen, window.InUse) = (true, () => false);
        StopAndPlay();
        Assert.True(view.IsVisible);
        o.AutoOpen = false;

        // outro tema, com a tela aberta
        SendTheme(window, light: !Theme.IsLight);
        site.Times = times;
        _ = watcher.WatchAsync(6);
        Wait(() => play.State == PlayState.Focus);
        Everywhere("outro_tema", all: true);
        if (shots != null)
        {
            // as que mudam mais com o tema, e a imagem do README
            Bring(62);
            site.Seen = DateTime.UtcNow + Later;
            site.LastGame = 6;
            _ = watcher.RefreshAsync();
            Wait(() => play.Session.IsPlaying);
            (window.Width, window.Height) = (1600, 900);
            Pause(1500);
            Save(window, shots, "jogando");
            Later += PlaySession.Quiet;
            Wait(() => Shown("Over"));
            Pause(60);
            Save(window, shots, "jogando_parado_escuro");
            Press("Over");
        }
        SendTheme(window, light: !Theme.IsLight);
        window.ShowPlay(false);
        // quem está mexendo na lista não a perde da frente
        (site.LastGame, o.AutoOpen, window.InUse) = (6, true, () => true);
        StopAndPlay();
        Assert.False(view.IsVisible);
        o.AutoOpen = false;
        (site.LastGame, site.Seen, site.Art, Later) = (1, null, "", default);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
        Lang.Use(language);
    }

    static T? Parent<T>(DependencyObject e) where T : DependencyObject
    {
        for (var up = VisualTreeHelper.GetParent(e); up != null; up = VisualTreeHelper.GetParent(up)) if (up is T found) return found;
        return null;
    }

    /// <summary>O jogo 4: 40 conquistas, com nomes e descrições compridos.</summary>
    static void LongGame(FakeSite site) =>
        site.Games[4] = Enumerable.Range(1, 40).Select(i => FakeSite.Item(i, i % 3 == 0 ? "missable" : "progression",
            title: i % 2 == 0 ? $"Conquista de nome bem comprido, número {i}" : $"Conquista {i}",
            description: "Termine a fase sem perder nenhuma vida e sem usar itens de cura, na dificuldade mais alta", points: 10,
            hardcore: i % 5 == 0 ? "2026-01-01 10:00:00" : null)).ToList();

    /// <summary>De um jogo pequeno a um enorme, em qualquer janela: todos os ícones que cabem, sem encostar em nada.</summary>
    static void CheckScene(string folder, string? shots)
    {
        var images = new ImageCache(folder, shots == null ? new FakeSite() : null);
        LazyImage Image(string path) { var image = new LazyImage(images); image.SetPath(path); return image; }
        var room = new Border { Background = Brushes.Black };
        room.SetResourceReference(Border.BackgroundProperty, "Panel");
        var scene = new MasteryScene();
        room.Child = scene;
        var window = new Window { Content = room, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Left = -20000, Top = 0, ShowActivated = false, ShowInTaskbar = false, SizeToContent = SizeToContent.WidthAndHeight };
        window.Show();
        foreach (var count in new[] { 1, 8, 12, 40, 64, 130, 300 })
        {
            var feat = new PlayViewModel.Feat(count, count % 3 == 0 ? "The Legend of the Very Long Title: A Journey to the End of the World and Back Again" : "Aventura na torre", 400, Image("/Images/000001.png"), Enumerable.Range(0, count).Select(_ => Image("/Badge/00000.png")).ToList());
            foreach (var (w, h) in new[] { (1920, 890), (1860, 640), (2560, 1250), (1280, 530), (1080, 1700), (600, 800), (760, 400), (420, 230) })
            {
                (room.Width, room.Height) = (w, h);
                Pause(10);
                scene.Show(feat, $"{count} conquistas · 400 pontos");
                Pause(10);
                var (tiles, center) = scene.Drawn;
                var where = $"{count} ícones em {w}x{h}";
                Rect At(FrameworkElement e) => e.TransformToAncestor(scene).TransformBounds(new(e.RenderSize));
                var all = tiles.Select(At).ToList();
                Assert.True(all.Count == count || count >= 130 && w < 1000 && all.Count > 20, $"{where}: só {all.Count}");
                var bounds = new Rect(0, 0, w, h);
                var words = FindAll<TextBlock>(center).ToList();
                Assert.All(words, t => Assert.True(bounds.Contains(At(t)) && LayoutInformation.GetLayoutClip(t) == null && t.FontSize >= 12, $"{where}: \"{t.Text}\" em {At(t)}"));
                Assert.All(all, t => Assert.True(bounds.Contains(t) && words.All(o => !At(o).IntersectsWith(t)), $"{where}: ícone em {t}"));
                for (var i = 0; i < all.Count; i++) for (var j = i + 1; j < all.Count; j++) Assert.False(Rect.Inflate(all[i], -0.5, -0.5).IntersectsWith(all[j]), $"{where}: {i} encosta em {j}");
                if (shots == null) continue;
                Pause(count == 1 && w == 1920 ? 1500 : 20); // as imagens chegam uma vez, e ficam
                Save(window, shots, $"set_{count}_{w}x{h}");
                if ((count, w) != (64, 1920)) continue;
                foreach (var (name, color) in Palette.Build(Palette.Resolve("black", false), "")) room.Resources[name] = Theme.Brush(color);
                Pause(30);
                Save(window, shots, "set_escuro");
                Motion.Forced = true;
                scene.Show(feat, "64 conquistas · 400 pontos", enter: true);
                for (var i = 0; i < 6; i++) { Pause(480); Save(window, shots, $"set_chegando_{i}"); }
                Pause(900);
                Save(window, shots, "set_chegou");
                Motion.Forced = false;
                room.Resources.Clear();
            }
        }
        window.Close();
    }

    /// <summary>A última conquista que faltava abre a comemoração; ela some pelo X, sozinha ou ao trocar de jogo.</summary>
    static void CheckMastery(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, string? shots)
    {
        var banner = (MasteryBanner)window.FindName("MasteryArea");
        site.Games[5] = Enumerable.Range(1, 12).Select(i => FakeSite.Item(i, title: i == 7 ? "Fim da jornada" : $"Conquista {i}", points: 10, awarded: i == 7 ? 1 : 30 + i, awardedHardcore: 1,
            hardcore: i == 7 ? null : $"2026-12-{10 + i} 12:00:00")).ToList();
        _ = watcher.WatchAsync(5);
        Wait(() => model.Rows.Count == 1);
        Assert.False(banner.IsVisible || model.Mastered);
        void Finish()
        {
            site.Games[5][6]["DateEarnedHardcore"] = "2026-12-26 12:00:00";
            _ = watcher.RefreshAsync();
            Wait(() => banner.IsVisible);
        }
        Finish();
        Assert.True(model.Mastered);
        Pause(40);
        Assert.Equal("", model.Banner); // uma faixa só
        var summary = ((TextBlock)banner.FindName("Summary")).Text;
        Assert.Equal("12 conquistas em 15 dias. A mais rara foi Fim da jornada, com 1,0% de desbloqueio.", summary);
        // confete fora do texto e do botão
        var (words, confetti) = ((FrameworkElement)banner.FindName("Words"), (Canvas)banner.FindName("Confetti"));
        var edge = words.TranslatePoint(new(words.ActualWidth, 0), confetti).X;
        Assert.All(confetti.Children.OfType<FrameworkElement>(), p => Assert.True(Canvas.GetLeft(p) > edge && Canvas.GetLeft(p) < confetti.ActualWidth - 40));
        Pause(1700);
        if (shots != null)
        {
            Save(window, shots, "masterizado_pequena");
            (window.Width, window.Height) = (1360, 860);
            banner.Show(Mastery.From(watcher.Game)!);
            Pause(3200);
            Save(window, shots, "masterizado");
        }
        Lang.Use("en");
        Assert.StartsWith("12 achievements in 15 days.", ((TextBlock)banner.FindName("Summary")).Text);
        Lang.Use("pt");
        Find<Button>(banner, _ => true).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.False(banner.IsVisible);
        // trocar de jogo também fecha
        site.Games[5][6]["DateEarnedHardcore"] = null;
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 1);
        _ = watcher.WatchAsync(5);
        Wait(() => model.Rows.Count == 1);
        Finish();
        _ = watcher.WatchAsync(1);
        Assert.False(banner.IsVisible);
        Wait(() => model.Rows.Count > 1);
    }

    /// <summary>A barra do tamanho: as pontas, o meio, os passos de 5 e o número que volta para 100%.</summary>
    static void SlideAt(SizeSlider size, Func<int> kept, int least)
    {
        var bar = Find<Slider>(size, _ => true);
        foreach (var (at, value) in new[] { (-50.0, least), (bar.ActualWidth + 50, 200), (bar.ActualWidth / 2, (int)Math.Round((least + 200) / 10.0, MidpointRounding.AwayFromZero) * 5) })
        {
            size.PickAt(at);
            Pause(30);
            Assert.True(Math.Abs(kept() - value) <= 5 && kept() % 5 == 0 && size.Value == kept(), $"em {at:0}: {kept()}, e não {value}");
        }
        // o trecho escolhido, da ponta até o marcador, na cor de destaque
        var fill = Find<Border>(Find<RepeatButton>(bar, _ => true), _ => true);
        Assert.True(fill.IsVisible && fill.ActualHeight > 4 && Math.Abs(fill.ActualWidth / bar.ActualWidth - 0.5) < 0.06, $"trecho de {fill.RenderSize} numa barra de {bar.RenderSize}, opacidade {((UIElement)fill.TemplatedParent).Opacity}, cor {fill.Background}");
        var back = Find<Button>(size, _ => true);
        Assert.Equal((kept() + "%", true), ((string)back.Content, back.IsEnabled));
        back.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pause(30);
        Assert.Equal((100, "100%", false, ""), (kept(), (string)back.Content, back.IsEnabled, size.Note));
    }

    static void Drag(GridSplitter splitter, double pixels)
    {
        splitter.RaiseEvent(new DragStartedEventArgs(0, 0));
        splitter.RaiseEvent(new DragDeltaEventArgs(pixels, 0));
        splitter.RaiseEvent(new DragCompletedEventArgs(pixels, 0, false));
        Pause(40);
    }

    static void DoubleClick(GridSplitter splitter)
    {
        splitter.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
        Pause(40);
    }

    /// <summary>A barra do alto e o rodapé: cada parte dentro da janela, nenhuma sobre outra, e nenhum nome escondido no ícone sem a dica.</summary>
    static void CheckHeader(MainWindow window, string where)
    {
        var root = (FrameworkElement)window.Content;
        var parts = new[] { "ChooseButton", "RefreshButton", "Screens", "SettingsButton", "GameIconBox", "GameWords", "ProgressArea", "UserArea", "CountdownText", "Clock", "Options", "OptionsButton", "FullButton" }.Select(n => (Name: n, E: (FrameworkElement)window.FindName(n)))
            .Select(p => (p.Name, p.E, Area: p.E.TransformToAncestor(root).TransformBounds(new Rect(p.E.RenderSize)))).ToList();
        foreach (var (name, e, area) in parts)
        {
            Assert.True(e.IsVisible && area.Left >= -0.5 && area.Right <= root.ActualWidth + 0.5 && area.Bottom <= root.ActualHeight + 0.5 && (area.Width > 20 || name == "Clock"), $"{where}: {name} fora da barra, em {area}");
            foreach (var other in parts.Where(o => o.Name != name)) Assert.False(Rect.Inflate(area, -0.6, -0.6).IntersectsWith(other.Area), $"{where}: {name} sobre {other.Name}");
        }
        foreach (var (button, text) in new[] { ("ChooseButton", "ChooseText"), ("RefreshButton", "RefreshLabel"), ("SettingsButton", "SettingsText"), ("OptionsButton", "OptionsText"), ("FullButton", "FullText") })
            Assert.True(((UIElement)window.FindName(text)).IsVisible || ((FrameworkElement)window.FindName(button)).ToolTip is string { Length: > 3 }, $"{where}: {button} sem nome");
        foreach (var text in new[] { "Header", "Footer" }.SelectMany(n => FindAll<TextBlock>((DependencyObject)window.FindName(n))).Where(t => t.IsVisible && t.TextTrimming == TextTrimming.None))
            Assert.True(LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado na barra");
        // o tempo de jogo cabe inteiro; só um aviso de erro pode terminar em "…", e aí a dica o traz completo
        var clock = (TextBlock)window.FindName("Clock");
        var needed = new TextBlock { Text = clock.Text, FontFamily = clock.FontFamily, FontSize = clock.FontSize, FontWeight = clock.FontWeight };
        needed.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(needed.DesiredSize.Width <= clock.ActualWidth + 0.6 || clock.ToolTip is string, $"{where}: \"{clock.Text}\" sem lugar no rodapé");
    }

    static void CheckFits(MainWindow window, string? panel, string where)
    {
        CheckHeader(window, where);
        var root = (FrameworkElement)window.Content;
        FrameworkElement Get(string name) => (FrameworkElement)window.FindName(name);
        Rect Area(FrameworkElement e, Visual? to = null) => e.TransformToAncestor(to ?? root).TransformBounds(new Rect(e.RenderSize));
        var names = new List<string> { "MissableArea", "RowsArea", "Tabs", "FilterArea", "PinnedScroll" };
        if (panel != null) names.Add(panel);
        var screen = new Rect(root.RenderSize);
        screen.Inflate(0.5, 0.5);
        foreach (var name in names)
            Assert.True(screen.Contains(Area(Get(name))), $"{where}: {name} fora da janela {Area(Get(name))} de {screen}");
        void Apart(string left, string right) =>
            Assert.True(Area(Get(left)).Right <= Area(Get(right)).Left + 0.5, $"{where}: {left} por cima de {right}");
        Apart("MissableArea", "RowsArea");
        if (panel != null) Apart("RowsArea", panel);
        Assert.True(!Area(Get("Tabs")).IntersectsWith(Area(Get("FilterArea"))) || Area(Get("Tabs")).Right <= Area(Get("FilterArea")).Left + 0.5
            || Area(Get("Tabs")).Bottom <= Area(Get("FilterArea")).Top + 0.5, $"{where}: abas sobre o filtro");
        Assert.True(Get("FilterArea").ActualWidth >= 120, $"{where}: filtro com {Get("FilterArea").ActualWidth}");
        Assert.True(Area(Get("Tabs")).Right <= Area(Get("RowsArea")).Right, $"{where}: abas cortadas");
        // Listas: o primeiro cartão inteiro visível. Com a divisória no extremo ou um painel aberto em 720p,
        // o texto quebra em mais linhas; aí basta aparecer a maior parte dele (o resto rola).
        var tight = where.Contains("arrastado") || where.Contains("mínima") || panel != null && window.ActualHeight < 780;
        foreach (var name in new[] { "MissableList", "RowsList" })
        {
            var list = Area(Get(name));
            var card = Find<AchievementCard>(Get(name), _ => true);
            var area = Area(card);
            Assert.True(area.Right <= list.Right + 0.5, $"{where}: cartão mais largo que {name} ({area.Left:0}-{area.Right:0} em {list.Left:0}-{list.Right:0}; pede {card.DesiredSize.Width:0}; "
                + string.Join(" ", FindAll<AchievementCard>(Get(name)).Select(c => $"{((AchievementItem)c.DataContext).Id}:{c.DesiredSize.Width:0}/{c.ActualWidth:0}")) + ")");
            var visible = (Math.Min(area.Bottom, list.Bottom) - area.Top) / area.Height;
            Assert.True(visible >= (tight ? 0.7 : 0.995), $"{where}: só {visible:P0} do cartão visível em {name} (lista {list.Height:0}, cartão {area.Width:0}x{area.Height:0})");
            // texto com largura legível
            var text = Find<TextBlock>(card, t => t.Text == ((AchievementItem)card.DataContext).Description);
            Assert.True(text.ActualWidth >= 125, $"{where}: descrição com {text.ActualWidth:0} de largura em {name}");
        }
    }

    static void Escape(Window window)
    {
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        Pause(100);
    }

    /// <summary>
    /// Minimizar para a bandeja: com a opção desligada, nada muda; ligada, o ícone aparece e a janela some, volta como estava, avisa a conquista e não
    /// consulta o que ninguém está vendo. Com ícone e janela de mentira: os de verdade apareceriam para a pessoa.
    /// </summary>
    static void CheckTray(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings)
    {
        var (tray, native) = (Tray, new List<bool>());
        window.ShowNative = native.Add;
        void Minimize() { window.WindowState = WindowState.Minimized; Pause(60); }
        window.ShowPlay(false);
        Minimize();
        Assert.True(!window.InTray && tray.Log.Count == 0 && native.Count == 0); // desligada: fica na barra de tarefas
        window.WindowState = WindowState.Normal;
        settings.Data.ToTray = true;

        // o Windows recusou o ícone: a janela não some
        tray.Broken = true;
        Minimize();
        Assert.True(!window.InTray && native.Count == 0);
        window.WindowState = WindowState.Normal;
        tray.Broken = false;

        // com o Mural aberto, ele para de consultar, e volta ao abrir
        ((RadioButton)window.FindName("TabFeed")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(window.Feed.IsOpen);
        Minimize();
        Assert.Equal((true, false, "mostra CasualNoMore", "False"), (window.InTray, window.Feed.IsOpen, string.Join("|", tray.Log), string.Join("|", native)));
        var asked = site.Calls.Count;
        // uma conquista: em vez de piscar na barra de tarefas, um aviso
        site.Games[1][3]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        _ = watcher.RefreshAsync();
        Wait(() => tray.Log.Count == 2);
        Assert.Equal("Conquista desbloqueada: Colecionador", tray.Log[1]);
        tray.Click();
        Pause(60);
        Assert.Equal((false, true, WindowState.Normal, "tira", "False|True"), (window.InTray, window.Feed.IsOpen, window.WindowState, tray.Log[^1], string.Join("|", native)));

        // sem a janela, a aba que se abre sozinha não volta a consultar o Mural nem mostra a janela
        Minimize();
        window.ShowPlay(true);
        Assert.True(window.InTray && !window.Feed.IsOpen);
        tray.Click();
        Pause(60);
        window.ShowPlay(false);

        // Sair fica para o fim de Run
        settings.Data.ToTray = false;
        site.Games[1][3]["DateEarnedHardcore"] = null;
        _ = watcher.RefreshAsync();
        Wait(() => model.Locked.Any(i => i.Title == "Colecionador"));
    }

    static void CheckSettings(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string folder, string? shots)
    {
        Settings Saved() => new(folder);
        var options = Show(new SettingsWindow(settings, new(settings, new FakePlayer())));
        T Find<T>(string name) => (T)options.FindName(name);
        Pause(150);
        if (shots != null) Save(options, shots, "settings");

        // tempo de atualização: vale na hora, sem botão de salvar
        Assert.Equal([1, 2, 3, 5, 10, 15, 20, 30], Find<ComboBox>("UnlockBox").Items.Cast<Interval>().Select(i => i.Seconds));
        Assert.Equal(new Interval(5), Find<ComboBox>("UnlockBox").SelectedItem);
        Find<ComboBox>("UnlockBox").SelectedItem = new Interval(2);
        Assert.Equal(2, Saved().Data.UnlockSeconds);
        Assert.Equal("2 segundos", new Interval(settings.Data.UnlockSeconds).ToString());
        // o novo tempo já vale em Jogando; na Lista, os desbloqueios só vêm com a lista completa
        var asked = site.Calls.Count(c => c == "GetUserRecentAchievements");
        Pause(2500);
        Assert.Equal(asked, site.Calls.Count(c => c == "GetUserRecentAchievements"));
        window.ShowPlay(true);
        Wait(() => model.Countdown is "Próxima atualização em 2 s" or "Próxima atualização em 1 s");
        Wait(() => site.Calls.Count(c => c == "GetUserRecentAchievements") > asked);
        window.ShowPlay(false);
        Pause(300);
        Assert.Matches(@"^Próxima atualização em \d+ (s|min)$", model.Countdown);
        // o que está ao lado da contagem não anda, seja qual for o tempo
        var count = (TextBlock)window.FindName("CountdownText");
        foreach (var text in new[] { Lang.T("nextIn", 99), Lang.T("nextInMinutes", 30), "Next update in 30 min" })
        {
            var words = new TextBlock { Text = text, FontFamily = count.FontFamily, FontSize = count.FontSize, FontWeight = count.FontWeight };
            words.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(words.DesiredSize.Width <= count.MinWidth, $"\"{text}\" pede {words.DesiredSize.Width:0}, e o lugar é de {count.MinWidth}");
        }

        // a opção da bandeja vem desligada e vale na hora
        var toTray = Find<CheckBox>("TraySwitch");
        Assert.True(toTray.IsVisible && toTray.IsChecked == false && !Saved().Data.ToTray);
        toTray.IsChecked = true;
        toTray.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.True(Saved().Data.ToTray);
        toTray.IsChecked = false;
        toTray.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.False(Saved().Data.ToTray);

        // idioma: textos das telas, dos cartões, dos horários e das listas
        Find<LanguageSelector>("Languages").En.IsChecked = true;
        Assert.Equal("en", Saved().Data.Language);
        Assert.Equal("Settings", options.Title);
        Assert.StartsWith("Next update in ", model.Countdown);
        Assert.Equal("", model.Status);
        Assert.Equal("Locked", model.Rows[0].Status);
        Assert.Contains("achievements", model.DoneText);
        Assert.Equal("2 seconds", Find<ComboBox>("UnlockBox").SelectedItem!.ToString());

        // cores: fundo fixo ignora o Windows; a barra escolhe o tom; a branca fica fora dela
        var skin = settings.Data.Skin;
        options.Pick(background: "forest", skin: Skin.App);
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

        // o tema do site: troca na hora, tem os fundos dele, e o que foi escolhido no do app continua guardado
        void Choose(string name) { Find<RadioButton>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(60); }
        options.Pick("210", "forest");
        Choose("SkinSite");
        Assert.Equal((Skin.Site, true, true, false), (settings.Data.Skin, Skin.Now.IsSite, Find<UIElement>("SiteColors").IsVisible, Find<UIElement>("AppColors").IsVisible));
        foreach (var (light, color) in new[] { (false, "#FF1A1A1A"), (true, "#FFF8F8F8") })
        {
            SendTheme(window, light);
            Assert.Equal((color, color, light), (window.Background.ToString(), options.Background.ToString(), Theme.IsLight));
        }
        foreach (var (back, color) in new[] { ("dark", "#FF1A1A1A"), ("light", "#FFF8F8F8"), ("black", "#FF0A0A0A") })
        {
            var tile = FindAll<RadioButton>(Find<ItemsControl>("SiteTiles")).First(t => ((SettingsWindow.Tile)t.DataContext).Id == back);
            tile.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(40);
            Assert.Equal((back, color, true), (settings.Data.SiteBackground, window.Background.ToString(), ((SettingsWindow.Tile)tile.DataContext).Selected));
            foreach (var language in new[] { "pt", "en" }) { Lang.Use(language); Fits(); if (shots != null) Save(options, shots, $"settings_site_{back}_{language}"); }
        }
        Assert.Equal(("210", "forest"), (settings.Data.Accent, settings.Data.Background));
        Choose("SkinApp");
        Assert.Equal((false, "#FF0A1411", true, false), (Skin.Now.IsSite, window.Background.ToString(), Find<UIElement>("AppColors").IsVisible, Find<UIElement>("SiteColors").IsVisible));
        options.Pick("white", "windows", skin, "windows");
        SendTheme(window, true);

        Lang.Use("pt");
        settings.Data.Username = "jogador"; // nestes testes, a janela abre sem passar pela entrada
        foreach (var language in new[] { "en", "pt" })
        {
            Lang.Use(language);
            Fits();
            string Seen(string name) => string.Concat(FindAll<TextBlock>(Find<ComboBox>(name)).Where(t => t.IsVisible && t.Text.Length > 1).Select(t => t.Text)); // sem a seta, que é uma letra de uma fonte de ícones
            Assert.Equal((Lang.T("seconds", 2), Lang.T("minute"), Lang.T("minutes", 5)), (Seen("UnlockBox"), Seen("ProfileBox"), Seen("FullBox"))); // o que se lê, e não só o que está escolhido
        }
        void Fits()
        {
            Pause(60);
            Assert.True(options.ActualHeight <= 680, $"Configurações com {options.ActualHeight} de altura não cabe em 720p");
            Assert.All(FindAll<TextBlock>(options).Where(t => t.IsVisible), t => Assert.True(LayoutInformation.GetLayoutClip(t) == null, t.Text + " cortado"));
        }

        // limpar o app: o primeiro clique só pergunta, no lugar dos outros botões, e Cancelar ou Esc desistem
        void Hit(string name) { Find<Button>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(40); }
        (bool, bool) Rows() => (Find<UIElement>("Actions").IsVisible, Find<UIElement>("Sure").IsVisible);
        foreach (var language in new[] { "en", "pt" })
        {
            Lang.Use(language);
            Hit("ResetButton");
            Assert.Equal((false, true), Rows());
            Fits();
            if (shots != null) Save(options, shots, "limpar_" + language);
            Hit("ResetCancel");
            Assert.Equal((true, false), Rows());
        }
        Hit("ResetButton");
        options.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(options)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Assert.True(options.IsVisible && !options.ResetRequested && Rows() == (true, false));
        Assert.True(File.Exists(Path.Combine(folder, "desktop.json"))); // até aqui, nada foi apagado
        Hit("ResetButton");
        Hit("ResetNow");
        Assert.True(options.ResetRequested && !options.IsVisible && !options.LogoutRequested); // quem apaga é o App, depois de fechar tudo
        Assert.Equal(("white", "windows"), (Saved().Data.Accent, Saved().Data.Background));
    }

    /// <summary>
    /// Troca para o tema do site com a tela aberta, em cada versão dele, e volta. Nenhum texto é cortado, e no fim tudo está no lugar de antes.
    /// </summary>
    static void Skins(Window window, Settings settings, string? shots, string name)
    {
        if (Skin.Now.IsSite) return; // já está tudo rodando nele
        Wait(() => FindAll<RefreshButton>(window).All(b => !b.IsBusy));
        Pause(150); // um aviso pode estar acabando de entrar
        // os que podem terminar em "…" e os que rolam para fora da vista ficam de fora
        List<TextBlock> Words() => FindAll<TextBlock>(window).Where(t => t.IsVisible && t.ActualWidth > 0 && t.TextTrimming == TextTrimming.None).ToList();
        // só o que está à vista: fora dela, a lista pode ter montado uma linha a mais ou a menos
        bool Seen(TextBlock t)
        {
            for (DependencyObject at = t; (at = VisualTreeHelper.GetParent(at)) != null;)
                if (at is ScrollViewer s) return new Rect(s.RenderSize).Contains(new Rect(t.TranslatePoint(default, s), t.RenderSize));
            return true;
        }
        string Places() => string.Join("\n", Words().Where(t => t.Name is not ("CountdownText" or "Clock") && t.TemplatedParent is not ButtonBase { TemplatedParent: ScrollBar } && Seen(t)).Select(t => $"{t.Text} {t.TranslatePoint(default, window):0} {t.FontSize} {t.Foreground}"));
        var before = Places();
        foreach (var back in Palette.SiteBackgrounds)
        {
            (settings.Data.Skin, settings.Data.SiteBackground) = (Skin.Site, back.Id);
            Theme.Sync();
            Pause(120);
            Assert.Equal((Theme.Color(back.Bg), back.Light), (((SolidColorBrush)window.Background).Color, Theme.IsLight));
            Assert.All(Words(), t => Assert.True(LayoutInformation.GetLayoutClip(t) == null, $"{name}, {back.Id}: \"{t.Text}\" cortado"));
            Assert.All(Words(), t => Assert.True(t.FontFamily.FamilyMaps.Count > 0 || t.FontFamily.Source.Contains("Icons") || t.FontFamily.Source.Contains("MDL2"), $"{name}: \"{t.Text}\" em {t.FontFamily}"));
            if (shots != null) Save(window, shots, $"site_{name}_{back.Id}");
        }
        (settings.Data.Skin, settings.Data.SiteBackground) = (Skin.App, Palette.DefaultBackground);
        Theme.Sync();
        Pause(120);
        Assert.Equal(before, Places());
    }

    /// <summary>As dicas abrem fora do que a tela amplia: a comum, a das conquistas e a do "?" têm que seguir o tamanho dela. Só desenhadas, sem abrir.</summary>
    static void TipsGrow(FrameworkElement page, double scale, string where)
    {
        void Same(Transform grow, string what) => Assert.True(Math.Abs(grow.Value.M11 - scale) < 0.012 && grow.Value.M11 == grow.Value.M22, $"{where}: {what} em {grow.Value.M11:P0}, e a tela em {scale:P0}");
        var at = FindAll<TextBlock>(page).First(t => t.IsVisible);
        var tip = new ToolTip { Content = "texto de uma dica", PlacementTarget = at };
        tip.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Same(tip.LayoutTransform, "a dica comum");
        var plain = new ToolTip { Content = "texto de uma dica" };
        plain.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(Math.Abs(tip.DesiredSize.Width / plain.DesiredSize.Width - scale) < 0.03, $"{where}: dica de {tip.DesiredSize.Width:0}, e em 100% ela tem {plain.DesiredSize.Width:0}");
        foreach (var owner in FindAll<FrameworkElement>(page).Where(e => e.ToolTip is ToolTip).Take(3))
        {
            // aberta de verdade, como com o mouse, mas invisível: a mesma dica já abriu em outro tamanho
            var own = (ToolTip)owner.ToolTip;
            (own.Opacity, own.IsHitTestVisible, own.PlacementTarget) = (0, false, owner);
            own.IsOpen = true;
            Pause(20);
            Same(own.LayoutTransform, "a dica da conquista");
            own.IsOpen = false;
        }
        foreach (var help in FindAll<HelpTip>(page).Where(h => h.IsVisible)) Same(help.Bubble().LayoutTransform, "a do ?");
    }

    /// <summary>O título de uma conquista: no tema do site, os pontos vêm junto dele.</summary>
    static string Plain(string text) => Skin.Now.IsSite ? System.Text.RegularExpressions.Regex.Replace(text, @" \(\d+\)$", "") : text;

    static void SendTheme(Window window, bool light)
    {
        Theme.WindowsIsLight = () => light;
        SendMessage(new WindowInteropHelper(window).Handle, 0x001A, 0, "ImmersiveColorSet");
        Pause(500);
    }

    static T Find<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject => FindAll<T>(root).First(match);

    static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        IEnumerable<DependencyObject> All(DependencyObject node) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(node))
            .Select(i => VisualTreeHelper.GetChild(node, i)).SelectMany(c => All(c).Prepend(c));
        return All(root).OfType<T>();
    }

    static void Click(UIElement target, RoutedEvent routed) =>
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });

    static T Show<T>(T window) where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        (window.Left, window.Top, window.ShowActivated, window.ShowInTaskbar) = (-6000, -6000, false, false);
        // O WPF limita a janela ao tamanho do monitor, e o do GitHub é menor que as telas testadas: libera até 5000.
        // O aviso continua (handled fica falso) para o WPF também guardar o limite novo.
        window.SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!.AddHook(
                (nint h, int message, nint w, nint l, ref bool handled) =>
                {
                    if (message != 0x0024) return 0;
                    Marshal.WriteInt32(l, 32, 5000);
                    Marshal.WriteInt32(l, 36, 5000);
                    return 0;
                });
            SetMaxSize(window, 5000, 5000);
        };
        window.Show();
        return window;
    }

    /// <summary>Informa ao WPF o maior tamanho permitido para a janela (WM_GETMINMAXINFO).</summary>
    static void SetMaxSize(Window window, int width, int height)
    {
        var info = Marshal.AllocHGlobal(40);
        try
        {
            for (var i = 0; i < 40; i += 4) Marshal.WriteInt32(info, i, 0);
            Marshal.WriteInt32(info, 32, width);
            Marshal.WriteInt32(info, 36, height);
            SendMessage(new WindowInteropHelper(window).Handle, 0x0024, 0, info);
        }
        finally { Marshal.FreeHGlobal(info); }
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
            // a área exata: sem ela, algo que passe da margem desloca a imagem toda
            dc.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, Viewbox = new(client.RenderSize), ViewboxUnits = BrushMappingMode.Absolute },
                null, new Rect(offset, client.RenderSize));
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

    /// <summary>Brilho predominante de uma linha: um ponto só poderia cair em cima de uma letra.</summary>
    static int Brightness(BitmapSource image, int y)
    {
        var margin = 20;
        var width = image.PixelWidth - 2 * margin;
        var pixels = new byte[width * 4];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(margin, y, width, 1), pixels, width * 4, 0);
        return pixels.Chunk(4).Select(p => (p[0] + p[1] + p[2]) / 3).Order().ElementAt(width / 2);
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
            var value = Brightness(image, y);
            Assert.True(light ? value > 200 : value < 60, $"claro={light} y={y} brilho={value}");
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct Area { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)] static extern nint SendMessage(nint h, int m, nint w, string l);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern nint SendMessage(nint h, int m, nint w, nint l);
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
