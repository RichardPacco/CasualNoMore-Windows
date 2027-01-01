using System.Text.RegularExpressions;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class SchemeTests
{
    static string Root([System.Runtime.CompilerServices.CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    /// <summary>palette.txt foi gerado rodando o theme.js do app mobile.</summary>
    [Fact]
    public void Cores_iguais_as_do_app_mobile()
    {
        string[] names = ["Ground", "Panel", "Card", "Line", "Ink", "Soft", "Dim", "OnAccent", "Accent", "Gold", "Danger", "RarityCommon", "RarityPearlescent"];
        var lines = File.ReadAllLines(Path.Combine(Root(), "palette.txt"));
        Assert.Equal(48, lines.Length);
        foreach (var line in lines)
        {
            var parts = line.Split(' ');
            var colors = Palette.Build(Palette.Resolve(parts[1], false), parts[0]);
            Assert.Equal(line, $"{parts[0]} {parts[1]} " + string.Join(" ", names.Select(n => colors[n])));
        }
    }

    [Fact]
    public void Fundo_windows_segue_o_sistema_e_valor_invalido_volta_ao_padrao()
    {
        Assert.Equal(("light", "black"), (Palette.Resolve("windows", true).Id, Palette.Resolve("windows", false).Id));
        Assert.Equal("forest", Palette.Resolve("forest", true).Id);
        Assert.Equal(["white", "white", "white", "white", "30"], new[] { null, "360", "blue", "white", "30" }.Select(Palette.NormalizeAccent));
        Assert.Equal(["windows", "plum"], new[] { "roxo", "plum" }.Select(Palette.NormalizeBackground));
    }

    /// <summary>Cada texto do tema do site se lê bem em qualquer fundo em que aparece, nas três versões.</summary>
    [Fact]
    public void Textos_do_tema_do_site_tem_contraste()
    {
        static double Light(string color)
        {
            double Part(int at) { var c = Convert.ToInt32(color.Substring(at, 2), 16) / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * Part(1) + 0.7152 * Part(3) + 0.0722 * Part(5);
        }
        static double Contrast(string a, string b) => (Math.Max(Light(a), Light(b)) + 0.05) / (Math.Min(Light(a), Light(b)) + 0.05);
        foreach (var version in Palette.SiteBackgrounds)
        {
            var colors = Palette.BuildSite(version);
            void Reads(string backs, string inks)
            {
                foreach (var back in backs.Split(' '))
                    foreach (var part in colors[back].Split('/'))
                        foreach (var ink in inks.Split(' ')) Assert.True(Contrast(colors[ink], part) >= 4.5, $"{version.Id}: {ink} em {back} tem {Contrast(colors[ink], part):0.0}");
            }
            Reads("Ground Panel BoxBack RowA RowB LineA LineB GameBack GameDone StripeB TipBack", "TitleInk HeadInk PlaceInk Ink Soft Dim NavInk GameInk PointsInk Gold Danger WhenInk ColumnInk");
            Reads("NavOn SegOn LineOver ButtonHover", "NavOnInk SegOnInk TitleInk PlaceInk");
            Reads("ButtonBack PrimaryBack ToolBack SurpriseBack PillBack", "ButtonInk PrimaryInk ToolInk SurpriseInk PillInk");
            Reads("TagBack", "TagInk"); Reads("WinBack", "WinInk"); Reads("GoldSoft", "Gold"); Reads("DangerTag", "Danger"); Reads("AccentTag", "Accent");
        }
    }

    [Fact]
    public void Textos_completos_nos_dois_idiomas()
    {
        static string Holes(string text) => string.Join(",", Regex.Matches(text, @"\{(\d)").Select(m => m.Groups[1].Value).Order());
        foreach (var (key, (pt, en)) in Lang.Texts)
            Assert.True(pt.Trim() != "" && en.Trim() != "" && Holes(pt) == Holes(en), key);

        var app = Path.Combine(Root(), "..", "src");
        var screens = Directory.GetFiles(app, "*.xaml", SearchOption.AllDirectories);
        Assert.True(screens.Length >= 7);
        var used = screens.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"DynamicResource T_(\w+)")).Select(m => m.Groups[1].Value);
        foreach (var key in used) Assert.True(Lang.Texts.ContainsKey(key), key);
        var colors = Palette.Build(Palette.Resolve("night", false), "white");
        var brushes = screens.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"DynamicResource (?!T_)(\w+)")).Select(m => m.Groups[1].Value);
        // cada nome pedido pelas telas existe nos dois temas, e em todas as versões do site
        var looks = Palette.SiteBackgrounds.Select(b => (Colors: Palette.BuildSite(b), Site: true)).Prepend((colors, false)).ToList();
        foreach (var key in brushes.Distinct())
            foreach (var (names, site) in looks) Assert.True(names.ContainsKey(key) ^ Skin.Build(site).ContainsKey(key), $"{key}, {(site ? "site" : "app")}");
        foreach (var (names, site) in looks) Assert.Empty(colors.Keys.Except(names.Keys));
        Assert.Equal(Skin.Build(false).Keys.Order(), Skin.Build(true).Keys.Order());
        foreach (var b in Palette.SiteBackgrounds) Assert.True(Lang.Texts.ContainsKey("bg_" + b.Id), b.Id);
        foreach (var b in Palette.Backgrounds) Assert.True(Lang.Texts.ContainsKey("bg_" + b.Id), b.Id);
    }
}
