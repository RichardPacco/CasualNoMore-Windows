using System.Globalization;
using System.Text.Json;

namespace CasualNoMore;

/// <summary>Leitura tolerante: a API às vezes troca número por texto e omite campos.</summary>
static class JsonRead
{
    public static JsonElement? Get(this JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in e.EnumerateObject())
            if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    public static string Text(this JsonElement e, string name) => e.Get(name) switch
    {
        { ValueKind: JsonValueKind.String } v => v.GetString() ?? "",
        { ValueKind: JsonValueKind.Number } v => v.GetRawText(),
        _ => "",
    };

    public static int Int(this JsonElement e, string name) => e.Get(name) switch
    {
        { ValueKind: JsonValueKind.True } => 1,
        { ValueKind: JsonValueKind.Number } v when v.TryGetInt32(out var n) => n,
        { ValueKind: JsonValueKind.String } v when int.TryParse(v.GetString(), out var n) => n,
        _ => 0,
    };

    /// <summary>A API devolve datas em UTC, sem indicar o fuso.</summary>
    public static DateTime? Date(this JsonElement e, string name) =>
        DateTime.TryParseExact(e.Text(name), ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ssK"], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;

    public static IEnumerable<JsonElement> Items(this JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Array => e.EnumerateArray(),
        JsonValueKind.Object => e.EnumerateObject().Select(p => p.Value),
        _ => [],
    };
}
