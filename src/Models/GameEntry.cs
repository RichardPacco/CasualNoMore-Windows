using System.Text.Json.Serialization;

namespace CasualNoMore;

/// <summary>Total obrigatório: um cache de versão antiga, sem ele, é descartado e baixado de novo.</summary>
public sealed record GameEntry(int Id, string Title, string Icon, [property: JsonRequired] int Total,
    string? Console = null, int Done = 0);
public sealed record ConsoleEntry(int Id, string Name);
