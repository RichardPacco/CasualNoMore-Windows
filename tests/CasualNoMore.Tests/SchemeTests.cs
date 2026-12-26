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

    [Fact]
    public void Textos_completos_nos_dois_idiomas()
    {
        static string Holes(string text) => string.Join(",", Regex.Matches(text, @"\{(\d)").Select(m => m.Groups[1].Value).Order());
        foreach (var (key, (pt, en)) in Lang.Texts)
            Assert.True(pt.Trim() != "" && en.Trim() != "" && Holes(pt) == Holes(en), key);

        var app = Path.Combine(Root(), "..", "..", "src", "CasualNoMore");
        var screens = Directory.GetFiles(app, "*.xaml", SearchOption.AllDirectories);
        Assert.True(screens.Length >= 7);
        var used = screens.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"DynamicResource T_(\w+)")).Select(m => m.Groups[1].Value);
        foreach (var key in used) Assert.True(Lang.Texts.ContainsKey(key), key);
        var colors = Palette.Build(Palette.Resolve("night", false), "white");
        var brushes = screens.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"DynamicResource (?!T_)(\w+)")).Select(m => m.Groups[1].Value);
        foreach (var key in brushes) Assert.True(colors.ContainsKey(key), key);
        foreach (var b in Palette.Backgrounds) Assert.True(Lang.Texts.ContainsKey("bg_" + b.Id), b.Id);
    }
}
