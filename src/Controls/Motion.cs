using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CasualNoMore;

/// <summary>Os movimentos do app. Com as animações do Windows desligadas, tudo aparece já no lugar.</summary>
static class Motion
{
    /// <summary>Os testes escolhem.</summary>
    internal static bool? Forced { get; set; }
    public static bool On => Forced ?? SystemParameters.ClientAreaAnimation;

    public static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);
    static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut }, In = new QuadraticEase { EasingMode = EasingMode.EaseIn };

    static TranslateTransform Place(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform { IsFrozen: false } there) return there;
        var made = new TranslateTransform();
        element.RenderTransform = made;
        return made;
    }

    /// <summary>Vem de um ponto até o lugar dela.</summary>
    public static void Enter(UIElement element, double x, double y, double ms, bool fade, double delay = 0)
    {
        DoubleAnimation From(double from, double time) => new() { From = from, Duration = Ms(time), BeginTime = Ms(delay), EasingFunction = Out, FillBehavior = FillBehavior.Stop };
        var place = Place(element);
        place.BeginAnimation(TranslateTransform.XProperty, From(x, ms));
        place.BeginAnimation(TranslateTransform.YProperty, From(y, ms));
        if (fade) element.BeginAnimation(UIElement.OpacityProperty, From(0, ms * 0.6));
        else element.BeginAnimation(UIElement.OpacityProperty, null);
    }

    /// <summary>Sai para o lado e some. Fica assim até <see cref="Enter"/> ou <see cref="Reset"/>.</summary>
    public static void Leave(UIElement element, double x, double ms, Action? done = null)
    {
        Place(element).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, Ms(ms)) { EasingFunction = In });
        var fade = new DoubleAnimation(0, Ms(ms)) { EasingFunction = In };
        if (done != null) fade.Completed += (_, _) => done();
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    public static void Reset(UIElement element)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        if (element.RenderTransform is not TranslateTransform { IsFrozen: false } place) return;
        place.BeginAnimation(TranslateTransform.XProperty, null);
        place.BeginAnimation(TranslateTransform.YProperty, null);
    }
}
