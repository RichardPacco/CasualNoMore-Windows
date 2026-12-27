using System.Diagnostics;
using System.Windows;

namespace CasualNoMore;

public partial class LoginWindow : Window
{
    readonly Settings _settings;
    readonly HttpMessageHandler? _handler;

    public string Username { get; private set; } = "";
    public string Key { get; private set; } = "";

    public LoginWindow(Settings settings, string? message, HttpMessageHandler? handler = null)
    {
        (_settings, _handler) = (settings, handler);
        InitializeComponent();
        Theme.Attach(this);
        UserBox.Text = settings.Data.Username;
        if (message != null) Show(() => Lang.T(message));
        Languages.Settings = settings;
        Lang.Changed += ShowMessage;
        Closed += (_, _) => Lang.Changed -= ShowMessage;
        Loaded += (_, _) => { if (UserBox.Text == "") UserBox.Focus(); else KeyBox.Focus(); };
    }

    Func<string> _message = () => "";

    void Show(Func<string> message)
    {
        _message = message;
        ShowMessage();
    }

    void ShowMessage() => Message.Text = _message();

    async void Enter_Click(object sender, RoutedEventArgs e)
    {
        if (await TryLoginAsync() && IsVisible) DialogResult = true;
    }

    internal async Task<bool> TryLoginAsync()
    {
        var (user, key) = (UserBox.Text.Trim(), KeyBox.Password.Trim());
        if (user == "" || key == "")
        {
            Show(() => Lang.T("fillBoth"));
            return false;
        }
        Enter.IsEnabled = false;
        Show(() => Lang.T("checking"));
        try
        {
            using var api = new ApiClient(user, key, _handler);
            await api.ProfileAsync();
        }
        catch (ApiException error)
        {
            Show(() => error.Message);
            return false;
        }
        finally { Enter.IsEnabled = true; }
        (Username, Key) = (user, key);
        _settings.Data.Username = user;
        _settings.Key = Remember.IsChecked == true ? key : null;
        _settings.Save();
        return true;
    }

    void Help_Click(object sender, RoutedEventArgs e)
    {
        var open = Help.Visibility != Visibility.Visible;
        Help.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        Arrow.Angle = open ? 90 : 0;
    }

    void Link_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(ApiClient.SiteUrl + "/settings") { UseShellExecute = true });
}
