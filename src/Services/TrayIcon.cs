using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CasualNoMore;

/// <summary>O ícone ao lado do relógio. Os testes usam um de mentira: o de verdade apareceria para a pessoa.</summary>
public interface ITray : IDisposable
{
    /// <summary>A pessoa clicou no ícone, no aviso ou em Abrir.</summary>
    event Action? Opened;
    event Action? Exited;
    /// <summary>Falso se o Windows não o aceitou: aí a janela não pode sumir.</summary>
    bool Show(string tip);
    void Hide();
    /// <summary>Um aviso do Windows, sem som: o da conquista é o do app.</summary>
    void Say(string text);
}

public sealed class TrayIcon : ITray
{
    const int Callback = 0x8001, Select = 0x400, KeySelect = 0x401, BalloonClick = 0x405, ContextMenu = 0x7B;
    readonly HwndSource _window;
    readonly nint _icon;
    readonly int _restarted = RegisterWindowMessage("TaskbarCreated");
    string _tip = "";
    bool _shown;

    public event Action? Opened, Exited;

    public TrayIcon()
    {
        // uma janela que nunca aparece, só para receber os cliques. Não pode ser das que só trocam mensagens: elas não ouvem o aviso de que o Explorer reiniciou
        _window = new(new HwndSourceParameters("CasualNoMore.Tray") { WindowStyle = 0, Width = 0, Height = 0 });
        _window.AddHook(OnMessage);
        var size = GetSystemMetrics(49); // a do ícone pequeno, que muda com a escala da tela
        if (Environment.ProcessPath is not { } program || PrivateExtractIcons(program, 0, size, size, out _icon, out _, 1, 0) != 1) _icon = 0;
    }

    Data Make(int flags) => new() { Size = Marshal.SizeOf<Data>(), Window = _window.Handle, Id = 1, Flags = flags, Callback = Callback, Icon = _icon, Tip = _tip, Info = "", InfoTitle = "", Version = 4 };

    public bool Show(string tip)
    {
        _tip = tip;
        var data = Make(1 | 2 | 4 | 0x80); // mensagem, ícone, dica e a dica padrão
        // o Windows dá o mesmo aviso quando só a escala da tela mudou: aí o ícone ainda está lá, e pô-lo de novo falha
        if (_shown = _icon != 0 && (Shell_NotifyIcon(0, ref data) || Shell_NotifyIcon(1, ref data))) Shell_NotifyIcon(4, ref data);
        return _shown;
    }

    public void Hide()
    {
        if (!_shown) return;
        _shown = false;
        var data = Make(0);
        Shell_NotifyIcon(2, ref data);
    }

    public void Say(string text)
    {
        if (!_shown) return;
        var data = Make(0x10);
        (data.InfoTitle, data.Info, data.InfoFlags) = ("CasualNoMore", text.Length > 255 ? text[..254] + "…" : text, 0x10);
        Shell_NotifyIcon(1, ref data);
    }

    nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == _restarted && _shown) Show(_tip); // o Explorer reiniciou e pode ter perdido o ícone: sem isto, não haveria como voltar ao app
        if (message != Callback) return 0;
        handled = true;
        switch ((int)(lParam & 0xFFFF))
        {
            case Select or KeySelect or BalloonClick: Opened?.Invoke(); break;
            case ContextMenu: ShowMenu((short)(wParam & 0xFFFF), (short)(wParam >> 16 & 0xFFFF)); break;
        }
        return 0;
    }

    void ShowMenu(int x, int y)
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, 1, Lang.T("trayOpen"));
        AppendMenu(menu, 0, 2, Lang.T("trayExit"));
        SetMenuDefaultItem(menu, 1, 0);
        SetForegroundWindow(_window.Handle); // senão, o menu não fecharia ao clicar fora dele
        var chosen = TrackPopupMenuEx(menu, 0x100 | 0x2, x, y, _window.Handle, 0);
        DestroyMenu(menu);
        if (chosen == 1) Opened?.Invoke(); else if (chosen == 2) Exited?.Invoke();
    }

    public void Dispose()
    {
        Hide();
        _window.Dispose();
        if (_icon != 0) DestroyIcon(_icon);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Data
    {
        public int Size; public nint Window; public int Id, Flags, Callback; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int action, ref Data data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)] static extern int PrivateExtractIcons(string file, int index, int width, int height, out nint icon, out int id, int count, int flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(nint menu, int flags, nint id, string text);
    [DllImport("user32.dll")] static extern bool SetMenuDefaultItem(nint menu, int item, int byPosition);
    [DllImport("user32.dll")] static extern int TrackPopupMenuEx(nint menu, int flags, int x, int y, nint window, nint area);
    [DllImport("user32.dll")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
}
