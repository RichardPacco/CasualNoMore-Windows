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
        Assert.True(thread.Join(TimeSpan.FromSeconds(300)), "A interface travou.");
        if (error != null) throw new Exception(error.ToString());
    }

    static void Run()
    {
        HelpTip.Invisible = true;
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
        settings.Data.Play.Open = settings.Data.Play.AutoOpen = false; // começa pela lista
        ScreenGuard.Ask = _ => 0; // nem mexe na energia do computador
        Lang.Use("pt");
        Theme.Use(settings.Data);
        var images = new ImageCache(Path.Combine(folder.Path, "img"), shots == null ? site : null);
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, site), settings.Data);
        var window = Show(new MainWindow(watcher, settings, images, () => DateTime.UtcNow + Later) { Maximize = () => { } }); // maximizar a traria para a tela da pessoa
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
            CheckProfile(window, model, watcher, site, settings, shots);
        }
        if (string.IsNullOrEmpty(group) || group == "jogando") CheckPlay(window, model, watcher, site, settings, shots);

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
        window.Close();

        // limpar o app: volta tudo ao de fábrica, sem a conta, as imagens nem as cores escolhidas
        (settings.Data.Background, settings.Data.Language, settings.Data.Play.TextSize) = ("forest", Lang.OfWindows == "pt" ? "en" : "pt", "s");
        settings.Save();
        Lang.Use(settings.Data.Language);
        Theme.Use(settings.Data);
        var pictures = Path.Combine(folder.Path, "desktop_images");
        Directory.CreateDirectory(pictures);
        File.WriteAllText(Path.Combine(pictures, "Badge_1.png"), "x");
        var (fresh, _, clean) = Result(App.StartOverAsync(settings, images));
        Assert.True(clean && !Directory.Exists(pictures) && !File.Exists(Path.Combine(folder.Path, "desktop.json")));
        Assert.Equal((null, "", Palette.DefaultBackground, "l", Lang.OfWindows), (fresh.Key, fresh.Data.Username, fresh.Data.Background, fresh.Data.Play.TextSize, Lang.Current));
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
            var options = Show(new SettingsWindow(settings));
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
        Assert.Equal(4, all["pt"].Distinct().Count()); // nenhuma ficou fora do alcance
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
        SendTheme(window, light: !Theme.IsLight);
        Assert.All(FindAll<HelpTip>(view), t => Assert.False(string.IsNullOrEmpty(t.Text)));
        site.Rank = 4210;
        window.ShowProfile(false);
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count > 0);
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
        void Everywhere(string name, double least = 0, bool all = false)
        {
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
        Assert.Equal(("Resgate silencioso", "Próxima", "Costuma sair com 6 h 40 de jogo. Você está com 6 h 12."), (Part<TextBlock>("FocusTitle").Text, Part<TextBlock>("FocusLabel").Text, new TextRange(Part<TextBlock>("TimingText").ContentStart, Part<TextBlock>("TimingText").ContentEnd).Text));
        Assert.Equal(("6 h 12 de jogo", false), (Shared<TextBlock>("Clock").Text, Shown("Bottom"))); // o progresso já está na barra
        if (shots != null) Save(window, shots, "jogando_agora");
        var rows = Part<ItemsControl>("Queue").Items.Cast<PlayViewModel.Row>().ToList();
        Assert.Equal((63, "por volta de 6 h 55"), (rows[0].Item.Id, rows[0].Note));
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
        Assert.Equal(("Colecionador de mapas", "Próxima", "Puladas: 1", true), (Part<TextBlock>("FocusTitle").Text, Part<TextBlock>("FocusLabel").Text, Part<TextBlock>("SkippedText").Text, Shown("SkippedButton")));
        Press("SkipButton");
        Assert.Equal(("Guardião da torre", 2), (Part<TextBlock>("FocusTitle").Text, play.SkippedCount));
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
        Assert.Equal(("Colecionador de mapas", 1), (Part<TextBlock>("FocusTitle").Text, play.SkippedCount));
        Press("SkippedButton");
        Assert.Equal(("Resgate silencioso", 0, false), (Part<TextBlock>("FocusTitle").Text, play.SkippedCount, Shown("SkippedButton")));

        // os textos mais compridos, em cada tamanho
        Bring(67);
        Assert.Equal("Tentando agora", Part<TextBlock>("FocusLabel").Text);
        Wait(() => play.Comments != null);
        Assert.True(Part<ItemsControl>("Comments").Items.Cast<PlayView.Line>().Single().MaxHeight is > 34 and < 2000); // um só, cortado com "…" onde a área acaba
        foreach (var size in PlayOptions.Sizes.Keys)
        {
            o.TextSize = size;
            play.Save();
            window.Width = 1900; // muda a janela, para valer o tamanho novo
            Pause(20);
            Everywhere(size == "l" ? "comprido" : "comprido_" + size, all: size == "l");
        }
        o.TextSize = "l";

        // com o mesmo tamanho, uma janela maior mostra mais da fila, com a mesma letra; em tela cheia não aparecem menos que em pé e menor
        site.Games[8] = Enumerable.Range(801, 60).Select(i => Item(i, i % 7 == 0 ? Long : $"Conquista número {i}", "Vença a fase", i % 5 == 0 ? "missable" : "progression")).ToList();
        site.Times = [.. site.Times, .. Enumerable.Range(801, 60).Select(i => (i, 400 * 60 + (i - 800) * 600, 90))];
        model.FollowCurrent = false;
        _ = watcher.WatchAsync(8);
        Wait(() => play.State == PlayState.Focus && play.Waiting.Count == 60);
        (int Rows, double Letter) At(int w, int h, string size)
        {
            o.TextSize = size;
            (window.Width, window.Height) = (w - 7, h); // passa por outra largura, para valer o tamanho novo
            Pause(20);
            window.Width = w;
            Pause(40);
            Fits($"fila {size} {w}x{h}", least: 9.5);
            if (shots != null) Save(window, shots, $"jogando_fila_{size}_{w}x{h}");
            return (Part<ItemsControl>("Queue").Items.Count, Part<ScaleTransform>("Zoom").ScaleX);
        }
        foreach (var (size, scale) in PlayOptions.Sizes)
        {
            var (medium, full, huge, tall) = (At(1500, 900, size), At(1920, 1080, size), At(2560, 1440, size), At(900, 1500, size));
            Assert.True((medium.Rows < full.Rows || size == "xxl" && medium.Rows == full.Rows) && full.Rows < huge.Rows, // no XG, a letra ainda está limitada pela janela
                $"{size}: {medium.Rows}, {full.Rows}, {huge.Rows} na fila");
            Assert.True(full.Rows >= tall.Rows || size is "xl" or "xxl", $"{size}: {full.Rows} em tela cheia e {tall.Rows} em pé");
            if (size != "xxl") Assert.Equal((scale, scale), (Math.Round(full.Letter, 3), Math.Round(huge.Letter, 3)));
        }
        Assert.True(At(1920, 1080, "s").Rows > At(1920, 1080, "m").Rows && At(1920, 1080, "m").Rows > At(1920, 1080, "l").Rows);
        var beside = At(1920, 1080, "l").Rows;
        o.Focus = o.Comments = false; // só a fila: usa a largura toda
        Assert.True(At(1920, 1079, "l").Rows > beside);
        o.Focus = o.Comments = true;
        model.FollowCurrent = true;
        _ = watcher.WatchAsync(6);
        Wait(() => play.State == PlayState.Focus && play.Waiting.Count == 7);
        (window.Width, window.Height) = (1920, 1080);
        Loose();

        // a perdível por perto, quando a pessoa está jogando
        Bring(63);
        site.Seen = DateTime.UtcNow + Later;
        _ = watcher.RefreshAsync();
        Wait(() => Shown("WarnBar"));
        Pause(40);
        Assert.Equal(("Resgate silencioso", "Outras perdíveis", true), (Part<TextBlock>("FocusTitle").Text, Part<TextBlock>("QueueTitle").Text, Shown("SessionArea")));
        Assert.StartsWith("Ela costuma sair daqui a uns 2", Part<TextBlock>("WarnText").Text);
        Everywhere("perdivel", all: true);
        Later += TimeSpan.FromMinutes(1); // o que se pulou antes já não se desfaz
        Press("WarnSkip");
        Assert.Equal((false, "Colecionador de mapas", 1, true), (Shown("WarnBar"), Part<TextBlock>("FocusTitle").Text, play.SkippedCount, Shown("UndoButton")));
        Fits("desfazer");
        if (shots != null) Save(window, shots, "jogando_desfazer");
        Press("UndoButton");
        Assert.Equal((0, false), (play.SkippedCount, Shown("UndoButton")));

        // ganhou: ocupa a tela, um clique fecha, e a sessão conta. Várias vêm uma de cada vez
        void Win(params int[] indexes)
        {
            foreach (var i in indexes) site.Games[6][i]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            _ = watcher.RefreshAsync();
            Wait(() => Shown("Moment"));
            Pause(30);
        }
        Win(2);
        Assert.Equal(("Colecionador de mapas", "+10 pontos", "", "Resgate silencioso", "2"), (Part<TextBlock>("MomentTitle").Text, Part<TextBlock>("MomentPoints").Text, Part<TextBlock>("MomentTurn").Text, Part<TextBlock>("NextTitle").Text, Part<TextBlock>("MomentDone").Text));
        Everywhere("momento", all: true);
        Press("Moment");
        Assert.Equal((false, "1", "+10"), (Shown("Moment"), Part<TextBlock>("SessionCount").Text, Part<TextBlock>("SessionPoints").Text));
        Win(3, 6);
        Assert.Equal(("Guardião da torre", "1 de 2"), (Part<TextBlock>("MomentTitle").Text, Part<TextBlock>("MomentTurn").Text));
        Press("Moment");
        Assert.Equal(Long, Part<TextBlock>("MomentTitle").Text);
        Everywhere("momento_comprido");
        Press("Moment");
        Assert.False(Shown("Moment"));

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
        Flip("latest");
        Assert.Equal((true, 3), (Shown("LatestArea"), Part<ItemsControl>("Latest").Items.Count));
        Flip("upcoming"); Flip("session");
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
        foreach (var size in PlayOptions.Sizes.Keys.Reverse())
        {
            Pick("Size_" + size);
            var now = Area(Part<FrameworkElement>("DrawerPanel"));
            Assert.True(Kept().TextSize == size && Math.Abs(now.Left - panel.Left) < 1 && Math.Abs(now.Width - panel.Width) < 1, $"{size}: {now} era {panel}");
        }
        Pick("Size_l");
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
        Wait(() => Shown("Moment"));
        Press("Moment");
        Assert.Equal((Lang.T("masteryAll"), true), (Part<TextBlock>("MomentTitle").Text, Shown("MomentCrown")));
        Everywhere("masterizado");
        Press("Moment");
        Assert.Equal((PlayState.Mastered, true, false), (play.State, Shown("NothingCrown"), ((UIElement)window.FindName("MasteryArea")).IsVisible));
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

    static void CheckSettings(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, Settings settings, string folder, string? shots)
    {
        Settings Saved() => new(folder);
        var options = Show(new SettingsWindow(settings));
        T Find<T>(string name) => (T)options.FindName(name);
        Pause(150);
        if (shots != null) Save(options, shots, "settings");

        // tempo de atualização: vale na hora, sem botão de salvar
        Assert.Equal([1, 2, 3, 5, 10, 15, 20, 30], Find<ComboBox>("UnlockBox").Items.Cast<Interval>().Select(i => i.Seconds));
        Assert.Equal(new Interval(5), Find<ComboBox>("UnlockBox").SelectedItem);
        Find<ComboBox>("UnlockBox").SelectedItem = new Interval(2);
        Assert.Equal(2, Saved().Data.UnlockSeconds);
        Assert.Equal("2 segundos", new Interval(settings.Data.UnlockSeconds).ToString());
        Wait(() => model.Countdown is "Próxima atualização em 2 s" or "Próxima atualização em 1 s"); // o novo tempo já vale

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
