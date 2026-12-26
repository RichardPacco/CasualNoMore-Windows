using System.Windows;
using System.Windows.Controls;

namespace CasualNoMore;

/// <summary>Área de comentários da conquista clicada.</summary>
public partial class CommentsPanel : UserControl
{
    CommentsViewModel? Model => DataContext as CommentsViewModel;

    public CommentsPanel()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is CommentsViewModel old) old.PageShown -= Scroll.ScrollToTop;
            if (e.NewValue is CommentsViewModel model) model.PageShown += Scroll.ScrollToTop;
        };
    }

    void Close_Click(object sender, RoutedEventArgs e) => Model?.Close();
    void Back_Click(object sender, RoutedEventArgs e) => Model?.GoBack();
    void Forward_Click(object sender, RoutedEventArgs e) => Model?.GoForward();

    async void Reload_Click(object sender, RoutedEventArgs e)
    {
        if (Model is { } model) await model.ReloadAsync();
    }
}
