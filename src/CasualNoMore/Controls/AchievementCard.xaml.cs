using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CasualNoMore;

public partial class AchievementCard : UserControl
{
    public static readonly DependencyProperty BadgeSizeProperty = Register(nameof(BadgeSize), 48.0);
    public static readonly DependencyProperty TitleSizeProperty = Register(nameof(TitleSize), 15.0);

    static DependencyProperty Register(string name, double value) =>
        DependencyProperty.Register(name, typeof(double), typeof(AchievementCard), new PropertyMetadata(value));

    public double BadgeSize { get => (double)GetValue(BadgeSizeProperty); set => SetValue(BadgeSizeProperty, value); }
    public double TitleSize { get => (double)GetValue(TitleSizeProperty); set => SetValue(TitleSizeProperty, value); }

    public AchievementCard() => InitializeComponent();

    MainViewModel? Main => Window.GetWindow(this)?.DataContext as MainViewModel;

    // O alfinete trata o próprio clique, então não abre os comentários.
    protected override async void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        await OpenCommentsAsync();
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is not (Key.Enter or Key.Space) || e.OriginalSource != this) return;
        e.Handled = true;
        await OpenCommentsAsync();
    }

    Task OpenCommentsAsync() =>
        DataContext is AchievementItem item && Main is { } main ? main.Comments.OpenAsync(item) : Task.CompletedTask;

    void Pin_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is AchievementItem item) Main?.TogglePin(item);
    }
}
