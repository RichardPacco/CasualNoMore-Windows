using System.Windows;
using System.Windows.Media;

namespace CasualNoMore;

/// <summary>
/// O tema: o do app ou o parecido com o site do RetroAchievements. A <see cref="Palette"/> dá as cores; aqui ficam a letra, os cantos e as bordas.
/// As telas são as mesmas: elas pedem cada coisa pelo nome.
/// </summary>
public sealed class Skin : Observable
{
    public const string App = "app", Site = "site";
    public static readonly string[] All = [App, Site];

    /// <summary>O que o site tem a mais, como a barra da taxa, aparece nas telas por esta condição.</summary>
    public static Skin Now { get; } = new();

    bool _site;
    public bool IsSite { get => _site; internal set => Set(ref _site, value); }

    public static string Normalize(string? id) => All.Contains(id) ? id! : App;

    /// <summary>Os cantos de uma imagem com este lado: redondos no app, quase retos no site.</summary>
    public static CornerRadius Corner(double side, double part) => new(Now.IsSite ? Math.Min(6, side * 0.03) : side * part);

    /// <summary>Tudo o que não é cor, pelo nome usado nas telas. Os dois temas têm os mesmos nomes.</summary>
    public static Dictionary<string, object> Build(bool site)
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // ensina o endereço "pack:" ao .NET, que sem uma janela aberta ainda não o conhece
        static FontFamily Own(string name) => new(new Uri("pack://application:,,,/"), $"/CasualNoMore;component/Assets/Fonts/#{name}, Segoe UI");
        var plain = site ? Verdana() : null;
        var look = new Dictionary<string, object>
        {
            ["Body"] = plain ?? Own("Inter"), ["Display"] = plain ?? Own("Space Grotesk"),
            // o site quase não usa negrito: a cor é que separa o título do resto
            ["HeadWeight"] = site ? FontWeights.Normal : FontWeights.Bold, ["SectionWeight"] = site ? FontWeights.Normal : FontWeights.SemiBold,
            ["NameWeight"] = site ? FontWeights.Normal : FontWeights.SemiBold, ["ButtonWeight"] = site ? FontWeights.Normal : FontWeights.Medium,
            // a linha embaixo de um título
            ["HeadEdge"] = new Thickness(0, 0, 0, site ? 1 : 0), ["HeadPad"] = new Thickness(0, 0, 0, site ? 4 : 0), ["HeadGap"] = new Thickness(0, 0, 0, site ? 7 : 0),
            ["ButtonEdge"] = new Thickness(site ? 1 : 0), ["TurnGap"] = new Thickness(site ? 5 : 0, 0, 0, 0), ["FocusRound"] = site ? 5.0 : 11.0, ["BoxEdge"] = new Thickness(site ? 2 : 0),
            // as conquistas que faltam já vêm cinza do site: lá, não são apagadas nem têm cadeado
            ["LockedFade"] = site ? 1.0 : 0.55, ["LockMark"] = site ? Visibility.Collapsed : Visibility.Visible, ["BadgePad"] = new Thickness(site ? 2 : 0),
            // listas: no site, as linhas encostam uma na outra e mudam de cor
            ["QueueTitle"] = site ? 27.0 : 30.0, ["GameSize"] = site ? 17.0 : 19.0, ["PinTitle"] = site ? 14.5 : 16.0, ["PinBadge"] = site ? 58.0 : 72.0,
            ["ListHead"] = site ? new Thickness(0, 0, 10, 8) : new Thickness(0), ["ListHeadRest"] = new Thickness(0, 0, site ? 0 : 10, 0), ["ListGap"] = new Thickness(0, site ? 8 : 0, 0, 0),
            ["CardGap"] = new Thickness(0, site ? 0 : 8, 0, 0), ["CardEdge"] = new Thickness(site ? 0 : 1), ["StripePad"] = new Thickness(site ? 10 : 0, 0, site ? 10 : 0, 0), ["WidePad"] = new Thickness(site ? 12 : 0, 0, site ? 12 : 0, 0),
            ["StackPad"] = new Thickness(0, site ? 6 : 8, 0, site ? 6 : 8), ["TimeHead"] = new Thickness(0, 20, 0, site ? 0 : 8), ["WindowHead"] = new Thickness(0, site ? 14 : 8, 0, site ? 0 : 4), ["LatestHead"] = new Thickness(0, site ? 2 : 4, 0, site ? 0 : 6), ["AreaPad"] = site ? new Thickness(18, 9, 18, 10) : new Thickness(18, 12, 18, 14), ["ShelfTop"] = new Thickness(0, site ? 2 : 6, -18, -8), ["GameRound"] = new CornerRadius(site ? 3 : 0), ["UnderEdge"] = new Thickness(0, site ? 1 : 0, 0, 0), ["ChevronPad"] = site ? new Thickness(12, 11, 12, 11) : new Thickness(0),
            ["GameEdge"] = new Thickness(0, 0, 0, site ? 0 : 1), ["GameGap"] = new Thickness(0, 0, 0, site ? 4 : 0),
            // a moldura do ícone de um jogo: masterizado, zerado e em andamento
            ["WholeBar"] = site ? Visibility.Visible : Visibility.Collapsed, ["YearsHead"] = new Thickness(0, site ? 2 : 4, 0, site ? 0 : 8),
            ["ShelfGap"] = site ? new Thickness(0, 0, 12, 10) : new Thickness(0, 0, 24, 0), ["ShelfPad"] = site ? new Thickness(6, 0, 6, 6) : new Thickness(0),
            ["BadgeSide"] = site ? 46.0 : 40.0, ["BadgeGap"] = site ? new Thickness(0, 0, 2, 2) : new Thickness(0, 0, 8, 8), ["BadgeEdge"] = new Thickness(site ? 2 : 0),
            ["NearGap"] = new Thickness(0, 0, 0, site ? 5 : 0), ["NearPad"] = site ? new Thickness(4, 0, 10, 0) : new Thickness(0), ["NearHead"] = new Thickness(0, 0, 0, site ? 0 : 4),
            ["DoneEdge"] = new Thickness(site ? 2 : 3), ["DonePad"] = new Thickness(site ? 0 : 3), ["BeatenPad"] = new Thickness(site ? 0 : 4),
            ["PlayingPad"] = site ? new Thickness(2) : new Thickness(6, 3, 6, 9), ["PlayingBar"] = site ? new Thickness(5, 0, 5, 5) : new Thickness(6, 0, 6, 0),
        };
        // os cantos, pelo tamanho que têm no app
        foreach (var size in new[] { 6, 7, 8, 9, 10, 11, 12, 13, 14 }) look["R" + size] = new CornerRadius(site ? 4 : size);
        look["R24"] = new CornerRadius(site ? 8 : 24);
        look["Ring"] = new CornerRadius(site ? 2 : 13); // em volta do ícone de um jogo
        look["Feed10"] = new CornerRadius(site ? 2 : 10);
        look["Picture8"] = new CornerRadius(site ? 1 : 8); // e a imagem dentro dele
        foreach (var size in new[] { 14, 15, 17, 18 }) look["Face" + size] = new CornerRadius(site ? 2 : size); // a foto de uma pessoa
        return look;
    }

    /// <summary>A Verdana é mais larga que a Inter: um pouco menor, ocupa o mesmo lugar, e nenhum texto muda de linha por causa do tema.</summary>
    static FontFamily Verdana()
    {
        var family = new FontFamily { LineSpacing = 1.21, Baseline = 0.95 };
        family.FamilyMaps.Add(new FontFamilyMap { Target = "Verdana, Segoe UI", Scale = 0.9 });
        return family;
    }
}
