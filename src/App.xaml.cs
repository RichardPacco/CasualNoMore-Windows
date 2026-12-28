using System.Windows;

namespace CasualNoMore;

public partial class App : Application
{
    Settings _settings = null!;
    ImageCache _images = null!;

    /// <summary>Os testes só querem os recursos visuais: o WPF chama OnStartup sozinho ao criar o App.</summary>
    internal static bool SkipStartup;

    // O WPF espera um segundo para mostrar uma dica: é tempo demais para quem parou o mouse para ler.
    static App() => System.Windows.Controls.ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(400));

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (SkipStartup) return;
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(Lang.T("errUnexpected", args.Exception.GetType().Name), "CasualNoMore");
            args.Handled = true;
            if (Windows.Count == 0) Shutdown(1);
        };
        // --dados <pasta>: usa outra pasta de dados (teste ou uso portátil).
        string folder;
        if (e.Args is ["--dados", var custom]) folder = Path.GetFullPath(custom);
        else
        {
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            folder = Path.Combine(roaming, "CasualNoMore");
            Settings.MoveOldFolder(Path.Combine(roaming, "RAWatcher"), folder);
        }
        (_settings, _images) = Load(folder);
        if (_settings.Key is { } key) OpenMain(_settings.Data.Username, key);
        else AskLogin();
    }

    static (Settings, ImageCache) Load(string folder)
    {
        var settings = new Settings(folder);
        Lang.Use(settings.Data.Language ?? Lang.OfWindows);
        Theme.Use(settings.Data);
        return (settings, new(Path.Combine(folder, "desktop_images")));
    }

    /// <summary>Limpar o app: apaga o que estava salvo e carrega tudo de novo, como na primeira vez.</summary>
    internal static async Task<(Settings Settings, ImageCache Images, bool Clean)> StartOverAsync(Settings settings, ImageCache images)
    {
        images.Close();
        var clean = await settings.EraseAsync();
        var (fresh, empty) = Load(settings.Folder);
        return (fresh, empty, clean);
    }

    async void StartOver()
    {
        (_settings, _images, var clean) = await StartOverAsync(_settings, _images);
        AskLogin(clean ? null : "resetFailed");
    }

    void AskLogin(string? message = null)
    {
        var login = new LoginWindow(_settings, message);
        if (login.ShowDialog() == true) OpenMain(login.Username, login.Key);
        else Shutdown();
    }

    void OpenMain(string username, string key)
    {
        var api = new ApiClient(username, key);
        var watcher = new Watcher(api, _settings.Data);
        var window = new MainWindow(watcher, _settings, _images);
        var (relogin, reset) = (false, false);
        string? reason = null;
        window.LogoutRequested += message =>
        {
            (relogin, reason) = (true, message);
            _settings.Key = null;
            _settings.Save();
            window.Close();
        };
        window.ResetRequested += () =>
        {
            reset = true;
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            api.Dispose();
            watcher.Api.Dispose(); // outro, se trocou de usuário
            if (reset) Dispatcher.BeginInvoke(StartOver); // só depois de fechar: a janela ainda salva ao sair
            else if (!relogin) Shutdown();
            else Dispatcher.BeginInvoke(() => AskLogin(reason));
        };
        window.Show();
    }
}
