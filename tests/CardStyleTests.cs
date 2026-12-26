using System.Text.Json;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class CardStyleTests
{
    static readonly Dictionary<string, string> Theme = Palette.Build(Palette.Resolve("black", false), "white");

    static StreamOptions Load(string stream)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "desktop.json"), $$"""{"Stream":{{stream}}}""");
        return new Settings(folder.Path).Data.Stream;
    }

    [Theory]
    [InlineData("{}", 100, false)]
    [InlineData("""{"Opacity":80}""", 80, false)]
    [InlineData("""{"Opacity":30,"Styles":null}""", 30, true)] // antes, o texto ganhava sombra abaixo de 70
    public void Quem_ja_usava_a_opacidade_geral_continua_com_os_cards_iguais(string saved, int opacity, bool outline)
    {
        var o = Load(saved);
        Assert.Equal(CardStyles.Formats.Keys.Order(), o.Styles.Keys.Order());
        Assert.All(o.Styles.Values, s => Assert.Equal((opacity, outline, true, "app"), (s.Opacity, s.Outline, s.Border, s.Scheme)));
        Assert.Equal(("panel", "bar"), (o.StyleOf("targets").Format, o.StyleOf("progress").Format));
        Assert.False(o.Wall);
    }

    [Fact]
    public void Valores_invalidos_voltam_ao_padrao_e_os_validos_ficam()
    {
        var o = Load("""{"Styles":{"progress":null,"outro":{},"targets":{"Format":"ring","Opacity":900,"Scheme":"x","Name":"red","Text":"#12345","Accent":"#00FF7f","Back":"#000000;}"},"wall":{"Opacity":-3,"Scheme":"neon"}}}""");
        var t = o.StyleOf("targets");
        Assert.Equal(("panel", 100, "app", null, null, "#00FF7f", null), (t.Format, t.Opacity, t.Scheme, t.Name, t.Text, t.Accent, t.Back));
        Assert.Equal((0, "neon"), (o.StyleOf("wall").Opacity, o.StyleOf("wall").Scheme));
        Assert.False(o.Styles.ContainsKey("outro"));
    }

    [Fact]
    public void Toda_combinacao_pronta_da_para_ler_em_todos_os_fundos_do_app()
    {
        foreach (var surface in Palette.Backgrounds)
            foreach (var accent in new[] { "white", "0", "120", "240" })
            {
                var theme = Palette.Build(surface, accent);
                foreach (var scheme in CardStyles.Schemes.Select(s => s.Id).Append(CardStyles.AppScheme))
                    Assert.True(CardStyles.Warning(new() { Scheme = scheme }, theme) == null, $"{scheme} em {surface.Id} {accent}");
            }
    }

    [Fact]
    public void Avisa_quando_a_leitura_fica_ruim()
    {
        var style = new CardStyle { Name = "#111111" };
        Assert.Equal("styleWarnColor", CardStyles.Warning(style, Theme));
        style.Outline = true;
        Assert.Null(CardStyles.Warning(style, Theme));
        style.SetBackground(0);
        Assert.Equal((0, true, false), (style.Opacity, style.Outline, style.Border)); // transparente já vem com contorno e sem borda
        style.Outline = false;
        Assert.Equal("styleWarnGlass", CardStyles.Warning(style, Theme));
        style.SetBackground(100);
        Assert.Equal((false, true), (style.Outline, style.Border));
    }

    [Fact]
    public void Cores_trocadas_uma_a_uma_valem_sobre_a_combinacao()
    {
        var style = new CardStyle();
        Assert.True(CardStyles.Colors(style, Theme).Themed); // mantém a cor da raridade
        style.Name = "#FF0000";
        var c = CardStyles.Colors(style, Theme);
        Assert.Equal(("#FF0000", Theme["Panel"], true), (c.Name, c.Back, c.Themed));
        style.Accent = "#00FF00";
        Assert.False(CardStyles.Colors(style, Theme).Themed);
        style.SetScheme("cartridge");
        c = CardStyles.Colors(style, Theme);
        Assert.Equal(("#1D1D1F", "#A3211A", "#FFFFFF"), (c.Name, c.Accent, c.Edge)); // texto escuro: contorno branco
        var other = new CardStyle { Format = "ring" };
        other.CopyLook(style);
        Assert.Equal(("ring", "cartridge"), (other.Format, other.Scheme));
    }

    [Fact]
    public void Seletor_converte_as_cores_sem_perder_nada()
    {
        var random = new Random(3);
        foreach (var color in Enumerable.Range(0, 400).Select(_ => $"#{random.Next(0x1000000):X6}").Concat(["#000000", "#FFFFFF", "#808080", "#FF0000", "#00FF00", "#0000FF"]))
        {
            var (h, s, v) = ColorPicker.ToHsv(color);
            Assert.Equal(color, ColorPicker.FromHsv(h, s, v));
        }
    }
}
