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
        _settings = new(folder);
        Lang.Use(_settings.Data.Language);
        Theme.Use(_settings.Data);
        _images = new(Path.Combine(folder, "desktop_images"));
        if (_settings.Key is { } key) OpenMain(_settings.Data.Username, key);
        else AskLogin();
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
        var window = new MainWindow(new Watcher(api, _settings.Data), _settings, _images);
        var relogin = false;
        string? reason = null;
        window.LogoutRequested += message =>
        {
            (relogin, reason) = (true, message);
            _settings.Key = null;
            _settings.Save();
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            api.Dispose();
            if (!relogin) Shutdown();
            else Dispatcher.BeginInvoke(() => AskLogin(reason));
        };
        window.Show();
    }
}
