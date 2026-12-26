using System.Windows;
using System.Windows.Controls;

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

    void Pin_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is AchievementItem item && Window.GetWindow(this)?.DataContext is MainViewModel main)
            main.TogglePin(item);
    }
}
