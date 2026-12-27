using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        Assert.True(thread.Join(TimeSpan.FromSeconds(180)), "A interface travou.");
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
        settings.Data.Stream.Port = StreamServerTests.FreePort();
        Lang.Use("pt");
        Theme.Use(settings.Data);
        var images = new ImageCache(Path.Combine(folder.Path, "img"), shots == null ? site : null);
        var watcher = new Watcher(new ApiClient("jogador", FakeSite.Key, site), settings.Data);
        var window = Show(new MainWindow(watcher, settings, images));
        (window.Width, window.Height) = (1360, 860); // o tamanho inicial depende do monitor; o do GitHub é menor
        var model = (MainViewModel)window.DataContext;
        Wait(() => model.Rows.Count > 0);
        Assert.Equal((3, 4, 1), (model.Missable.Count, model.LockedCount, model.UnlockedCount));

        if (shots != null && Environment.GetEnvironmentVariable("CNM_OBS") is { Length: > 0 } part)
        {
            window.Stream.SetEnabled(true);
            RenderOverlay(window.Stream, watcher, model, settings, images, site, shots, part.Split('/').Select(int.Parse).ToArray());
            window.Close();
            return;
        }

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
        bool Runs(string name) => string.IsNullOrEmpty(group) || group == name;
        if (Runs("janela"))
        {
            CheckMastery(window, model, watcher, site, shots);
            CheckLayouts(window, model, watcher, site, settings, folder.Path, shots);
            CheckSettings(window, model, settings, folder.Path, shots);
        }
        foreach (var language in new[] { "pt", "en" })
            if (Runs("estudio_" + language)) CheckStudio(window, model, watcher, site, language, shots);
        if (Runs("dicas")) CheckTips(window, settings, shots);
        if (Runs("moldura")) CheckStream(window, watcher, model, settings, site, folder.Path, shots);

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
    static void CheckTips(MainWindow window, Settings settings, string? shots)
    {
        var view = (StreamView)window.FindName("StreamArea");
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

        window.ShowStream(true);
        Pause(60);
        var corners = (HelpTip)view.FindName("CornerHelp");
        // clicada, continua aberta sem o mouse; Esc fecha só a dica
        corners.Press();
        Hover(corners, false);
        Assert.True(corners.IsOpen && corners.Pinned);
        Lang.Use("en");
        Assert.Contains("square corners", corners.Text);
        Lang.Use("pt");
        Assert.True(corners.IsOpen);
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Assert.Equal((false, false, true), (corners.IsOpen, corners.Pinned, view.IsVisible));
        // outro clique nela, um clique fora, mover a janela ou sair da tela também fecham
        corners.Press();
        corners.Press();
        Assert.False(corners.IsOpen);
        corners.Press();
        window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        Assert.False(corners.IsOpen);
        corners.Press();
        window.Left += 10;
        Pause(30);
        Assert.False(corners.IsOpen);
        corners.Press();
        window.ShowStream(false);
        Pause(30);
        Assert.False(corners.IsOpen);
        window.ShowStream(true);

        // todas as dicas, nos dois idiomas: com texto, sem corte e com contraste para ler
        window.Stream.Options.FullMastery = true; // mostra a do que a tela cheia cobre
        var all = new Dictionary<string, List<string>> { ["pt"] = [], ["en"] = [] };
        foreach (var (lang, texts) in all)
        {
            Lang.Use(lang);
            void Collect(DependencyObject root) { Pause(40); texts.AddRange(Tips(root).Select(t => t.Text)); }
            window.ShowStream(false);
            Collect(window);
            window.ShowStream(true);
            foreach (var kind in new[] { "game", "progress", "targets", "alert", "mastery" }) { Item(view, kind).IsChecked = true; Collect(view); }
            foreach (var tab in new[] { "TabLive", "TabObs" }) { ((RadioButton)view.FindName(tab)).IsChecked = true; Collect(view); }
            ((RadioButton)view.FindName("TabBuild")).IsChecked = true;
            var options = Show(new SettingsWindow(settings));
            Collect(options);
            if (shots != null) Save(options, shots, "configuracoes_" + lang);
            options.Close();
            var column = new StackPanel { Background = Theme.Brush(Theme.Colors["Ground"]) };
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
        Assert.Equal(18, all["pt"].Distinct().Count()); // nenhuma ficou fora do alcance
        window.Stream.Options.FullMastery = false;
        window.Stream.OptionsChanged();
        Lang.Use("pt");
        Item(view, "targets").IsChecked = true;
        window.ShowStream(false);
    }

    /// <summary>
    /// O modo streamer em cada aba e com cada item escolhido, da janela mínima a 1080p, em português e inglês:
    /// nada fora da janela, nada sobreposto, nenhum texto cortado e a prévia sempre inteira e legível.
    /// </summary>
    static void CheckStudio(MainWindow window, MainViewModel model, Watcher watcher, FakeSite site, string lang, string? shots)
    {
        LongGame(site);
        _ = watcher.WatchAsync(4);
        Wait(() => model.Rows.Count > 20);
        var problems = new List<string>();
        var view = (StreamView)window.FindName("StreamArea");
        T Part<T>(string name) => (T)view.FindName(name);
        var language = Lang.Current;
        // trocar o idioma com a tela fechada, depois de já ter aberto: os botões não podem guardar a largura do texto antigo
        Lang.Use(lang == "pt" ? "en" : "pt");
        window.ShowStream(true);
        Pause(60);
        window.ShowStream(false);
        Pause(30);
        Lang.Use(lang);
        Pause(30);
        foreach (var item in model.Locked.Take(12).ToList()) model.ToggleSkip(item); // a aba Ao vivo mais cheia
        // com o seletor de cor da borda aberto, o painel mais cheio
        foreach (IBorder border in new IBorder[] { window.Stream.Options.SpaceOf("webcam"), window.Stream.Options.StyleOf("progress") }) border.BorderColor = "#FF00AA";
        window.ShowStream(true);
        Lang.Use(lang);
            foreach (var (width, height) in new[] { (1120, 600), (1280, 680), (1280, 720), (1360, 860), (1920, 1040), (1920, 1080) })
            {
                (window.Width, window.Height) = (width, height);
                foreach (var tab in new[] { "TabBuild", "TabLive", "TabObs" })
                {
                    Part<RadioButton>(tab).IsChecked = true;
                    Pause(30);
                    var items = tab != "TabBuild" ? [""] : new[] { "game", "webcam", "chat", "progress", "targets", "wall", "recent", "alert", "mastery" };
                    foreach (var kind in items)
                    {
                        if (kind != "") Item(view, kind).IsChecked = true;
                        Pause(30);
                        var where = $"{lang} {width}x{height} {tab} {kind}";
                        try { CheckStudioFits(window, view, where); }
                        catch (Xunit.Sdk.XunitException e) { problems.Add(e.Message); }
                        if (tab == "TabLive")
                        {
                            // e a aba das puladas
                            void Tab(string name) { Part<RadioButton>(name).IsChecked = true; Part<RadioButton>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(30); }
                            Assert.True(Part<UIElement>("SkipBar").IsVisible && Part<UIElement>("UndoSkip").IsVisible);
                            Tab("HuntSkipped");
                            try { CheckStudioFits(window, view, where + " puladas"); }
                            catch (Xunit.Sdk.XunitException e) { problems.Add(e.Message); }
                            if (shots != null) Save(window, shots, $"estudio_{lang}_{width}x{height}_puladas");
                            Tab("HuntAll");
                        }
                        if (shots != null && kind is "" or "targets") Save(window, shots, $"estudio_{lang}_{width}x{height}_{tab}");
                        if (shots != null && lang == "pt" && width == 1360) Save(window, shots, $"item_{tab}_{kind}");
                    }
                }
            }
        if (shots != null) File.WriteAllLines(Path.Combine(shots, "problemas.txt"), problems.Distinct());
        Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct().Take(25)));
        Lang.Use(language);
        Part<RadioButton>("TabBuild").IsChecked = true;
        SwitchWindows(window, light: !Theme.IsLight); // com a tela aberta, a prévia acompanha o tema
        Pause(80);
        CheckStudioFits(window, view, "outro tema");
        Assert.Equal(Theme.Colors["Ground"][1..], ((Border)Part<LayoutPreview>("Preview").FindName("Screen")).Background.ToString()[3..]);
        if (shots != null)
        {
            Save(window, shots, "tema_montar");
            Item(view, "mastery").IsChecked = true; Pause(50); Save(window, shots, "tema_masterizacao");
            Part<RadioButton>("TabLive").IsChecked = true; Pause(50); Save(window, shots, "tema_ao_vivo");
            Part<RadioButton>("TabObs").IsChecked = true; Pause(50); Save(window, shots, "tema_obs");
            Part<RadioButton>("TabBuild").IsChecked = true;
        }
        SwitchWindows(window, light: !Theme.IsLight);
        foreach (IBorder border in new IBorder[] { window.Stream.Options.SpaceOf("webcam"), window.Stream.Options.StyleOf("progress") }) border.BorderColor = null;
        Item(view, "targets").IsChecked = true;
        window.ShowStream(false);
        model.BringAllBack();
        _ = watcher.WatchAsync(1);
        Wait(() => model.Rows.Count is > 0 and < 10);
    }

    /// <summary>O jogo 4: 40 conquistas, com nomes e descrições compridos.</summary>
    static void LongGame(FakeSite site) =>
        site.Games[4] = Enumerable.Range(1, 40).Select(i => FakeSite.Item(i, i % 3 == 0 ? "missable" : "progression",
            title: i % 2 == 0 ? $"Conquista de nome bem comprido, número {i}" : $"Conquista {i}",
            description: "Termine a fase sem perder nenhuma vida e sem usar itens de cura, na dificuldade mais alta", points: 10,
            hardcore: i % 5 == 0 ? "2026-01-01 10:00:00" : null)).ToList();

    static RadioButton Item(StreamView view, string kind) => FindAll<RadioButton>((DependencyObject)view.FindName("ListArea")).Single(r => r.Name == "Item_" + kind);

    static void CheckStudioFits(MainWindow window, StreamView view, string where)
    {
        var root = (FrameworkElement)window.Content;
        Rect Area(FrameworkElement e) => e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize));
        var screen = Area(view);
        var controls = FindAll<FrameworkElement>(view).Where(c => c.IsVisible && (c is ButtonBase or TextBox or Slider && ((Control)c).TemplatedParent == null || c is LayoutPreview)).ToList();
        var seen = new List<(FrameworkElement Control, Rect Area)>();
        foreach (var control in controls)
        {
            var area = Area(control);
            FrameworkElement? scroll = Parent<ScrollViewer>(control);
            var room = scroll == null ? screen : Area(scroll);
            Assert.True(area.Left >= room.Left - 0.5 && area.Right <= room.Right + 0.5, $"{where}: {control} {control.Name} cortado na largura ({area} em {room})");
            if (scroll == null) Assert.True(area.Top >= room.Top - 0.5 && area.Bottom <= room.Bottom + 0.5, $"{where}: {control} {control.Name} cortado na altura ({area} em {room})");
            // o interruptor fica por cima da linha do item, de propósito
            if (scroll == null)
            {
                foreach (var (other, taken) in seen)
                {
                    var both = Rect.Intersect(area, taken);
                    Assert.True(both.IsEmpty || both.Width < 1 || both.Height < 1, $"{where}: {control} {control.Name} por cima de {other} {other.Name}");
                }
                seen.Add((control, area));
            }
            if (control is not ButtonBase) continue;
            foreach (var text in FindAll<TextBlock>(control).Where(t => t.IsVisible))
            {
                Assert.True(LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.True(Area(text).Width <= area.Width - 4 && text.DesiredSize.Width <= area.Width - 4, $"{where}: \"{text.Text}\" não cabe no botão");
                text.InvalidateMeasure();
            }
        }
        // títulos e avisos fora das listas também aparecem inteiros
        foreach (var text in FindAll<TextBlock>(view).Where(t => t.IsVisible && t.Text != "" && t.TextTrimming == TextTrimming.None && Parent<LayoutPreview>(t) == null))
            Assert.True(LayoutInformation.GetLayoutClip(text) == null, $"{where}: \"{text.Text}\" cortado");
        var preview = FindAll<LayoutPreview>(view).SingleOrDefault(p => p.IsVisible);
        Assert.Equal(where.Contains("TabLive"), preview == null); // ao vivo, o OBS já mostra a moldura
        if (preview == null) return;
        Assert.True(Area(preview).Width >= 380 && Math.Abs(Area(preview).Width / Area(preview).Height - 16 / 9.0) < 0.6, $"{where}: prévia com {Area(preview)}");
        Pause(20);
    }

    static T? Parent<T>(DependencyObject e) where T : DependencyObject
    {
        for (var up = VisualTreeHelper.GetParent(e); up != null; up = VisualTreeHelper.GetParent(up)) if (up is T found) return found;
        return null;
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
        // na aba Ao vivo, o card já não alterna conquistas: diz que mostra o resumo
        window.ShowStream(true);
        var live = (StreamView)window.FindName("StreamArea");
        ((RadioButton)live.FindName("TabLive")).IsChecked = true;
        Pause(40);
        Assert.Equal((Lang.T("liveMastered"), 0), (((TextBlock)live.FindName("NowNote")).Text, ((ItemsControl)live.FindName("Now")).Items.Count));
        ((RadioButton)live.FindName("TabBuild")).IsChecked = true;
        window.ShowStream(false);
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
            banner.Show(Mastery.From(watcher.Game)!, "faceted");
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

    static void CheckFits(MainWindow window, string? panel, string where)
    {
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

    static void CheckStream(MainWindow window, Watcher watcher, MainViewModel model, Settings settings, FakeSite site, string folder, string? shots)
    {
        var stream = window.Stream;
        var view = (StreamView)window.FindName("StreamArea");
        var home = (FrameworkElement)window.FindName("Home");
        T Find<T>(string name) => (T)view.FindName(name);
        void Click(ButtonBase button)
        {
            Assert.True(button.IsVisible && button.IsEnabled, $"{button.Name} fora de alcance");
            if (button is ToggleButton toggle) toggle.IsChecked = button is RadioButton || toggle.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(15);
        }
        void Press(string name) => Click(Find<ButtonBase>(name));
        void Switch(string kind) => Click(FindAll<CheckBox>(view).Single(c => c.Name == "Show_" + kind));
        void Choose(string kind) { Item(view, kind).IsChecked = true; Pause(15); }
        StreamOptions Saved() => new Settings(folder).Data.Stream;
        (window.Width, window.Height) = (1360, 860);
        void Enter()
        {
            ((Button)window.FindName("StreamButton")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(60);
        }

        // Ocupa a janela toda, sem abrir outra; Esc e o botão voltam, com os comentários como estavam
        var windows = Application.Current.Windows.Count;
        Assert.False(view.IsVisible);
        _ = model.Comments.OpenAsync(model.Rows[0]);
        Pause(60);
        Enter();
        Assert.Equal((true, false, windows), (view.IsVisible, home.IsVisible, Application.Current.Windows.Count));
        Assert.True(Find<Button>("Back").IsFocused);
        Escape(window);
        Assert.Equal((false, true, true), (view.IsVisible, home.IsVisible, model.Comments.IsOpen));
        Escape(window);
        Assert.False(model.Comments.IsOpen);
        // o que mudou com a tela fechada já aparece ao abrir
        (stream.Options.Wide, stream.Options.Chat) = (false, false);
        stream.OptionsChanged();
        Enter();
        Assert.Equal((StreamLayout.Build(stream.Options)[0], true), (Find<LayoutPreview>("Preview").All[0].Box, Find<RadioButton>("Tall").IsChecked == true));
        (stream.Options.Wide, stream.Options.Chat) = (true, true);
        stream.OptionsChanged();
        Press("Back");
        Assert.False(view.IsVisible);
        Enter();

        // Desligado: a prévia funciona, os testes não
        Lang.Use("pt");
        Assert.Equal("Desligado", Find<TextBlock>("State").Text);
        Lang.Use("en");
        Assert.Equal("Off", Find<TextBlock>("State").Text);
        Assert.False(Find<Button>("Test").IsEnabled || Find<Button>("LiveTest").IsEnabled || Find<Button>("Open").IsEnabled);
        Press("Toggle");
        Assert.True(stream.IsRunning && settings.Data.Stream.Enabled && Find<Button>("Test").IsEnabled && Find<Button>("LiveTestMastery").IsEnabled);

        // A lista: cada item mostra só as opções dele, e o interruptor tira ou põe na moldura
        string[] panels = ["SpacePanel", "TargetsPanel", "Look", "AlertPanel", "MasteryPanel"];
        void Shows(string kind, params string[] expected)
        {
            Choose(kind);
            Assert.Equal(expected, panels.Where(p => Find<UIElement>(p).IsVisible));
        }
        Shows("game", "SpacePanel"); Shows("chat", "SpacePanel"); Shows("progress", "Look"); Shows("targets", "TargetsPanel", "Look");
        Shows("alert", "AlertPanel"); Shows("mastery", "MasteryPanel"); Shows("webcam", "SpacePanel");
        Assert.True(Find<UIElement>("CamRatio").IsVisible && Find<UIElement>("SpaceSizes").IsVisible && !Find<UIElement>("OffNote").IsVisible);
        Switch("webcam");
        Assert.True(!Saved().Webcam && Find<UIElement>("OffNote").IsVisible && !Find<UIElement>("SpaceSizes").IsVisible);
        Choose("progress");
        Switch("webcam"); // voltar a mostrar já escolhe o item
        Assert.Equal((true, "webcam", "webcam"), (Saved().Webcam, view.Kind, Find<LayoutPreview>("Preview").Selected));

        // tudo tem interruptor, das áreas aos avisos, e a prévia acompanha; dá até para desligar tudo
        string[] areas = ["game", "webcam", "chat", "progress", "targets", "wall", "recent"], alerts = ["alert", "mastery"];
        // de cima para baixo, como camadas
        Assert.Equal(new[] { "targets", "progress", "wall", "recent", "chat", "webcam", "game" }.Concat(alerts).Select(k => "Show_" + k), FindAll<CheckBox>(view).Where(c => c.Name.StartsWith("Show_") && c.IsVisible).Select(c => c.Name));
        IEnumerable<string> Drawn() => Find<LayoutPreview>("Preview").All.Select(a => a.Kind).Order();
        var notice = (Canvas)Find<LayoutPreview>("Preview").FindName("Notice");
        foreach (var kind in areas.Where(settings.Data.Stream.Has).ToList())
        {
            Choose(kind);
            Switch(kind);
            Assert.True(!Saved().Has(kind) && Find<UIElement>("OffNote").IsVisible, kind);
            Assert.Equal(areas.Where(Saved().Has).Order(), Drawn());
        }
        Assert.Empty(Drawn());
        foreach (var kind in alerts)
        {
            Choose(kind);
            Assert.NotEmpty(notice.Children);
            Switch(kind);
            Assert.Equal((false, 0, "Off"), (Saved().Has(kind), notice.Children.Count, Find<TextBlock>("OffNote").Text));
        }
        Assert.False(Find<Button>("Test").IsEnabled || Find<Button>("TestMany").IsEnabled || Find<Button>("TestMastery").IsEnabled);
        Assert.True(Find<Button>("Open").IsEnabled);
        Find<RadioButton>("TabObs").IsChecked = true; // sem espaços, não há medidas
        Pause(20);
        Assert.Empty(Find<Grid>("SizeTable").Children);
        Find<RadioButton>("TabLive").IsChecked = true;
        Pause(20);
        Assert.Equal((Lang.T("huntOffCard"), 0), (Find<TextBlock>("NowNote").Text, Find<ItemsControl>("Now").Items.Count)); // sem o card, diz por quê
        if (shots != null) { Lang.Use("pt"); Pause(40); Save(window, shots, "tudo_desligado_ao_vivo"); Find<RadioButton>("TabBuild").IsChecked = true; Pause(40); Save(window, shots, "tudo_desligado"); Lang.Use("en"); }
        Find<RadioButton>("TabBuild").IsChecked = true;
        Pause(20);
        foreach (var kind in alerts.Concat(["game", "webcam", "chat", "progress", "targets"])) Switch(kind);
        Assert.True(Find<Button>("Test").IsEnabled && Find<Button>("TestMastery").IsEnabled);
        Assert.Equal(new StreamOptions().OldKey, Saved().OldKey);
        Choose("webcam");
        Press("CamTall");
        Switch("chat"); Switch("wall"); Switch("recent");
        Press("CornerRounder");
        Assert.False(Find<UIElement>("GameRatio").IsVisible); // com a webcam escolhida, só a proporção dela está à vista
        Choose("game");
        Assert.False(Find<UIElement>("CamRatio").IsVisible);
        Press("Tall");
        Assert.Equal((false, false, 1068), (Saved().Wide, Saved().WebcamWide, StreamLayout.Build(Saved())[0].W));
        Press("Restore"); // Organizar tudo usa o espaço que o 4:3 pede
        Assert.Equal(1376, StreamLayout.Build(Saved())[0].W);
        var o = Saved();
        Assert.Equal((false, true, false, false, true, true, "rounder"), (o.Wide, o.Webcam, o.WebcamWide, o.Chat, o.Wall, o.Recent, o.Corners));
        Assert.Equal(StreamLayout.Build(o), Find<LayoutPreview>("Preview").All.Select(a => a.Box));

        Choose("mastery");
        double Covered() => ((FrameworkElement)notice.Children[0]).Width; // a prévia muda na hora
        Press("MasteryFull");
        Assert.Equal(StreamLayout.Width, Covered());
        Press("CoverGame");
        Assert.Equal(1376, Covered());
        Assert.True(Saved().FullMastery && Saved().MasteryOnGame && Find<UIElement>("MasteryCover").IsVisible);
        var crowns = Find<UniformGrid>("CrownList").Children.OfType<RadioButton>().ToList();
        Assert.Equal(["classic", "pixel", "faceted", "coin"], crowns.Select(b => (string)b.Tag));
        Assert.True(crowns[0].IsChecked);
        Click(crowns[1]);
        Assert.Equal(("pixel", true), (Saved().Crown, crowns[1].IsChecked == true));
        Click(crowns[0]);
        Press("CoverAll"); Press("MasteryFrame");

        // desmarcar a última não vale: sempre sobra uma
        Choose("targets");
        foreach (var name in new[] { "Turn10", "ShowNext", "ShowMissable", "ShowHunting" }) Press(name);
        o = Saved();
        Assert.Equal((10, false, false, true, false), (o.Turn, o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast));
        Assert.True(Find<CheckBox>("ShowHunting").IsChecked);

        Assert.False(Find<HelpTip>("CornerHelp").Attention);
        Find<Slider>("OpacityBar").Value = 45;
        Pause(20);
        Assert.Equal((45, "45%", true), (Saved().Opacity, Find<TextBlock>("OpacityText").Text, Find<HelpTip>("CornerHelp").Attention)); // moldura transparente não arredonda o jogo
        Find<Slider>("OpacityBar").Value = 100;

        // OBS: medidas nas duas telas e fontes conectadas
        Find<RadioButton>("TabObs").IsChecked = true;
        Pause(20);
        string Table() => string.Join("|", Find<Grid>("SizeTable").Children.OfType<TextBlock>().Select(t => t.Text));
        Assert.Contains("Game|1376 × 1032|24, 24", Table());
        Press("Size1440");
        Assert.Contains("Game|1835 × 1376|32, 32", Table());
        Press("Size1080");
        Assert.Equal(("No source connected", stream.Address), (Find<TextBlock>("LinkTitle").Text, Find<TextBox>("Address").Text));
        using (var http = new System.Net.Http.HttpClient())
        {
            var source = http.GetAsync(stream.Address + "events", System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
            Wait(() => Find<TextBlock>("LinkTitle").Text == "1 source connected");
            if (shots != null) { Lang.Use("pt"); Pause(30); Save(window, shots, "obs_conectado"); Lang.Use("en"); }
            Result(source).Dispose();
        }

        // Ao vivo: filtrar e escolher a caçada, que passa a aparecer mesmo se estava fora do card
        Find<RadioButton>("TabLive").IsChecked = true;
        stream.Options.ShowNext = true;
        stream.Options.ShowHunting = false;
        stream.OptionsChanged();
        Pause(50);
        var list = Find<ItemsControl>("HuntList");
        Assert.Equal(model.Locked.Select(i => i.Id), list.Items.Cast<AchievementItem>().Select(i => i.Id));
        // as perdíveis levam a mesma etiqueta dos cartões, e só elas
        var tagged = FindAll<ContentControl>(list).Where(c => c.Name == "Missable" && c.IsVisible).Select(c => (AchievementItem)c.DataContext).ToList();
        Assert.Equal(list.Items.Cast<AchievementItem>().Where(i => i.Type == AchievementType.Missable), tagged);
        Assert.NotEmpty(tagged);
        Assert.All(FindAll<ContentControl>(list).Where(c => c.Name == "Missable" && c.IsVisible), c => Assert.Equal(Lang.T("missable"), UiTests.Find<TextBlock>(c, _ => true).Text));
        Find<TextBox>("HuntFilter").Text = "TORRE";
        Pause(50);
        var tower = Assert.Single(list.Items.Cast<AchievementItem>());
        Click(UiTests.Find<Button>(list, b => b.Name == "Pick"));
        Assert.True(tower.IsHunting && Saved().ShowHunting);
        Assert.Contains(stream.Targets(), t => t.Kind == "hunting" && t.Achievement.Id == tower.Id);
        // "No card agora": as mesmas do card, com a caçada; troca na hora
        List<StreamView.Slot> Now() => Find<ItemsControl>("Now").Items.Cast<StreamView.Slot>().ToList();
        Assert.Equal(stream.Targets().Select(t => (t.Kind, t.Achievement.Id)), Now().Select(s => (s.Kind, s.Item.Id)));
        Assert.Contains(Now(), s => s.Kind == "hunting" && s.Item.Id == tower.Id);
        Assert.Equal(Now().Count > 1 ? $"changes every {stream.Options.Turn} s" : "", Find<TextBlock>("NowTurn").Text);
        (stream.Options.ShowMissable, stream.Options.ShowLast) = (true, true);
        stream.OptionsChanged();
        Pause(30);
        Assert.Equal(["next", "missable", "hunting", "last"], Now().Select(s => s.Kind));
        Assert.Equal(4, FindAll<TextBlock>(Find<ItemsControl>("Now")).Count(t => t.IsVisible && Now().Any(s => s.Item.Title == t.Text)));
        if (shots != null) { Lang.Use("pt"); Find<TextBox>("HuntFilter").Text = ""; Pause(120); Save(window, shots, "ao_vivo"); Lang.Use("en"); }
        var hunted = model.Locked.First(i => i.Missable); // uma perdível caçada leva a etiqueta também aqui
        model.ToggleHunt(hunted);
        Pause(30);
        Assert.Equal(hunted.Id, Now().Single(s => s.Kind == "hunting").Item.Id);
        int Tags() => FindAll<ContentControl>(Find<ItemsControl>("Now")).Count(c => c.Name == "Missable" && c.IsVisible);
        Assert.Equal((true, 2), (Now()[0].Item.Missable, Tags())); // a próxima também é perdível
        model.ToggleHunt(tower);
        Pause(30);

        // Pular: sai do card, dá lugar à seguinte e fica marcada na lista, de onde volta
        Find<TextBox>("HuntFilter").Text = "";
        Pause(200);
        List<Button> Skips() => FindAll<Button>(Find<ItemsControl>("Now")).Where(b => b.Name == "Skip" && b.IsVisible).ToList();
        Button? Skipped() => FindAll<Button>(list).SingleOrDefault(b => b.Name == "Skipped" && b.IsVisible);
        Assert.Equal((2, null), (Skips().Count, Skipped())); // a próxima e a perdível; a caçada e a última, não
        var first = Now()[0].Item;
        Assert.Equal((AchievementType.Missable, 1), (first.Type, Tags()));
        Click(Skips()[0]);
        Pause(40);
        Assert.NotEqual(first.Id, Now()[0].Item.Id);
        Assert.Equal(first, Skipped()!.DataContext);
        if (shots != null) { Lang.Use("pt"); Pause(80); Save(window, shots, "ao_vivo_pulada"); Lang.Use("en"); }
        Click(Skipped()!);
        Pause(40);
        Assert.Equal((first.Id, null), (Now()[0].Item.Id, Skipped()));

        // várias puladas: Desfazer volta a última; a aba Puladas traz algumas sem procurar na lista; e há o Trazer todas
        Assert.False(Find<UIElement>("SkipBar").IsVisible || Find<UIElement>("UndoSkip").IsVisible);
        Click(Skips()[0]); Pause(30);
        Click(Skips()[0]); Pause(30);
        var others = model.Locked.Where(i => !i.IsHunting && !i.IsSkipped).Take(2).ToList();
        foreach (var item in others) model.ToggleSkip(item);
        Pause(40);
        Assert.Equal(($"All {model.Locked.Count}", "Skipped 4"), ((string)Find<RadioButton>("HuntAll").Content, (string)Find<RadioButton>("HuntSkipped").Content));
        Assert.Contains(others[1].Title, (string)Find<Button>("UndoSkip").ToolTip);
        Press("UndoSkip");
        Assert.Equal((false, 3), (others[1].IsSkipped, model.SkippedCount));
        Press("HuntSkipped");
        Pause(60);
        List<Button> Backs() => FindAll<Button>(list).Where(b => b.Name == "Back" && b.IsVisible).ToList();
        Assert.Equal((3, 3, 0), (list.Items.Count, Backs().Count, FindAll<Button>(list).Count(b => b.Name == "Pick" && b.IsVisible)));
        if (shots != null) { Lang.Use("pt"); Pause(80); Save(window, shots, "ao_vivo_puladas"); Lang.Use("en"); Pause(60); }
        var spot = Backs()[0].TranslatePoint(new(), view);
        var second = list.Items[1];
        Click(Backs()[0]);
        Pause(60);
        Assert.Equal((2, second, spot), (list.Items.Count, list.Items[0], Backs()[0].TranslatePoint(new(), view))); // a seguinte sobe para o mesmo lugar
        Press("BringAll");
        Pause(40);
        Assert.Equal((0, true, true), (model.SkippedCount, Find<RadioButton>("HuntAll").IsChecked, Find<Button>("UndoBringAll").IsVisible));
        Assert.Equal(model.Locked.Count, list.Items.Count);
        Press("UndoBringAll");
        Pause(40);
        Assert.Equal(2, model.SkippedCount);
        Press("HuntSkipped");
        Pause(40);
        Click(Backs()[0]); Pause(40);
        Click(Backs()[0]); Pause(40);
        Assert.Equal((true, false), (Find<RadioButton>("HuntAll").IsChecked, Find<UIElement>("SkipBar").IsVisible)); // voltou a última: a barra some
        foreach (var item in model.Locked.ToList()) if (!item.IsHunting) model.ToggleSkip(item);
        model.ToggleHunt(tower);
        model.ToggleSkip(tower);
        stream.Options.ShowLast = false;
        stream.OptionsChanged();
        Pause(30);
        Assert.Equal((Lang.T("liveAllSkipped"), 0), (Find<TextBlock>("NowNote").Text, Now().Count));
        foreach (var item in model.Locked.ToList()) model.ToggleSkip(item);
        model.ToggleHunt(tower);
        (stream.Options.ShowMissable, stream.Options.ShowLast) = (false, false);
        stream.OptionsChanged();
        Find<TextBox>("HuntFilter").Text = "nada disso";
        Pause(20);
        Assert.Equal("No achievements match the filter.", Find<TextBlock>("NoHunt").Text);
        Find<TextBox>("HuntFilter").Text = "";
        Pause(50);
        // um desbloqueio com a tela aberta: entra na lista da live, e o aviso do app aparece aqui
        site.Games[1][7]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        _ = watcher.RefreshAsync();
        Wait(() => stream.Recent.Count == 1);
        Pause(80);
        Assert.Equal(("A torre", "just now"), (Find<ItemsControl>("Unlocks").Items.Cast<StreamView.Unlock>().Single().Title, Find<ItemsControl>("Unlocks").Items.Cast<StreamView.Unlock>().Single().When));
        Assert.Contains(FindAll<TextBlock>(view), t => t.IsVisible && t.Text == model.Banner && t.Text.Contains("A torre"));
        Assert.DoesNotContain(list.Items.Cast<AchievementItem>(), i => i.Id == tower.Id);
        if (shots != null) { Lang.Use("pt"); Pause(200); Save(window, shots, "ao_vivo_desbloqueio"); Lang.Use("en"); }
        model.HideBanner();
        site.Games[1][7]["DateEarnedHardcore"] = null;
        _ = watcher.RefreshAsync();
        Wait(() => model.Locked.Any(i => i.Id == tower.Id));
        if (model.Locked.First(i => i.Id == tower.Id).IsHunting) model.ToggleHunt(model.Locked.First(i => i.Id == tower.Id));

        Find<RadioButton>("TabBuild").IsChecked = true;
        settings.Data.Stream = new() { Enabled = true, Port = stream.Options.Port };
        stream.OptionsChanged();
        Pause(100);
        if (shots != null) // a imagem do README
        {
            Lang.Use("pt");
            var theme = settings.Data.Background;
            settings.Data.Background = "black";
            Theme.Sync();
            Pause(200);
            stream.Options.Wall = true;
            stream.OptionsChanged();
            Item(view, "targets").IsChecked = true;
            Pause(300);
            Save(window, shots, "streamer");
            stream.Options.Wall = false;
            stream.OptionsChanged();
            settings.Data.Background = theme;
            Theme.Sync();
            Lang.Use("en");
            Pause(100);
        }
        CheckDrag(window, view, stream, folder, shots);
        CheckStyle(window, view, stream, folder, shots);
        CheckClicks(view, stream, folder);
        CheckIndependence(view, stream);
        CheckLayers(window, view, stream, folder, shots);
        CheckBorders(window, view, stream, folder, shots);
        CheckModels(window, view, stream, folder, shots);
        if (shots != null)
        {
            window.ShowStream(false);
            model.ToggleHunt(model.Rows[0]);
            Pause(200);
            Save(window, shots, "mira");
            model.ToggleHunt(model.Rows[0]);
            window.ShowStream(true);
        }
        // Voltar às conquistas não desliga a moldura no OBS
        Press("Back");
        Assert.Equal((false, true), (view.IsVisible, stream.IsRunning));
        Enter();
        Press("Toggle");
        Assert.False(stream.IsRunning);
        window.ShowStream(false);
    }

    /// <summary>Clicar numa área só a escolhe. Um clique de verdade sempre vem com um movimento de zero ou de um ou dois pixels, e isso não pode mover nada.</summary>
    static void CheckClicks(StreamView view, StreamController stream, string folder)
    {
        var preview = (LayoutPreview)view.FindName("Preview");
        var areas = (ItemsControl)preview.FindName("Areas");
        var (pointer, pixel) = (preview.PointerAt, StreamLayout.Width / preview.ActualWidth);
        void Send(RoutedEvent routed, double x, double y)
        {
            preview.PointerAt = _ => new(x, y);
            areas.RaiseEvent(routed == Mouse.MouseMoveEvent ? new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = routed } : new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });
        }
        var problems = new List<string>();
        foreach (var model in StreamModels.All)
        {
            stream.ApplyModel(model);
            Pause(20);
            var before = StreamLayout.Build(stream.Options);
            foreach (var box in before)
                foreach (var (fx, fy) in new[] { (0.5, 0.5), (0.0, 0.5), (1.0, 1.0), (0.5, 0.0) }) // o meio, uma borda, uma quina
                    foreach (var shake in new[] { 0, 1, -2 })
                    {
                        var (x, y) = (box.X + box.W * fx, box.Y + box.H * fy);
                        Send(Mouse.MouseDownEvent, x, y);
                        Send(Mouse.MouseMoveEvent, x, y);
                        Send(Mouse.MouseMoveEvent, x + shake * pixel, y + shake * pixel);
                        Send(Mouse.MouseUpEvent, x + shake * pixel, y + shake * pixel);
                        var moved = StreamLayout.Build(stream.Options).Where(b => !before.Contains(b)).ToList();
                        if (moved.Count == 0) continue;
                        problems.Add($"{model}: clicar em {box.Kind} ({fx}, {fy}) tremendo {shake} px levou {string.Join(" ", moved)}");
                        stream.ApplyModel(model);
                    }
        }
        preview.PointerAt = pointer;
        Assert.True(problems.Count == 0, $"{problems.Count} casos\n" + string.Join("\n", problems.Take(12)));
        StreamLayout.Reset(stream.Options);
    }

    /// <summary>Cada botão muda só o que é dele: aperta todos em ordem aleatória, como um clique de verdade, e confere o resto.</summary>
    static void CheckIndependence(StreamView view, StreamController stream)
    {
        var click = typeof(ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var random = new Random(11);
        // o que cada um pode mudar, além da posição da própria área
        var owns = new Dictionary<string, string>
        {
            ["Wide"] = "Wide", ["Tall"] = "Wide", ["CamWide"] = "WebcamWide", ["CamTall"] = "WebcamWide", ["CornerSquare"] = "Corners", ["CornerRound"] = "Corners", ["CornerRounder"] = "Corners",
            ["Turn3"] = "Turn", ["Turn10"] = "Turn", ["MasteryFrame"] = "FullMastery", ["MasteryFull"] = "FullMastery", ["CoverAll"] = "MasteryOnGame", ["CoverGame"] = "MasteryOnGame", ["Forward"] = "", ["Backward"] = "",
            ["Show_game"] = "Game", ["Show_webcam"] = "Webcam", ["Show_chat"] = "Chat", ["Show_progress"] = "Progress", ["Show_targets"] = "Targets", ["Show_wall"] = "Wall", ["Show_recent"] = "Recent",
            ["Show_alert"] = "UnlockAlert", ["Show_mastery"] = "MasteryAlert",
        };
        var options = typeof(StreamOptions).GetProperties().Where(p => p.CanWrite && (p.PropertyType == typeof(bool) || p.PropertyType == typeof(bool?) || p.PropertyType == typeof(string) || p.PropertyType == typeof(int))).ToList();
        Dictionary<string, object?> Now() => options.ToDictionary(p => p.Name, p => p.GetValue(stream.Options));
        var history = new List<string>();
        for (var i = 0; i < 500; i++)
        {
            foreach (var model in random.Next(40) == 0 ? new[] { StreamModels.All[random.Next(4)] } : []) { stream.ApplyModel(model); history.Add("modelo " + model); }
            Item(view, new[] { "game", "webcam", "chat", "progress", "targets", "wall", "recent", "alert", "mastery" }[random.Next(9)]).IsChecked = true;
            if (i % 5 == 0) Pause(5);
            var buttons = FindAll<ButtonBase>((DependencyObject)view.FindName("Build")).Where(b => owns.ContainsKey(b.Name) && b.IsVisible && b.IsEnabled).ToList();
            var button = buttons[random.Next(buttons.Count)];
            var (before, boxes) = (Now(), StreamLayout.Build(stream.Options));
            history.Add($"{view.Kind}: {button.Name}");
            click.Invoke(button, null);
            var changed = Now().Where(p => !Equals(p.Value, before[p.Key])).Select(p => p.Key).ToList();
            var recently = string.Join(", ", history.TakeLast(8));
            Assert.True(changed.All(c => c == owns[button.Name]), $"{button.Name} mudou {string.Join(" e ", changed)} depois de {recently}");
            var own = button.Name.StartsWith("Show_") ? button.Name["Show_".Length..] : button.Name.StartsWith("Cam") ? "webcam" : button.Name is "Wide" or "Tall" ? "game" : "";
            foreach (var box in StreamLayout.Build(stream.Options).Where(b => b.Kind != own))
                Assert.True(boxes.Contains(box), $"{button.Name} moveu {box} depois de {recently}");
            // e o que a tela mostra é o que está salvo
            Assert.Equal((stream.Options.Wide, !stream.Options.Wide), (((RadioButton)view.FindName("Wide")).IsChecked == true, ((RadioButton)view.FindName("Tall")).IsChecked == true));
            Assert.Equal((stream.Options.WebcamWide, !stream.Options.WebcamWide), (((RadioButton)view.FindName("CamWide")).IsChecked == true, ((RadioButton)view.FindName("CamTall")).IsChecked == true));
        }
        foreach (var kind in new[] { "game", "webcam", "chat", "progress", "targets", "alert", "mastery" }) stream.Options.Set(kind, true);
        var o = stream.Options;
        (o.Wall, o.Recent, o.Wide, o.WebcamWide, o.Corners, o.Turn, o.FullMastery, o.MasteryOnGame) = (false, false, true, true, "round", 5, false, false);
        StreamLayout.Reset(o);
        foreach (var kind in CardStyles.Formats.Keys) o.Styles[kind] = CardStyles.Default(kind);
        stream.OptionsChanged();
        Item(view, "targets").IsChecked = true;
        Pause(20);
    }

    /// <summary>Ligar uma área não mexe nas outras, e as setas escolhem quem fica por cima, na lista e na prévia.</summary>
    static void CheckLayers(MainWindow window, StreamView view, StreamController stream, string folder, string? shots)
    {
        var preview = (LayoutPreview)view.FindName("Preview");
        var (front, back, arrange, previous) = ((Button)view.FindName("Forward"), (Button)view.FindName("Backward"), (Button)view.FindName("Restore"), (Button)view.FindName("Previous"));
        void Press(ButtonBase button) { Assert.True(button.IsVisible && button.IsEnabled, button.Name); button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(20); }
        void Switch(string kind) { var box = FindAll<CheckBox>(view).Single(c => c.Name == "Show_" + kind); box.IsChecked = box.IsChecked != true; Press(box); }
        string[] List() => FindAll<RadioButton>((DependencyObject)view.FindName("Items")).Select(r => r.Name["Item_".Length..]).ToArray();
        Geometry? Cut(string kind) => preview.All.Single(a => a.Kind == kind).Cut;

        var before = preview.All.Select(a => a.Box).ToList();
        Switch("wall");
        Assert.Equal(before, preview.All.Where(a => a.Kind != "wall").Select(a => a.Box));
        Switch("wall");
        Switch("progress");
        Switch("progress");
        Assert.Equal(before, preview.All.Select(a => a.Box));

        // a webcam por cima do card de conquistas: o card abre um buraco para ela
        StreamLayout.Keep(stream.Options, new("webcam", 1000, 780, 424, 238));
        stream.OptionsChanged();
        Item(view, "webcam").IsChecked = true;
        Pause(20);
        Assert.NotNull(Cut("game")); // já fica por cima do jogo
        Assert.Null(Cut("targets"));
        for (var i = 0; i < 3; i++) Press(front);
        Assert.False(front.IsEnabled);
        Assert.Equal("webcam", List()[0]);
        Assert.Equal("webcam", StreamLayout.Build(new Settings(folder).Data.Stream)[^1].Kind);
        var hole = Cut("targets")!;
        var card = preview.All.Single(a => a.Kind == "targets").Box;
        Assert.False(hole.FillContains(new Point(1200 - card.X, 900 - card.Y)));
        Assert.True(hole.FillContains(new Point(600 - card.X, 900 - card.Y)));
        if (shots != null) { Lang.Use("pt"); Pause(60); Save(window, shots, "camadas"); Lang.Use("en"); }
        // arrastar a webcam leva o buraco junto
        preview.Hold(new(1200, 900));
        preview.DragTo(new(1200, 500));
        Assert.Null(Cut("targets"));
        preview.DragTo(new(1200, 900));
        Assert.NotNull(Cut("targets"));
        preview.Release();
        Press(back);
        Assert.True(front.IsEnabled);
        Item(view, "alert").IsChecked = true; // avisos ficam sempre por cima de tudo
        Pause(20);
        Assert.False(front.IsVisible);

        // organizar tudo, e voltar
        var mine = StreamLayout.Build(stream.Options);
        Press(arrange);
        Assert.Equal((before.Count, false), (preview.All.Count, arrange.IsVisible));
        Assert.Equal(before, preview.All.Select(a => a.Box));
        Press(previous);
        Assert.Equal(mine, StreamLayout.Build(stream.Options));
        Press(arrange);
        Item(view, "targets").IsChecked = true;
        Pause(20);
    }

    /// <summary>A borda de cada área: tirar, engrossar, trocar a cor e copiar para todas.</summary>
    static void CheckBorders(MainWindow window, StreamView view, StreamController stream, string folder, string? shots)
    {
        var (preview, edge, look) = ((LayoutPreview)view.FindName("Preview"), (BorderEditor)view.FindName("SpaceEdge"), (StyleEditor)view.FindName("Look"));
        void Press(BorderEditor editor, string name)
        {
            var button = (ToggleButton)editor.FindName(name);
            Assert.True(button.IsVisible, name);
            button.IsChecked = button is RadioButton || button.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Pause(15);
        }
        SpaceStyle Saved(string kind) => new Settings(folder).Data.Stream.SpaceOf(kind);
        Border Drawn(string kind) => (Border)preview.All.Single(a => a.Kind == kind).Drawing!;
        string Color(string kind) => ((SolidColorBrush)Drawn(kind).BorderBrush).Color.ToString()[3..];

        Item(view, "webcam").IsChecked = true;
        Pause(15);
        Assert.Equal((2.0, 2.0, 0.0), (Drawn("webcam").BorderThickness.Left, Drawn("chat").BorderThickness.Left, Drawn("game").BorderThickness.Left));
        Press(edge, "On");
        Assert.Equal((false, true, 0.0, false), (Saved("webcam").Border, Saved("chat").Border, Drawn("webcam").BorderThickness.Left, ((UIElement)edge.FindName("Details")).IsVisible));
        Press(edge, "On");

        // espessura e cor: a prévia muda na hora; várias mudanças seguidas são salvas juntas
        ((Slider)edge.FindName("WidthBar")).Value = 9;
        ((Slider)edge.FindName("WidthBar")).Value = 10;
        Assert.Equal((10.0, "10 px"), (Drawn("webcam").BorderThickness.Left, ((TextBlock)edge.FindName("WidthText")).Text));
        Wait(() => Saved("webcam").BorderWidth == 10);
        Press(edge, "Accent");
        Assert.Equal(("accent", Theme.Colors["Accent"][1..]), (Saved("webcam").BorderColor, Color("webcam")));
        Press(edge, "Custom"); // começa pela cor que já estava
        Assert.Equal(Theme.Colors["Accent"][1..], Color("webcam"));
        var picker = (ColorPicker)edge.FindName("Picker");
        Pause(20);
        Assert.True(picker.IsVisible);
        ((TextBox)picker.FindName("Code")).Text = "#FF2E88";
        Assert.Equal("FF2E88", Color("webcam"));
        Wait(() => Saved("webcam").BorderColor == "#FF2E88");
        Assert.Null(Saved("chat").BorderColor);
        if (shots != null) { Lang.Use("pt"); Pause(60); Save(window, shots, "borda_webcam"); Lang.Use("en"); }

        // num card, dentro do estilo dele
        Item(view, "progress").IsChecked = true;
        Pause(20);
        var card = (BorderEditor)look.FindName("Edge");
        Assert.False(edge.IsVisible);
        Press(card, "On");
        Assert.Equal((false, "00FFFFFF"), (new Settings(folder).Data.Stream.StyleOf("progress").Border, ((SolidColorBrush)Drawn("progress").BorderBrush).Color.ToString()[1..]));
        Press(card, "On");
        ((Slider)card.FindName("WidthBar")).Value = 7;
        Assert.Equal(7.0, Drawn("progress").BorderThickness.Left);

        // e a da webcam em todas as áreas
        Item(view, "webcam").IsChecked = true;
        Pause(20);
        // a do aviso segue a do card de conquistas, e o que ele cobre some quando é transparente
        stream.Options.StyleOf("targets").SetBackground(0);
        stream.OptionsChanged();
        Item(view, "alert").IsChecked = true;
        Pause(20);
        Assert.Equal([true, true, true, false, false], preview.All.Select(a => a.Drawing!.Visibility == Visibility.Visible));
        Item(view, "webcam").IsChecked = true;
        Pause(20);
        Assert.All(preview.All, a => Assert.Equal(Visibility.Visible, a.Drawing!.Visibility));
        stream.Options.StyleOf("targets").SetBackground(100);
        ((Button)view.FindName("BorderAll")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pause(30);
        Assert.All(preview.All, a => Assert.Equal((10.0, "FF2E88"), (Drawn(a.Kind).BorderThickness.Left, Color(a.Kind))));
        if (shots != null) { Lang.Use("pt"); Pause(60); Save(window, shots, "borda_todas"); Lang.Use("en"); }
        foreach (var kind in CardStyles.Spaces) stream.Options.Spaces[kind] = CardStyles.DefaultSpace(kind);
        foreach (var kind in CardStyles.Formats.Keys) stream.Options.Styles[kind] = CardStyles.Default(kind);
        stream.OptionsChanged();
        Item(view, "targets").IsChecked = true;
        Pause(20);
    }

    /// <summary>Um modelo muda as áreas e o visual, e sempre dá para voltar ao que havia antes.</summary>
    static void CheckModels(MainWindow window, StreamView view, StreamController stream, string folder, string? shots)
    {
        var previous = (Button)view.FindName("Previous");
        void Pick(string id) { FindAll<Button>(view).Single(b => b.Name == "Model_" + id).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(30); }
        void Back() { previous.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pause(30); }
        string Now() => System.Text.Json.JsonSerializer.Serialize(new Settings(folder).Data.Stream);
        var o = stream.Options;
        StreamLayout.Keep(o, new("game", 200, 100, 960, 540));
        o.StyleOf("targets").SetScheme("neon");
        o.Crown = "pixel";
        stream.OptionsChanged();
        var mine = Now();
        foreach (var id in StreamModels.All)
        {
            Pick(id);
            Assert.NotEqual(mine, Now());
            Assert.Equal(("pixel", true, o.Port), (stream.Options.Crown, stream.Options.Enabled, stream.Options.Port));
            Assert.Equal(id == "retro" ? "score" : "neon", stream.Options.StyleOf("targets").Scheme); // passar pelo Retrô não deixa as cores dele no próximo
            if (shots != null) { Lang.Use("pt"); Pause(80); Save(window, shots, "modelo_" + id); Lang.Use("en"); }
        }
        Assert.True(previous.IsVisible);
        Back();
        Assert.Equal(mine, Now());
        Back(); // de novo desfaz a volta
        Assert.Equal("strip", stream.Options.StyleOf("targets").Format);
        Back();
        // mexer num modelo e escolher outro: o que volta é o modelo mexido
        Pick("retro");
        stream.Options.Turn = 10;
        stream.OptionsChanged();
        Pick("full");
        Assert.Equal((10, new StreamBox("game", 0, 0, 1920, 1080)), (stream.Options.Turn, StreamLayout.Build(stream.Options)[0] with { Scale = 1 }));
        Back();
        Assert.Equal((false, 10), (stream.Options.Wide, stream.Options.Turn));
        Assert.NotNull(new Settings(folder).Data.StreamBefore); // vale também depois de fechar o app
    }

    /// <summary>Esticar, diminuir e mover na prévia, com o mouse e com o teclado.</summary>
    static void CheckDrag(MainWindow window, StreamView view, StreamController stream, string folder, string? shots)
    {
        var o = stream.Options;
        var restore = (Button)view.FindName("Restore");
        var hint = (TextBlock)view.FindName("DragHint");
        var panel = (LayoutPreview)view.FindName("Preview");
        StreamBox Box(string kind) => StreamLayout.Build(o).Single(b => b.Kind == kind);
        LayoutPreview.Area Area(string kind) => panel.All.Single(a => a.Kind == kind);
        void Drag(Point from, double dx, double dy)
        {
            Assert.True(panel.Hold(from));
            panel.DragTo(new(from.X + dx / 2, from.Y + dy / 2));
            panel.DragTo(new(from.X + dx, from.Y + dy));
            panel.Release();
        }
        Assert.False(restore.IsVisible);
        var tip = hint.Text;
        var (card, game) = (Box("targets"), Box("game"));
        var middle = new Point(card.X + card.W / 2.0, card.Y + card.H / 2.0);

        // o meio move, as bordas e os cantos esticam
        Assert.Equal(("targets", Edges.None), (panel.At(middle).Area!.Kind, panel.At(middle).Edges));
        Assert.Equal(Edges.Right, panel.At(new(card.X + card.W - 5, middle.Y)).Edges);
        Assert.Equal(Edges.Left | Edges.Top, panel.At(new(card.X + 5, card.Y + 5)).Edges);
        Assert.Null(panel.At(new(5, 5)).Area);

        // os eventos do mouse, a partir da área, como num arraste de verdade
        var preview = (ItemsControl)panel.FindName("Areas");
        var pointer = panel.PointerAt;
        void Send(RoutedEvent routed, double x, double y)
        {
            panel.PointerAt = _ => new(x, y);
            var target = (UIElement)preview.ItemContainerGenerator.ContainerFromItem(Area("targets"));
            target.RaiseEvent(routed == Mouse.MouseMoveEvent ? new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = routed }
                : new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });
        }
        Send(Mouse.MouseMoveEvent, card.X + 5, middle.Y);
        Assert.Equal(Cursors.SizeWE, preview.Cursor);
        // oito alças do mesmo tamanho na tela; a que está sob o ponteiro cresce, para mostrar onde o clique estica
        var pixel = StreamLayout.Width / panel.ActualWidth;
        var grips = ((Grid)panel.FindName("Handles")).Children.OfType<System.Windows.Shapes.Rectangle>().Where(r => r.Tag is Edges).ToDictionary(r => (Edges)r.Tag);
        Assert.Equal((8, 13.0, 9.0), (grips.Count, Math.Round(grips[Edges.Left].Width / pixel, 1), Math.Round(grips[Edges.Right | Edges.Top].Width / pixel, 1)));
        // a alça pega dos dois lados da borda, até no vão entre duas áreas
        Assert.Equal((Edges.Left, Edges.Left), (panel.At(new(card.X - 5 * pixel, middle.Y)).Edges, panel.At(new(card.X + 5 * pixel, middle.Y)).Edges));
        Assert.Equal("targets", panel.At(new(card.X - 5 * pixel, middle.Y)).Area!.Kind);
        Send(Mouse.MouseMoveEvent, middle.X, middle.Y);
        Assert.Equal(Cursors.SizeAll, preview.Cursor);
        Assert.Equal(9, grips[Edges.Left].Width / pixel, 0.01);
        Send(Mouse.MouseDownEvent, middle.X, middle.Y);
        Send(Mouse.MouseMoveEvent, middle.X, middle.Y - 300);
        Assert.Equal((card.Y - 300, card.Y), (Area("targets").Box.Y, Box("targets").Y));
        Send(Mouse.MouseUpEvent, middle.X, middle.Y - 300);
        Assert.Equal((card.X, card.Y - 300, false), (Box("targets").X, Box("targets").Y, preview.IsMouseCaptured));
        Send(Mouse.MouseMoveEvent, middle.X, middle.Y); // já soltou
        Assert.Equal(card.Y - 300, Area("targets").Box.Y);
        panel.PointerAt = pointer;
        restore.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        // um clique sem arrastar não muda nada
        Drag(middle, 0, 0);
        Assert.False(StreamLayout.IsCustom(o));

        // durante o arraste mostra o tamanho e só vale no OBS ao soltar
        panel.Hold(new(card.X + card.W - 5, middle.Y));
        panel.DragTo(new(card.X + card.W - 305, middle.Y));
        Pause(30);
        Assert.Equal(card.W - 300, Area("targets").Box.W);
        Assert.Contains($"{card.W - 300} × {card.H}", hint.Text);
        Assert.Equal(card.W, Box("targets").W);
        if (shots != null) Save(window, shots, "arrastando");
        panel.Release();
        Assert.Equal(card.W - 300, Box("targets").W);
        Assert.Equal(StreamLayout.Build(o), StreamLayout.Build(new Settings(folder).Data.Stream));
        Pause(30);
        Assert.True(restore.IsVisible);

        // o jogo diminui sem distorcer
        Drag(new(game.X + game.W - 5, game.Y + game.H - 5), -400, -100);
        Assert.Equal((game.W - 400, (game.W - 400) * 9 / 16), (Box("game").W, Box("game").H));

        // teclado: o foco continua na mesma área
        panel.Nudge(Area("targets"), -1, 0, stretch: false);
        panel.Nudge(Area("targets"), 0, -1, stretch: false);
        panel.Nudge(Area("targets"), 1, 0, stretch: true);
        Assert.Equal((card.X - 4, card.Y - 4, card.W - 296), (Box("targets").X, Box("targets").Y, Box("targets").W));
        panel.Nudge(Area("game"), 1, 0, stretch: true);
        Assert.Equal(game.W - 384, Box("game").W);
        Pause(50);
        if (shots != null)
        {
            Save(window, shots, "tamanho_livre");
            Lang.Use("pt");
            window.Width = window.MinWidth;
            FocusManager.SetFocusedElement(window, null);
            Keyboard.ClearFocus();
            Pause(100);
            Save(window, shots, "tamanho_livre_pt");
            Lang.Use("en");
            window.Width = 1360;
        }

        restore.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pause(30);
        Assert.False(restore.IsVisible || StreamLayout.IsCustom(o));
        Assert.Equal(card, Area("targets").Box);
        // a prévia só de leitura não pega o arraste nem o foco
        Assert.False(((LayoutPreview)view.FindName("ObsPreview")).Editable);
        Assert.False(StreamLayout.IsCustom(new Settings(folder).Data.Stream));
        Assert.NotEqual("", tip);
    }

    /// <summary>Formato, fundo e cores do card escolhido na prévia.</summary>
    static void CheckStyle(MainWindow window, StreamView view, StreamController stream, string folder, string? shots)
    {
        var (look, panel) = ((StyleEditor)view.FindName("Look"), (LayoutPreview)view.FindName("Preview"));
        var o = stream.Options;
        T Part<T>(string name) => (T)look.FindName(name);
        void Press(ButtonBase button)
        {
            if (button is ToggleButton toggle) toggle.IsChecked = button is RadioButton || toggle.IsChecked != true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }
        void Pick(string grid, string id) => Press(((UniformGrid)look.FindName(grid)).Children.OfType<RadioButton>().Single(b => (string)b.Tag == id));
        void Select(string kind)
        {
            var box = StreamLayout.Build(o).Single(b => b.Kind == kind);
            panel.Hold(new(box.X + box.W / 2.0, box.Y + box.H / 2.0));
            panel.Release();
        }
        CardStyle Saved(string kind) => new Settings(folder).Data.Stream.StyleOf(kind);
        LayoutPreview.Area Area(string kind) => panel.All.Single(a => a.Kind == kind);

        Select("progress");
        Assert.Equal(("progress", true, false), (look.Kind, Area("progress").Selected, Area("targets").Selected));
        Assert.Equal(["bar", "blocks", "ring", "score"], Part<UniformGrid>("Formats").Children.OfType<RadioButton>().Select(b => (string)b.Tag));
        Pick("Formats", "ring");
        Select("game"); // um espaço não tem estilo: o editor sai
        Pause(20);
        Assert.Equal(("game", false), (view.Kind, look.IsVisible));
        Select("targets");
        Pick("Formats", "plate");
        Assert.Equal(("ring", "plate"), (Saved("progress").Format, Saved("targets").Format));

        Pick("Schemes", "neon");
        Press(Part<RadioButton>("Glass"));
        Assert.Equal(("neon", 55, true, true), (Saved("targets").Scheme, Saved("targets").Opacity, Saved("targets").Outline, Part<CheckBox>("Outline").IsChecked == true));
        Assert.True(Part<UIElement>("OpacityArea").IsVisible);
        Part<Slider>("OpacityBar").Value = 70;
        Assert.Equal("70%", Part<TextBlock>("OpacityText").Text);
        Press(Part<CheckBox>("Outline"));
        Assert.Contains(Lang.T("styleWarnGlass"), Part<TextBlock>("Warning").Text);
        Press(Part<CheckBox>("Outline"));
        Assert.False(Part<UIElement>("Warning").IsVisible);
        Assert.Equal(70, Saved("targets").Opacity);

        // uma cor só, pelo código e pelas barras; várias mudanças seguidas são salvas juntas
        var picker = Part<ColorPicker>("Picker");
        Pause(30);
        Assert.False(picker.IsVisible);
        Press(Part<ToggleButton>("PartName"));
        Pause(30);
        Assert.True(picker.IsVisible);
        ((TextBox)picker.FindName("Code")).Text = "#12"; // ainda digitando
        Assert.Null(o.StyleOf("targets").Name);
        ((TextBox)picker.FindName("Code")).Text = "#00C8FF";
        Assert.Equal("#00C8FF", o.StyleOf("targets").Name);
        ((Slider)picker.FindName("LightBar")).Value = 0;
        ((Slider)picker.FindName("LightBar")).Value = 100; // passar pelo preto não perde o tom
        Assert.Equal("#00C8FF", o.StyleOf("targets").Name);
        Wait(() => Saved("targets").Name == "#00C8FF");
        Assert.DoesNotContain(Part<UniformGrid>("Schemes").Children.OfType<RadioButton>(), b => b.IsChecked == true);
        if (shots != null)
        {
            Lang.Use("pt");
            Pause(100);
            Save(window, shots, "estilo");
            ((ScrollViewer)view.FindName("Scroll")).ScrollToEnd();
            Pause(100);
            Save(window, shots, "opcoes");
            ((ScrollViewer)view.FindName("Scroll")).ScrollToTop();
            Lang.Use("en");
        }

        Press(Part<Button>("All"));
        Assert.Equal(("ring", "neon", "#00C8FF", 70), (Saved("progress").Format, Saved("progress").Scheme, Saved("progress").Name, Saved("progress").Opacity));
        Press(Part<Button>("Reset"));
        Assert.Equal(("panel", "app", null, 100), (Saved("targets").Format, Saved("targets").Scheme, Saved("targets").Name, Saved("targets").Opacity));
        Assert.Equal("neon", Saved("progress").Scheme); // só o card selecionado

        // a grade entra na prévia e só tem um formato
        o.Wall = true;
        stream.OptionsChanged();
        Select("wall");
        Pause(30);
        Assert.Equal((true, "wall", false), (new Settings(folder).Data.Stream.Wall, look.Kind, Part<UIElement>("FormatArea").IsVisible));
        o.Wall = false;
        Select("targets");
        foreach (var kind in CardStyles.Formats.Keys) o.Styles[kind] = CardStyles.Default(kind);
        stream.OptionsChanged();
        Lang.Use("pt"); Lang.Use("en");
    }

    /// <summary>A mesma moldura na prévia do app, para comparar com a página.</summary>
    static void SavePreview(StreamController stream, LayoutPreview preview, string shots, string name)
    {
        preview.Refresh();
        var size = new Size(preview.Width, preview.Height);
        preview.Measure(size);
        preview.Arrange(new(size));
        preview.UpdateLayout();
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(preview);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(image) } };
        using var file = File.Create(Path.Combine(shots, $"obs_{name}_previa.png"));
        png.Save(file);
    }

    /// <summary>Só com CNM_SHOTS e CNM_OBS ("0/4" = a primeira de 4 partes, para rodar ao mesmo tempo): a página da moldura no Edge, o mesmo motor do navegador do OBS.</summary>
    static void RenderOverlay(StreamController stream, Watcher watcher, MainViewModel model, Settings settings, ImageCache images, FakeSite site, string shots, int[] part)
    {
        var turn = 0;
        var edge = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
            .Select(f => Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if (edge == null) return;
        // Página de fora: um fundo que imita o jogo, a moldura por cima e uma imagem lenta, que segura a captura.
        using var stage = new System.Net.HttpListener();
        var root = StreamServer.Address(StreamServerTests.FreePort());
        stage.Prefixes.Add(root);
        stage.Start();
        var hold = new TaskCompletionSource();
        _ = Task.Run(async () =>
        {
            while (stage.IsListening)
            {
                System.Net.HttpListenerContext context;
                try { context = await stage.GetContextAsync(); } catch { return; }
                _ = Task.Run(async () =>
                {
                    if (context.Request.Url!.AbsolutePath != "/") await hold.Task;
                    else
                    {
                        context.Response.ContentType = "text/html";
                        await context.Response.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(
                            $"<body style='margin:0;background:linear-gradient(135deg,#2f6f5e,#6a4fa3)'><iframe src='{stream.Address}' style='border:0;width:100vw;height:100vh;position:absolute'></iframe><img src='lenta.png' width=1 height=1>"));
                    }
                    context.Response.Close();
                });
            }
        });
        var preview = new LayoutPreview { Width = 960, Height = 540 };
        preview.Attach(stream, new CardPainter(stream, images));
        void Shot(string name, bool alert = false, (int, int)? window = null, int wait = 1300, params Action[] steps)
        {
            if (turn++ % part[1] != part[0]) return;
            hold = new();
            var (width, height) = window ?? (StreamLayout.Width, StreamLayout.Height);
            var connected = stream.Server.Connections;
            using var profile = new TempFolder();
            var start = new System.Diagnostics.ProcessStartInfo(edge) { UseShellExecute = false, RedirectStandardError = true };
            foreach (var a in new[] { "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run", $"--window-size={width},{height}",
                         $"--user-data-dir={profile.Path}", $"--screenshot={Path.Combine(shots, $"obs_{name}.png")}", root }) start.ArgumentList.Add(a);
            using var process = System.Diagnostics.Process.Start(start)!;
            process.ErrorDataReceived += (_, _) => { };
            process.BeginErrorReadLine();
            Assert.True(Pump(() => stream.Server.Connections > connected, 10000), "a página não conectou");
            Pause(200);
            if (alert) stream.TestAlert();
            preview.Selected = alert ? "alert" : "";
            if (steps.Length == 0 && window == null) SavePreview(stream, preview, shots, name);
            foreach (var step in steps) { step(); Pause(2000); }
            Pause(wait);
            hold.SetResult();
            Pump(() => process.HasExited, 15000);
            if (!process.HasExited) process.Kill(true);
        }
        var (background, language) = (settings.Data.Background, Lang.Current);
        settings.Data.Background = "black";
        Theme.Sync();
        Lang.Use("pt");
        var o = stream.Options;
        void Set(bool wide, bool chat) { (o.Wide, o.Chat) = (wide, chat); stream.OptionsChanged(); }
        site.Games[1][7]["DateEarnedHardcore"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        _ = watcher.RefreshAsync();
        Pause(300);
        model.ToggleHunt(model.Rows.First(i => i.Id == 6));
        Set(true, true); Shot("169_chat"); Shot("janela_larga", window: (2554, 1278)); Shot("janela_alta", window: (1300, 1100)); Shot("169_chat_aviso", alert: true);
        // sozinho: 5 s; mais de um: 3 s cada, com o contador. Cada passo espera 2 s.
        void Real() => stream.Server.Alert(System.Text.Json.JsonSerializer.Serialize(new { title = "De verdade", heading = "Conquista desbloqueada", description = "Não pode sumir por causa do teste", points = "5 pontos", rarity = "", badge = "", test = false, reset = false }));
        Shot("sozinho_4s", wait: 2000, steps: [() => stream.TestAlert()]);
        foreach (var ms in new[] { 2450, 2550, 2650, 2750 }) Shot("saindo_" + ms, wait: ms, steps: [() => stream.TestAlert()]);
        Shot("sozinho_6s", wait: 3700, steps: [() => stream.TestAlert()]);
        Shot("varias_1", wait: 100, steps: [() => stream.TestAlert(3)]);
        Shot("varias_2", wait: 2400, steps: [() => stream.TestAlert(3)]);
        Shot("varias_fim", wait: 7900, steps: [() => stream.TestAlert(3)]);
        Shot("chegou_outra", wait: 100, steps: [Real, Real]); // a primeira encurta: aos 3 s entra a segunda
        // apertar de novo recomeça, sem fila; um aviso de verdade não some por causa do teste
        Shot("teste_recomecou", wait: 1700, steps: [() => stream.TestAlert(3), () => stream.TestAlert()]);
        Shot("teste_sem_fila", wait: 3900, steps: [() => stream.TestAlert(3), () => stream.TestAlert()]);
        Shot("verdadeira_fica", wait: 100, steps: [Real, () => stream.TestAlert(3)]);
        Set(false, true); Shot("varias_43", wait: 100, steps: [() => stream.TestAlert(3)]);
        Set(true, true);
        Set(true, false); Shot("169");
        o.Recent = true;
        Set(true, false); Shot("169_recentes"); Shot("169_recentes_aviso", alert: true);
        Set(true, true); Shot("169_chat_recentes");
        o.Wall = true;
        Set(false, true); Shot("43_chat_recentes_grade");
        Set(false, false); Shot("43_recentes_grade");
        (o.Wall, o.Recent) = (false, false);
        foreach (var corners in new[] { "square", "rounder" })
        {
            o.Corners = corners;
            Set(true, true); Shot("cantos_" + corners); Shot("cantos_" + corners + "_aviso", alert: true);
        }
        o.StyleOf("targets").Format = "plate";
        Set(true, true); Shot("cantos_rounder_placa");
        o.StyleOf("targets").Format = "pill";
        Set(true, true); Shot("cantos_rounder_selo");
        o.StyleOf("targets").Format = "panel";
        // perdíveis: a caçada com a etiqueta, inteira e sem espaço (só o triângulo), e a contagem
        var (hunted, slots) = (model.Locked.First(i => i.IsHunting), (o.ShowNext, o.ShowMissable));
        model.ToggleHunt(model.Locked.First(i => i.Id == 3));
        (o.ShowNext, o.ShowMissable) = (false, false);
        foreach (var format in new[] { "panel", "arcade", "strip" })
        {
            o.StyleOf("targets").Format = format;
            Set(true, true); Shot("perdivel_cacada_" + format); Set(false, true); Shot("perdivel_cacada_43_" + format); Set(false, false); Shot("perdivel_cacada_empe_" + format);
        }
        o.StyleOf("targets").Format = "panel";
        model.ToggleHunt(model.Locked.First(i => i.Id == 3));
        (o.ShowNext, o.ShowMissable) = (false, true);
        Set(true, true); Shot("perdivel_conta"); Set(false, true); Shot("perdivel_conta_43");
        (o.ShowNext, o.ShowMissable) = slots;
        model.ToggleHunt(model.Locked.First(i => i.Id == hunted.Id));
        // camadas: a webcam por cima dos cards, e o jogo por cima de tudo
        void Layer(params string[] order) { StreamLayout.Move(o, "game", true); o.Layout!.Order = [.. order]; }
        Set(true, true); Put("webcam", 1000, 780, 424, 238); Layer("game", "chat", "progress", "targets", "webcam"); Set(true, true); Shot("camada_webcam"); Shot("camada_webcam_aviso", alert: true);
        Put("chat", 1200, 700, 500, 330); Layer("game", "progress", "targets", "webcam", "chat"); Set(true, true); Shot("camada_dois_buracos");
        Put("targets", 200, 600, 900, 300); Layer("progress", "targets", "game", "webcam", "chat"); Set(true, true); Shot("camada_jogo");
        Put("progress", 500, 560, 500, 160); Layer("game", "targets", "progress", "webcam", "chat"); Set(true, true); Shot("camada_cards");
        StreamLayout.Reset(o);
        // modular: qualquer área pode sair
        void Without(params string[] kinds) { foreach (var kind in new[] { "game", "webcam", "chat", "progress", "targets" }) o.Set(kind, !kinds.Contains(kind)); }
        Without("progress"); Set(true, true); Shot("sem_progresso"); Shot("sem_progresso_aviso", alert: true);
        Without("targets"); Set(true, true); Shot("sem_conquistas"); Set(false, true); Shot("sem_conquistas_43_aviso", alert: true);
        Without("progress", "targets"); Set(true, true); Shot("sem_cards_aviso", alert: true); Set(false, true); Shot("sem_cards_43_aviso", alert: true);
        Without("game"); Set(true, true); Shot("sem_jogo"); o.FullMastery = o.MasteryOnGame = true; Shot("sem_jogo_masterizacao", wait: 2600, steps: [() => stream.TestMastery()]); o.FullMastery = o.MasteryOnGame = false;
        Without("game", "webcam", "progress", "targets"); Set(true, false); Shot("sem_nada"); Shot("sem_nada_masterizacao", wait: 1200, steps: [() => stream.TestMastery()]);
        Without();
        // bordas: sem, grossa e colorida em tudo, e só no jogo
        (o.SpaceOf("webcam").Border, o.SpaceOf("chat").Border) = (false, false);
        Set(true, true); Shot("borda_sem");
        IBorder[] edges = [.. CardStyles.Spaces.Select(o.SpaceOf), .. CardStyles.Formats.Keys.Select(o.StyleOf)];
        foreach (var one in edges) (one.Border, one.BorderWidth, one.BorderColor) = (true, 14, "#FF2E88");
        o.Wall = true;
        Set(true, true); Shot("borda_grossa"); Shot("borda_grossa_aviso", alert: true);
        Set(false, true); Shot("borda_grossa_43");
        o.Wall = false;
        foreach (var one in edges) (one.BorderWidth, one.BorderColor) = (0, "accent");
        Set(true, true); Shot("borda_destaque"); Shot("borda_destaque_aviso", alert: true);
        foreach (var one in edges) one.BorderColor = null;
        o.SpaceOf("game").Border = false;
        o.Corners = "round";
        Set(false, true); Shot("43_chat"); Shot("43_chat_aviso", alert: true);
        Set(false, false); Shot("43"); 
        // webcam 4:3 e o card alternando a cada 8 segundos
        (o.WebcamWide, o.ShowLast) = (false, true);
        Set(false, true); Shot("43_chat_cam43"); o.Turn = 3; stream.OptionsChanged(); Shot("43_chat_cam43_segunda", wait: 4000); o.Turn = 5; o.Opacity = 50;
        Set(false, false); Shot("43_opacidade50"); Shot("43_opacidade50_aviso", alert: true);
        void All(int opacity) { o.Opacity = opacity; foreach (var s in o.Styles.Values) (s.Opacity, s.Outline) = (opacity, opacity < 70); }
        All(0);
        Set(true, true); Shot("169_opacidade0");
        All(100);
        (o.ShowNext, o.ShowMissable, o.ShowHunting) = (false, false, false);
        Set(true, true); Shot("169_chat_so_ultima");
        (o.WebcamWide, o.ShowLast, o.ShowNext, o.ShowMissable, o.ShowHunting) = (true, false, true, true, true);
        // tamanho livre: cards maiores, menores, por cima do jogo e na vertical
        void Put(string kind, int x, int y, int w, int h) => StreamLayout.Keep(o, new(kind, x, y, w, h));
        Put("game", 24, 24, 1424, 801); Put("progress", 24, 849, 260, 100); Put("targets", 24, 961, 340, 110);
        Set(true, true); Shot("livre_pequenos"); Shot("livre_pequenos_aviso", alert: true);
        Put("game", 0, 0, 1920, 1080); Put("progress", 60, 60, 700, 380); Put("targets", 60, 500, 1500, 520); Put("webcam", 1560, 40, 320, 180); Put("chat", 1600, 240, 280, 500);
        Set(true, true); Shot("livre_por_cima"); Shot("livre_por_cima_aviso", alert: true);
        Put("game", 500, 24, 1392, 783); Put("targets", 24, 24, 440, 700); Put("progress", 24, 748, 440, 300); Put("webcam", 500, 831, 384, 216); Put("chat", 908, 831, 984, 225);
        Set(true, true); Shot("livre_vertical"); Shot("livre_vertical_aviso", alert: true);
        StreamLayout.Reset(o);
        // cada formato: no rodapé, na lateral e em pé, com cores e fundos diferentes
        void Look(string kind, string format, string scheme, int opacity)
        {
            var s = o.StyleOf(kind);
            s.Format = format;
            s.SetScheme(scheme);
            s.SetBackground(opacity);
        }
        var looks = new[] { ("strip", "app", 100, "blocks"), ("pill", "neon", 55, "ring"), ("poster", "ruby", 100, "score"), ("plate", "score", 100, "blocks"), ("arcade", "phosphor", 100, "ring"), ("panel", "cartridge", 55, "bar") };
        foreach (var (format, scheme, opacity, progress) in looks)
        {
            Look("targets", format, scheme, opacity);
            Look("progress", progress, scheme, opacity);
            Set(true, true); Shot("estilo_rodape_" + format);
            Set(false, true); Shot("estilo_lateral_" + format);
            Set(false, false); Shot("estilo_empe_" + format);
        }
        o.Wall = true;
        Look("wall", "grid", "app", 100);
        Set(false, true); Shot("grade_43");
        Set(true, true); Shot("grade_169");
        // jogo em tela cheia e tudo transparente; o aviso segue o estilo
        foreach (var (format, scheme) in new[] { ("panel", "app"), ("arcade", "amber"), ("plate", "score") })
        {
            Look("targets", format, scheme, 0); Look("progress", "score", scheme, 0); Look("wall", "grid", scheme, 0);
            Put("game", 0, 0, 1920, 1080); Put("progress", 40, 40, 460, 150); Put("targets", 40, 840, 800, 200); Put("wall", 1420, 820, 460, 220); Put("webcam", 1560, 40, 320, 180); Put("chat", 1600, 260, 280, 420);
            Set(true, true); Shot("transparente_" + format); Shot("transparente_" + format + "_aviso", alert: true);
            StreamLayout.Reset(o);
        }
        Look("targets", "arcade", "phosphor", 100); Set(false, true); Shot("aviso_arcade", alert: true);
        Look("targets", "plate", "score", 100); Set(true, true); Shot("aviso_placa", alert: true);
        o.Wall = false;
        foreach (var kind in CardStyles.Formats.Keys) o.Styles[kind] = CardStyles.Default(kind);
        // textos longos: usam o espaço que houver, sem encostar nos pontinhos
        site.Games[1][3]["Title"] = "First Steps on the Long Road to the Capital";
        site.Games[1][3]["Description"] = "Clear your first area. Every other achievement requires Normal difficulty or higher, without using any continues or the easy mode from the options menu";
        _ = watcher.RefreshAsync();
        Pause(300);
        Put("targets", 1472, 286, 424, 260); Put("chat", 1472, 570, 424, 486);
        Set(true, true); Shot("texto_lateral"); Shot("texto_lateral_aviso", alert: true);
        Put("targets", 1472, 286, 424, 420);
        Set(true, true); Shot("texto_vertical");
        StreamLayout.Reset(o);
        Set(true, true); Shot("texto_169");
        Set(false, true); Shot("texto_43");
        Set(true, false); Shot("texto_sem_chat");
        // a mesma página numa fonte de 1440p
        Set(true, true); Shot("1440_169_chat", window: (2560, 1440));
        Set(false, true); Shot("1440_43_chat", window: (2560, 1440)); Shot("1440_43_chat_aviso", alert: true, window: (2560, 1440));
        Set(true, true);
        // jogo com muitas conquistas: a grade e os blocos continuam cabendo
        site.Games[1].AddRange(Enumerable.Range(100, 122).Select(i => FakeSite.Item(i, hardcore: i % 3 == 0 ? "2026-01-01 10:00:00" : null)));
        _ = watcher.RefreshAsync();
        Pause(500);
        o.Wall = true;
        o.StyleOf("progress").Format = "blocks";
        Set(true, true); Shot("muitas_169");
        Set(false, true); Shot("muitas_43");
        o.Wall = false;
        o.StyleOf("progress").Format = "bar";
        // masterização: moldura dourada em cada layout e em tela cheia, com muitas e com poucas conquistas
        // com o ícone do jogo, como nos jogos de verdade
        void WithIcon(bool full) => stream.Server.Alert(System.Text.Json.JsonSerializer.Serialize(new { mastery = true, full, heading = "Set masterizado", shout = "Masterizado!", title = "The Legend of the Long Title: A Journey to the End", text = "64 conquistas", points = "640 pontos", icon = "/img/Badge/00136.png", badges = Enumerable.Repeat("/img/Badge/00136.png", full ? 64 : 0) }));
        Set(true, true); Shot("mestre_icone", wait: 2200, steps: [() => WithIcon(false)]); Shot("mestre_icone_cheia", wait: 2600, steps: [() => WithIcon(true)]);
        Set(false, true); Shot("mestre_icone_43", wait: 2200, steps: [() => WithIcon(false)]);
        // só sobre o jogo: 16:9, 4:3, com muitas conquistas e com a webcam por cima dele
        (o.FullMastery, o.MasteryOnGame) = (true, true);
        Set(true, true); Shot("jogo_169", wait: 2600, steps: [stream.TestMastery]);
        Set(false, true); Shot("jogo_43", wait: 2600, steps: [stream.TestMastery]);
        Set(true, true); Put("game", 0, 0, 1920, 1080); Put("webcam", 1540, 40, 340, 191); Put("chat", 1540, 620, 340, 420); Put("progress", 40, 900, 420, 140); Put("targets", 480, 900, 640, 140);
        Set(true, true); Shot("jogo_webcam", wait: 2600, steps: [stream.TestMastery]); StreamLayout.Reset(o);
        Set(true, true); Put("game", 24, 24, 960, 540); Set(true, true); Shot("jogo_pequeno", wait: 2600, steps: [stream.TestMastery]); StreamLayout.Reset(o);
        (o.FullMastery, o.MasteryOnGame) = (false, false);
        void Golden(string name, int ms, bool full = false) { o.FullMastery = full; Shot("mestre_" + name, wait: ms - 2000, steps: [stream.TestMastery]); }
        o.StyleOf("targets").Format = "panel";
        Set(true, true); Golden("moldura_meio", 2000); Golden("moldura_fim", 4200); Golden("moldura_acabou", 8700); Golden("cheia_130", 4600, full: true);
        Set(false, true); Golden("moldura_43", 4200);
        o.StyleOf("targets").SetBackground(0);
        o.Corners = "square"; Set(false, false); Golden("moldura_reta", 4200); o.Corners = "round";
        o.StyleOf("targets").SetBackground(100);
        site.Games[1] = Enumerable.Range(1, 8).Select(i => FakeSite.Item(i, title: i == 3 ? "Fim da jornada" : $"Conquista {i}", points: 25, awarded: i == 3 ? 1 : 40, hardcore: $"2026-12-{10 + i} 12:00:00")).ToList();
        _ = watcher.RefreshAsync();
        Pause(500);
        Set(true, true); Golden("cheia_8", 4600, full: true); Golden("cheia_meio", 2000, full: true); Shot("mestre_depois_169");
        Set(false, true); Shot("mestre_depois_43");
        Set(false, false); Shot("mestre_depois_empe");
        Put("targets", 1424, 480, 472, 340); Set(false, false); Shot("mestre_depois_apertado"); StreamLayout.Reset(o);
        site.Games[1][2]["Title"] = "First Steps on the Long Road to the Capital of the World";
        _ = watcher.RefreshAsync();
        Pause(400);
        Set(true, true); Shot("mestre_depois_longo");
        Set(false, true); Shot("mestre_depois_longo_43");
        Set(true, true); Put("targets", 428, 849, 720, 207); Set(true, true); Shot("mestre_depois_longo_720"); StreamLayout.Reset(o);
        foreach (var crown in Crowns.All.Keys) { o.Crown = crown; Set(true, true); Golden("coroa_" + crown, 4200); }
        foreach (var kind in new[] { "progress", "targets" }) o.StyleOf(kind).SetScheme("sky");
        foreach (var crown in Crowns.All.Keys) { o.Crown = crown; Set(true, true); Shot("mestre_claro_" + crown); }
        o.Crown = Crowns.Default;
        Set(true, true); Shot("mestre_depois_claro");
        settings.Data.Background = background;
        Theme.Sync();
        Lang.Use(language);
    }

    static void CheckSettings(MainWindow window, MainViewModel model, Settings settings, string folder, string? shots)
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
        options.Close();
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
