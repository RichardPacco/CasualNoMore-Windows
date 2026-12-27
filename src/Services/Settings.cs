using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CasualNoMore;

public sealed class SettingsData
{
    public string Accent { get; set; } = Palette.DefaultAccent;
    public string Background { get; set; } = Palette.DefaultBackground;
    /// <summary>"pt" ou "en"; null = o idioma do Windows.</summary>
    public string? Language { get; set; }
    public string Username { get; set; } = "";
    /// <summary>Web API Key cifrada pelo Windows (DPAPI) para o usuário atual.</summary>
    public string? ProtectedKey { get; set; }
    public int GameId { get; set; }
    public bool FollowCurrent { get; set; } = true;
    public bool Topmost { get; set; }
    public bool Sound { get; set; } = true;
    public bool HideUnlocked { get; set; }
    public int UnlockSeconds { get; set; } = Settings.DefaultUnlock;
    public int ProfileSeconds { get; set; } = Settings.DefaultProfile;
    public int FullSeconds { get; set; } = Settings.DefaultFull;
    public Dictionary<int, HashSet<int>> Pins { get; set; } = [];
    /// <summary>Parte da largura das listas que fica com as perdíveis.</summary>
    public double ListSplit { get; set; } = Settings.DefaultSplit;
    public double CommentsWidth { get; set; } = Settings.DefaultComments;
    public double[]? Bounds { get; set; }
    public bool Maximized { get; set; }
    /// <summary>O que uma versão anterior gravou e esta não usa, como a moldura do modo streamer: fica como estava, em vez de se perder ao salvar.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unused { get; set; }
}

public sealed class Settings
{
    public const int DefaultUnlock = 5, DefaultProfile = 60, DefaultFull = 300;
    public const double DefaultSplit = 0.36, DefaultComments = 350;
    static readonly TimeSpan ListMaxAge = TimeSpan.FromDays(7);
    readonly string _file;

    public string Folder { get; }
    public SettingsData Data { get; }

    public Settings(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "desktop.json");
        Data = Read<SettingsData>(_file) ?? new();
        // Um arquivo editado à mão não pode virar uma enxurrada de consultas.
        Data.UnlockSeconds = Math.Clamp(Data.UnlockSeconds, 1, 30);
        Data.ProfileSeconds = Math.Clamp(Data.ProfileSeconds, 15, 900);
        Data.FullSeconds = Math.Clamp(Data.FullSeconds, 60, 3600);
        Data.ListSplit = Math.Clamp(Data.ListSplit, 0.1, 0.9);
        Data.CommentsWidth = Math.Clamp(Data.CommentsWidth, 200, 2000);
        Data.Pins ??= [];
        Data.Accent = Palette.NormalizeAccent(Data.Accent);
        Data.Background = Palette.NormalizeBackground(Data.Background);
    }

    public void Save() => Write(_file, Data);

    public string? Key
    {
        get
        {
            if (string.IsNullOrEmpty(Data.ProtectedKey) || Data.Username == "") return null;
            try
            {
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                    Convert.FromBase64String(Data.ProtectedKey), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception e) when (e is CryptographicException or FormatException) { return null; }
        }
        set
        {
            Data.ProtectedKey = null;
            if (value == null) return;
            try { Data.ProtectedKey = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)); }
            catch (CryptographicException) { /* sem como cifrar, não guarda: pede de novo na próxima vez */ }
        }
    }

    public HashSet<int> PinsOf(int game) => Data.Pins.GetValueOrDefault(game) ?? [];

    public void TogglePin(int game, int achievement)
    {
        var pins = PinsOf(game);
        if (!pins.Remove(achievement)) pins.Add(achievement);
        SetPins(game, pins);
    }

    public void SetPins(int game, HashSet<int> pins)
    {
        if (pins.Count == 0) Data.Pins.Remove(game); else Data.Pins[game] = pins;
        Save();
    }

    /// <summary>Listas grandes de jogos: o site pede que fiquem em cache.</summary>
    public async Task<List<T>> CachedAsync<T>(string name, Func<Task<List<T>>> fetch)
    {
        var path = Path.Combine(Folder, $"desktop_{name}.json");
        if (File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < ListMaxAge
            && Read<List<T>>(path) is { } cached) return cached;
        var data = await fetch();
        Write(path, data);
        return data;
    }

    /// <summary>O app se chamava RA Watcher: leva login, fixadas e opções para a pasta com o nome novo.</summary>
    public static void MoveOldFolder(string old, string current)
    {
        if (Directory.Exists(current) || !Directory.Exists(old)) return;
        try { Directory.Move(old, current); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* pede o login de novo */ }
    }

    static T? Read<T>(string path)
    {
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return default; }
    }

    static void Write<T>(string path, T data)
    {
        try
        {
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(data));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* segue sem salvar */ }
    }
}
