using System.Text.Json;

namespace CasualNoMore;

/// <summary>Um arquivo de jogo que o set aceita. O emulador calcula o hash do arquivo da pessoa, e ele precisa ser um destes.</summary>
/// <param name="Labels">De onde o arquivo vem, como o site escreve: "nointro", "redump".</param>
public sealed record GameHash(string Name, string Md5, List<string> Labels)
{
    static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["nointro"] = "No-Intro", ["redump"] = "Redump", ["tosec"] = "TOSEC", ["rapatches"] = "RAPatches", ["fbneo"] = "FBNeo", ["mamesl"] = "MAME SL", ["goodtools"] = "GoodTools", ["nongood"] = "NonGood",
        ["itchio"] = "itch.io", ["github"] = "GitHub", ["gog"] = "GOG", ["moddb"] = "ModDB", ["gamebanana"] = "GameBanana", ["homebrew"] = "Homebrew", ["msu1"] = "MSU-1", ["mdplus"] = "MD+", ["naomi"] = "NAOMI", ["atomiswave"] = "Atomiswave",
    };

    /// <summary>"No-Intro" ou "No-Intro, RAPatches". Uma marca nova do site aparece como ele a escreve.</summary>
    public string Source => string.Join(", ", Labels.Select(l => Known.GetValueOrDefault(l, l)));

    public static List<GameHash> ParseList(JsonElement e) => (e.Get("Results") ?? throw new FormatException("Sem Results.")).Items()
        .Select(r => new GameHash(r.Text("Name").Trim(), r.Text("MD5").Trim().ToLowerInvariant(), (r.Get("Labels")?.Items() ?? []).Select(l => l.ToString().Trim()).Where(l => l != "").ToList()))
        .Where(h => h.Md5 != "").DistinctBy(h => h.Md5).OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase).ToList();
}
