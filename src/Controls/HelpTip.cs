using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace CasualNoMore;

/// <summary>
/// O "?" ao lado de um título: guarda uma explicação que não precisa ficar na tela. Aparece com o mouse em cima ou com o foco do teclado.
/// Um clique a deixa aberta, mesmo indo para outro programa (o OBS, por exemplo), até outro clique ou Esc.
/// </summary>
public sealed class HelpTip : Button
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(HelpTip),
        new("", (d, _) => ((HelpTip)d).TextChanged()));
    public static readonly DependencyProperty AttentionProperty = DependencyProperty.Register(nameof(Attention), typeof(bool), typeof(HelpTip));
    public static readonly DependencyProperty PinnedProperty = DependencyProperty.Register(nameof(Pinned), typeof(bool), typeof(HelpTip));

    /// <summary>Vazio = sem o "?".</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    /// <summary>Destacado: a explicação vale para o que está escolhido agora.</summary>
    public bool Attention { get => (bool)GetValue(AttentionProperty); set => SetValue(AttentionProperty, value); }
    /// <summary>Aberto por clique.</summary>
    public bool Pinned { get => (bool)GetValue(PinnedProperty); private set => SetValue(PinnedProperty, value); }
    public bool IsOpen => _popup.IsOpen;

    /// <summary>Os testes abrem as dicas sem que elas apareçam na tela da pessoa.</summary>
    internal static bool Invisible;

    readonly Popup _popup = new() { AllowsTransparency = true, StaysOpen = true, Placement = PlacementMode.Bottom, HorizontalOffset = -14, VerticalOffset = 2 };
    readonly DispatcherTimer _wait = new() { Interval = TimeSpan.FromMilliseconds(200) };
    Window? _window; // enquanto está aberta

    public HelpTip()
    {
        SetResourceReference(AutomationProperties.NameProperty, "T_help");
        _popup.PlacementTarget = this;
        _wait.Tick += (_, _) => Open();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Close(); };
        Unloaded += (_, _) => Close();
        TextChanged();
    }

    void TextChanged()
    {
        Visibility = string.IsNullOrEmpty(Text) ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(this, Text ?? "");
        if (IsOpen) _popup.Child = Bubble(); // o idioma mudou com ela aberta
    }

    /// <summary>O balão, com a mesma aparência das outras dicas.</summary>
    internal FrameworkElement Bubble()
    {
        var bubble = new ContentControl { Content = Text, Focusable = false, IsTabStop = false, Opacity = Invisible ? 0 : 1 };
        bubble.SetResourceReference(StyleProperty, "Bubble");
        bubble.MouseLeftButtonDown += (_, e) => { Close(); e.Handled = true; };
        return bubble;
    }

    void Open()
    {
        _wait.Stop();
        if (IsOpen || !IsVisible) return;
        _popup.PopupAnimation = SystemParameters.ClientAreaAnimation ? PopupAnimation.Fade : PopupAnimation.None;
        _popup.Child = Bubble();
        _popup.IsOpen = true;
        _window = Window.GetWindow(this);
        if (_window == null) return;
        _window.PreviewMouseDown += Pressed;
        _window.PreviewMouseWheel += Moved;
        _window.PreviewKeyDown += Key_Down;
        _window.LocationChanged += Moved;
        _window.SizeChanged += Moved;
        _window.StateChanged += Moved;
        _window.Deactivated += Left;
    }

    internal void Close()
    {
        _wait.Stop();
        Pinned = false;
        _popup.IsOpen = false;
        if (_window == null) return;
        _window.PreviewMouseDown -= Pressed;
        _window.PreviewMouseWheel -= Moved;
        _window.PreviewKeyDown -= Key_Down;
        _window.LocationChanged -= Moved;
        _window.SizeChanged -= Moved;
        _window.StateChanged -= Moved;
        _window.Deactivated -= Left;
        _window = null;
    }

    void Pressed(object sender, MouseButtonEventArgs e) { if (!IsMouseOver) Close(); }
    void Moved(object? sender, EventArgs e) => Close(); // o balão não acompanharia o "?"
    void Left(object? sender, EventArgs e) { if (!Pinned) Close(); }

    void Key_Down(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true; // fecha só a dica, e não a tela
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _wait.Start();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _wait.Stop();
        if (!Pinned) Close();
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) Open();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (!Pinned) Close();
    }

    protected override void OnClick()
    {
        base.OnClick();
        Press();
    }

    /// <summary>Fixa aberta; de novo, fecha.</summary>
    internal void Press()
    {
        if (Pinned) { Close(); return; }
        Open();
        Pinned = IsOpen;
    }
}
