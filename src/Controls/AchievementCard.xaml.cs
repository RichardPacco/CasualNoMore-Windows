using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CasualNoMore;

public partial class AchievementCard : UserControl
{
    public static readonly DependencyProperty BadgeSizeProperty = Register(nameof(BadgeSize), 48.0);
    public static readonly DependencyProperty TitleSizeProperty = Register(nameof(TitleSize), 15.0);

    public static readonly DependencyProperty DescriptionHeightProperty = Register(nameof(DescriptionHeight), double.PositiveInfinity);

    public static readonly DependencyProperty StripeProperty = DependencyProperty.Register(nameof(Stripe), typeof(int), typeof(AchievementCard));

    static DependencyProperty Register(string name, double value) =>
        DependencyProperty.Register(name, typeof(double), typeof(AchievementCard), new PropertyMetadata(value));

    public double BadgeSize { get => (double)GetValue(BadgeSizeProperty); set => SetValue(BadgeSizeProperty, value); }
    public double TitleSize { get => (double)GetValue(TitleSizeProperty); set => SetValue(TitleSizeProperty, value); }

    /// <summary>Altura máxima da descrição; o que não couber fica na dica do mouse.</summary>
    public double DescriptionHeight { get => (double)GetValue(DescriptionHeightProperty); set => SetValue(DescriptionHeightProperty, value); }

    /// <summary>0 ou 1, conforme a linha: no tema do site, elas mudam de cor.</summary>
    public int Stripe { get => (int)GetValue(StripeProperty); set => SetValue(StripeProperty, value); }

    public AchievementCard() => InitializeComponent();

    /// <summary>Estreito: porcentagens embaixo do texto e alfinete embaixo do ícone, para o texto não ficar espremido.</summary>
    protected override Size MeasureOverride(Size available)
    {
        // Pelo espaço disponível: a largura final já vem empurrada pelo conteúdo.
        SetNarrow(available.Width < 320);
        SiteRate.Width = available.Width is > 620 and < double.PositiveInfinity ? 170 : 104; // com lugar, a barra da taxa cresce
        return base.MeasureOverride(available);
    }

    bool _narrow;

    void SetNarrow(bool narrow)
    {
        if (narrow == _narrow) return;
        _narrow = narrow;
        RaritySide.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        RarityBelow.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(Pin, narrow ? 0 : 3);
        Grid.SetRow(Pin, narrow ? 1 : 0);
    }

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
