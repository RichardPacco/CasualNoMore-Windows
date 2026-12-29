using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualNoMore;

/// <summary>Um jogo da lista "Want to Play" do site.</summary>
public sealed record WantedGame(int Id, string Title, string Icon, string Console, int Points, int Achievements)
{
    /// <summary>O título sem as marcas do site, que ficam em <see cref="Tags"/>: "~Hack~ Jogo [Subset - Bônus]" vira "Jogo", com Hack e Subset: Bônus.</summary>
    public string Name { get; } = Split(Title).Name;
    public IReadOnlyList<string> Tags { get; } = Split(Title).Tags;
    public bool IsHack => Title.Contains("~hack~", StringComparison.OrdinalIgnoreCase);
    public bool IsSubset => Title.Contains("[subset", StringComparison.OrdinalIgnoreCase);
    /// <summary>Sem o nome que o console tem em outra região: "SNES/Super Famicom" vira "SNES".</summary>
    public string ShortConsole { get; } = Console.Split('/')[0].Trim();

    public static WantedGame Parse(JsonElement e) => new(e.Int("ID"), e.Text("Title"), e.Text("ImageIcon"), e.Text("ConsoleName"), e.Int("PointsTotal"), e.Int("AchievementsPublished"));

    static (string Name, List<string> Tags) Split(string title)
    {
        var (name, tags) = (title.Trim(), new List<string>());
        while (Regex.Match(name, @"^~([^~]+)~\s*") is { Success: true } mark)
        {
            tags.Add(mark.Groups[1].Value.Trim());
            name = name[mark.Length..];
        }
        if (Regex.Match(name, @"\s*\[Subset - (.+)\]$", RegexOptions.IgnoreCase) is { Success: true } subset)
        {
            tags.Add("Subset: " + subset.Groups[1].Value.Trim());
            name = name[..subset.Index];
        }
        return name != "" ? (name, tags) : (title, []);
    }
}
