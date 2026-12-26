using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Modo streamer, dentro da janela principal: liga a moldura e escolhe como ela fica. Tudo vale na hora no OBS.</summary>
public partial class StreamPanel : UserControl
{
    StreamController _stream = null!; // Attach, logo depois de criar a janela

    /// <summary>Clicaram no X.</summary>
    public event Action? CloseRequested;

    /// <summary>Uma área da prévia.</summary>
    public sealed record Area(StreamBox Box, string Label, Brush Fill, Brush Ink);

    public StreamPanel() => InitializeComponent();

    public void Attach(StreamController stream)
    {
        _stream = stream;
        Refresh();
        Theme.Changed += Refresh;
        Lang.Changed += Refresh;
    }

    /// <summary>A janela fechou: para de acompanhar o tema e o idioma.</summary>
    public void Detach()
    {
        Theme.Changed -= Refresh;
        Lang.Changed -= Refresh;
    }

    void Refresh()
    {
        var o = _stream.Options;
        (Wide.IsChecked, Tall.IsChecked) = (o.Wide, !o.Wide);
        (Full.IsChecked, Quad.IsChecked) = (o.Resolution != 1440, o.Resolution == 1440);
        (CamOff.IsChecked, CamWide.IsChecked, CamTall.IsChecked) = (!o.Webcam, o.Webcam && o.WebcamWide, o.Webcam && !o.WebcamWide);
        (CamTop.IsChecked, CamBottom.IsChecked) = (!o.WebcamAtBottom, o.WebcamAtBottom);
        CamPlace.Visibility = o.Webcam ? Visibility.Visible : Visibility.Hidden;
        (ShowNext.IsChecked, ShowMissable.IsChecked, ShowHunting.IsChecked, ShowLast.IsChecked) = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        foreach (var button in new[] { Turn3, Turn5, Turn10 }) button.IsChecked = button.Tag.ToString() == o.Turn.ToString();
        OpacityBar.Value = o.Opacity;
        OpacityText.Text = $"{o.Opacity}%";
        HuntHint.Visibility = o.ShowHunting ? Visibility.Visible : Visibility.Hidden;
        (ChatOn.IsChecked, ChatOff.IsChecked) = (o.Chat, !o.Chat);
        (SideRight.IsChecked, SideLeft.IsChecked) = (o.ColumnOnRight, !o.ColumnOnRight);

        var running = _stream.IsRunning;
        Toggle.Content = Lang.T(running ? "turnOff" : "turnOn");
        Toggle.Style = (Style)FindResource(running ? typeof(Button) : "Primary");
        Status.Text = _stream.Failed ? Lang.T("streamBusy", o.Port) : Lang.T(running ? "streamOn" : "streamOff");
        Status.SetResourceReference(ForegroundProperty, _stream.Failed ? "Danger" : running ? "RarityUncommon" : "Dim");
        Address.Text = _stream.Address;
        Open.IsEnabled = Test.IsEnabled = running;

        var boxes = StreamLayout.Build(o);
        (Preview.Width, Preview.Height) = StreamLayout.Screen(o);
        Steps.Text = Lang.T("streamSteps", Preview.Width, Preview.Height);
        Brush Named(string name) => Theme.Brush(Theme.Colors[name]);
        Preview.ItemsSource = boxes.Select(b => new Area(b, Lang.T("area_" + b.Kind), Named(b.IsHole ? "Hover" : "Panel"), Named(b.IsHole ? "Ink" : "Dim"))).ToList();
        Sizes.Text = string.Join("\n", boxes.Where(b => b.IsHole).Select(b => Lang.T("streamSize", Lang.T("area_" + b.Kind), b.W, b.H, b.X, b.Y)));
    }

    void Option_Click(object sender, RoutedEventArgs e)
    {
        var o = _stream.Options;
        if (sender == Wide || sender == Tall) o.Wide = sender == Wide;
        else if (sender == Full || sender == Quad) o.Resolution = sender == Quad ? 1440 : 1080;
        else if (sender == Turn3 || sender == Turn5 || sender == Turn10) o.Turn = int.Parse((string)((FrameworkElement)sender).Tag);
        else if (sender == CamOff) o.Webcam = false;
        else if (sender == CamWide || sender == CamTall) (o.Webcam, o.WebcamWide) = (true, sender == CamWide);
        else if (sender == CamTop || sender == CamBottom) o.WebcamAtBottom = sender == CamBottom;
        else if (sender == ChatOn || sender == ChatOff) o.Chat = sender == ChatOn;
        else o.ColumnOnRight = sender == SideRight;
        _stream.OptionsChanged();
        Refresh();
    }

    void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var value = (int)Math.Round(e.NewValue);
        if (_stream == null || value == _stream.Options.Opacity) return; // ainda abrindo, ou só mostrando o valor salvo
        _stream.Options.Opacity = value;
        OpacityText.Text = $"{value}%";
        _stream.OptionsChanged();
    }

    void Slot_Click(object sender, RoutedEventArgs e)
    {
        var o = _stream.Options;
        var before = (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast);
        (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) =
            (ShowNext.IsChecked == true, ShowMissable.IsChecked == true, ShowHunting.IsChecked == true, ShowLast.IsChecked == true);
        // Pelo menos uma: um card vazio não faz sentido.
        if (o.Slots() == 0) (o.ShowNext, o.ShowMissable, o.ShowHunting, o.ShowLast) = before;
        _stream.OptionsChanged();
        Refresh();
    }

    void Toggle_Click(object sender, RoutedEventArgs e)
    {
        _stream.SetEnabled(!_stream.IsRunning);
        Refresh();
    }

    void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    void Test_Click(object sender, RoutedEventArgs e) => _stream.TestAlert();

    void Open_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(_stream.Address) { UseShellExecute = true });

    void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_stream.Address);
            Copy.Content = Lang.T("copied");
        }
        catch (COMException) { /* outro programa está usando a área de transferência */ }
    }
}
