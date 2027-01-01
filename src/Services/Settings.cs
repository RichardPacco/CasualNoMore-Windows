using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CasualNoMore;

public sealed class SettingsData
{
    /// <summary>O tema: o do app ou o do site. A cor de destaque e o fundo são do app; o do site tem um fundo próprio.</summary>
    public string Skin { get; set; } = CasualNoMore.Skin.App;
    public string SiteBackground { get; set; } = Palette.DefaultBackground;
    public string Accent { get; set; } = Palette.DefaultAccent;
    public string Background { get; set; } = Palette.DefaultBackground;
    /// <summary>"pt" ou "en"; null = o idioma do Windows.</summary>
    public string? Language { get; set; }
    /// <summary>De quem são as conquistas na tela.</summary>
    public string Username { get; set; } = "";
    /// <summary>Web API Key cifrada pelo Windows (DPAPI) para o usuário atual.</summary>
    public string? ProtectedKey { get; set; }
    public int GameId { get; set; }
    public bool FollowCurrent { get; set; } = true;
    public bool Topmost { get; set; }
    public bool Sound { get; set; } = true;
    /// <summary>O som da conquista. Só toca com Sound ligado.</summary>
    public SoundOptions UnlockSound { get; set; } = new();
    public bool HideUnlocked { get; set; }
    /// <summary>Minimizar leva a janela para o lado do relógio, em vez da barra de tarefas.</summary>
    public bool ToTray { get; set; }
    public int UnlockSeconds { get; set; } = Settings.DefaultUnlock;
    public int ProfileSeconds { get; set; } = Settings.DefaultProfile;
    public int FullSeconds { get; set; } = Settings.DefaultFull;
    public Dictionary<int, HashSet<int>> Pins { get; set; } = [];
    /// <summary>Parte da largura das listas que fica com as perdíveis.</summary>
    public double ListSplit { get; set; } = Settings.DefaultSplit;
    public double CommentsWidth { get; set; } = Settings.DefaultComments;
    public double[]? Bounds { get; set; }
    public bool Maximized { get; set; }
    public PlayOptions Play { get; set; } = new();
    public ProfileOptions Profile { get; set; } = new();
    public CollectionOptions Collection { get; set; } = new();
    public WantOptions Want { get; set; } = new();
    public FeedOptions Feed { get; set; } = new();
    /// <summary>O que uma versão anterior gravou e esta não usa, como a moldura do modo streamer: fica como estava, em vez de se perder ao salvar.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unused { get; set; }
}

/// <summary>O que aparece no perfil.</summary>
public sealed class ProfileOptions
{
    public bool Numbers { get; set; } = true;
    public bool Near { get; set; } = true;
    public bool Mastered { get; set; } = true;
    public bool Activity { get; set; } = true;
    public bool Latest { get; set; } = true;
}

/// <summary>A Coleção.</summary>
public sealed class CollectionOptions
{
    public const string List = "list", Shelf = "shelf", Timeline = "timeline";
    public static readonly string[] Views = [List, Shelf, Timeline];
    /// <summary>Foi a aba aberta por último.</summary>
    public bool Open { get; set; }
    public const int LeastZoom = 80;
    /// <summary>O tamanho, em porcentagem.</summary>
    public int Zoom { get; set; } = SizeSlider.Default;
    /// <summary>Uma das <see cref="Views"/>.</summary>
    public string View { get; set; } = List;
    /// <summary>Uma de <see cref="CollectionOrder.All"/>. Na Estante, vale dentro de cada prateleira.</summary>
    public string Order { get; set; } = CollectionOrder.Last;
    public bool Down { get; set; } = true;
    /// <summary>As prateleiras da Estante: uma de <see cref="CollectionOrder.Groups"/>.</summary>
    public string Group { get; set; } = CollectionOrder.ByConsole;
    /// <summary>A Linha do tempo começa no primeiro jogo, e não no mais novo.</summary>
    public bool Oldest { get; set; }
    /// <summary>A ordem das conquistas em qualquer jogo aberto: uma de <see cref="CollectionOrder.Sets"/>.</summary>
    public string SetOrder { get; set; } = CollectionOrder.UnlockedFirst;
    /// <summary>O 1º, o 10º, o 25º masterizado...</summary>
    public bool Marks { get; set; } = true;
    /// <summary>Quantos masterizados em cada ano.</summary>
    public bool Years { get; set; } = true;
    public bool Subsets { get; set; } = true;
}

/// <summary>A lista Quero jogar.</summary>
public sealed class WantOptions
{
    /// <summary>Foi a aba aberta por último.</summary>
    public bool Open { get; set; }
    public const int LeastZoom = 80;
    /// <summary>O tamanho, em porcentagem.</summary>
    public int Zoom { get; set; } = SizeSlider.Default;
    /// <summary>As colunas à vista, com os nomes de <see cref="WantOrder"/>.</summary>
    public HashSet<string> Columns { get; set; } = [.. DefaultColumns];
    public static readonly string[] DefaultColumns = WantOrder.All[1..9];
    /// <summary>A ficha ao lado da tabela. Desligada, abre embaixo do jogo.</summary>
    public bool Card { get; set; } = true;
    public bool Hacks { get; set; } = true;
    public bool Subsets { get; set; } = true;
    /// <summary>Jogos que ainda não têm conquistas.</summary>
    public bool Empty { get; set; }
    /// <summary>Os arquivos que o set aceita, na ficha: uma consulta por jogo que a pessoa abrir.</summary>
    public bool Hashes { get; set; } = true;
    /// <summary>Busca sozinho os números dos jogos que ainda não os têm.</summary>
    public bool Auto { get; set; } = true;
    public string Order { get; set; } = WantOrder.Mastery;
    public bool Down { get; set; }
}

/// <summary>O Mural.</summary>
public sealed class FeedOptions
{
    /// <summary>Foi a aba aberta por último.</summary>
    public bool Open { get; set; }
    public const int LeastZoom = 80;
    /// <summary>O tamanho, em porcentagem.</summary>
    public int Zoom { get; set; } = SizeSlider.Default;
    /// <summary>O que cada conquista pede.</summary>
    public bool Text { get; set; } = true;
    /// <summary>As obtidas em softcore, com uma etiqueta.</summary>
    public bool Softcore { get; set; } = true;
    /// <summary>Atualiza sozinho enquanto está aberto.</summary>
    public bool Auto { get; set; } = true;
    /// <summary>Quem não aparece, pelo <see cref="Followed.Id"/>; vazio = o usuário acompanhado.</summary>
    public HashSet<string> Hidden { get; set; } = [];
}

/// <summary>A tela Jogando, para a segunda tela.</summary>
public sealed class PlayOptions
{
    /// <summary>A tela aberta por último: Jogando ou a lista.</summary>
    public bool Open { get; set; } = true;
    // o que aparece
    public bool Focus { get; set; } = true;
    public bool Queue { get; set; } = true;
    /// <summary>A descrição de cada conquista da fila. Com ela, cabem menos.</summary>
    public bool QueueText { get; set; }
    public bool Session { get; set; } = true;
    public bool Progress { get; set; } = true;
    public bool Comments { get; set; } = true;
    /// <summary>O tempo de jogo da pessoa. Vem junto com a lista do jogo: desligar não economiza consulta.</summary>
    public bool PlayTime { get; set; } = true;
    /// <summary>Com quanto tempo de jogo cada conquista costuma sair. Desligado, nem consulta.</summary>
    public bool Typical { get; set; } = true;
    public bool Art { get; set; } = true;
    public bool Latest { get; set; }
    /// <summary>Uma de <see cref="PlayOrder.All"/>.</summary>
    public string Order { get; set; } = PlayOrder.ByTime;
    public const int LeastZoom = 60;
    /// <summary>O tamanho, em porcentagem. É o mesmo em qualquer janela: numa maior, aparecem mais conquistas, e não letras maiores.</summary>
    public int Zoom { get; set; } = SizeSlider.Default;
    /// <summary>Quanto o tamanho amplia as medidas da tela, que foram feitas para 125%.</summary>
    [JsonIgnore] public double Scale => 0.8 * Zoom / 100;
    /// <summary>Até a 0.8.0, o tamanho era um destes. Só para ler o que ficou salvo.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? TextSize { get; set; }
    public static readonly IReadOnlyDictionary<string, int> OldSizes = new Dictionary<string, int> { ["s"] = 65, ["m"] = 80, ["l"] = 100, ["xl"] = 125, ["xxl"] = 160 };
    // na segunda tela
    public bool Warn { get; set; } = true;
    public bool AutoOpen { get; set; } = true;
    public bool KeepAwake { get; set; } = true;
    public bool Dim { get; set; } = true;
    /// <summary>Um clique em Jogando não tira o foco do emulador.</summary>
    public bool KeepFocus { get; set; } = true;
    public bool FullScreen { get; set; }
    /// <summary>A perdível do aviso que a pessoa disse que vai tentar, em cada jogo: fica na frente.</summary>
    public Dictionary<int, int> Trying { get; set; } = [];
    /// <summary>As puladas em cada jogo, da primeira à última.</summary>
    public Dictionary<int, List<int>> Skipped { get; set; } = [];
}

public sealed class Settings
{
    public const int DefaultUnlock = 5, DefaultProfile = 60, DefaultFull = 300;
    public const double DefaultSplit = 0.36, DefaultComments = 350;
    static readonly TimeSpan ListMaxAge = TimeSpan.FromDays(7);
    readonly string _file;

    public string Folder { get; }
    public SettingsData Data { get; }
    public GameStatsStore Stats { get; }
    public HashStore Hashes { get; }

    public Settings(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "desktop.json");
        Stats = new(this);
        Hashes = new(this);
        Data = Read<SettingsData>(_file) ?? new();
        // Um arquivo editado à mão não pode virar uma enxurrada de consultas.
        Data.UnlockSeconds = Math.Clamp(Data.UnlockSeconds, 1, 30);
        Data.ProfileSeconds = Math.Clamp(Data.ProfileSeconds, 15, 900);
        Data.FullSeconds = Math.Clamp(Data.FullSeconds, 60, 3600);
        Data.ListSplit = Math.Clamp(Data.ListSplit, 0.1, 0.9);
        Data.CommentsWidth = Math.Clamp(Data.CommentsWidth, 200, 2000);
        Data.UnlockSound = UnlockSound.Fix(Data.UnlockSound, folder);
        Data.Pins ??= [];
        Data.Play ??= new();
        Data.Profile ??= new();
        Data.Collection ??= new();
        Data.Collection.Zoom = Math.Clamp(Data.Collection.Zoom, CollectionOptions.LeastZoom, SizeSlider.Most);
        if (!CollectionOptions.Views.Contains(Data.Collection.View)) Data.Collection.View = CollectionOptions.List;
        if (!CollectionOrder.Groups.Contains(Data.Collection.Group)) Data.Collection.Group = CollectionOrder.ByConsole;
        if (!CollectionOrder.Sets.Contains(Data.Collection.SetOrder)) Data.Collection.SetOrder = CollectionOrder.UnlockedFirst;
        if (!CollectionOrder.All.Contains(Data.Collection.Order)) (Data.Collection.Order, Data.Collection.Down) = (CollectionOrder.Last, true);
        Data.Want ??= new();
        Data.Want.Columns ??= [.. WantOptions.DefaultColumns];
        if (!WantOrder.All.Contains(Data.Want.Order)) (Data.Want.Order, Data.Want.Down) = (WantOrder.Mastery, false);
        Data.Feed ??= new();
        Data.Feed.Hidden ??= [];
        Data.Feed.Zoom = Math.Clamp(Data.Feed.Zoom, FeedOptions.LeastZoom, SizeSlider.Most);
        Data.Play.Trying ??= [];
        Data.Play.Skipped ??= [];
        if (!PlayOrder.All.Contains(Data.Play.Order)) Data.Play.Order = PlayOrder.ByTime;
        if (PlayOptions.OldSizes.TryGetValue(Data.Play.TextSize ?? "", out var size)) Data.Play.Zoom = size;
        Data.Play.TextSize = null;
        Data.Play.Zoom = Math.Clamp(Data.Play.Zoom, PlayOptions.LeastZoom, SizeSlider.Most);
        Data.Want.Zoom = Math.Clamp(Data.Want.Zoom, WantOptions.LeastZoom, SizeSlider.Most);
        Data.Skin = Skin.Normalize(Data.Skin);
        Data.SiteBackground = Palette.NormalizeSite(Data.SiteBackground);
        Data.Accent = Palette.NormalizeAccent(Data.Accent);
        Data.Background = Palette.NormalizeBackground(Data.Background);
        ForgetUsers();
    }

    /// <summary>
    /// Uma versão de teste guardava os usuários já acompanhados, com as fixadas e as puladas de cada um. Elas voltam para a lista, que é uma só,
    /// e os nomes são apagados do arquivo.
    /// </summary>
    void ForgetUsers()
    {
        if (Data.Unused is not { } unused) return;
        var had = unused.Remove("Others", out var others) | unused.Remove("Account");
        if (!had) return;
        List<PastUser?> past = [];
        try { past = others.ValueKind == JsonValueKind.Array ? others.Deserialize<List<PastUser?>>() ?? [] : []; }
        catch (JsonException) { }
        foreach (var user in past.OfType<PastUser>())
        {
            foreach (var (game, pins) in user.Pins ?? []) Data.Pins[game] = [.. PinsOf(game), .. pins ?? []];
            foreach (var (game, skipped) in user.Skipped ?? []) Data.Play.Skipped[game] = [.. (Data.Play.Skipped.GetValueOrDefault(game) ?? []).Union(skipped ?? [])];
            foreach (var (game, trying) in user.Trying ?? []) Data.Play.Trying.TryAdd(game, trying);
        }
        Save();
    }

    sealed record PastUser(Dictionary<int, HashSet<int>?>? Pins, Dictionary<int, List<int>?>? Skipped, Dictionary<int, int>? Trying);

    public void Save() { if (!_erased) Write(_file, Data); }

    bool _erased;

    /// <summary>
    /// Apaga tudo o que o app guardou, inclusive o que versões anteriores deixaram, e nada além disso: com --dados, a pasta pode ter outras coisas.
    /// Depois, este objeto não grava mais nada. Falso se algo continuou lá, por estar em uso.
    /// </summary>
    public async Task<bool> EraseAsync()
    {
        _erased = true;
        IEnumerable<string> Left() => !Directory.Exists(Folder) ? [] :
            new[] { "desktop.json", "desktop.json.tmp", "desktop_images", "desktop_sounds", "painel.html" }.Select(name => Path.Combine(Folder, name)).Where(Path.Exists)
                .Concat(Directory.GetFiles(Folder, "desktop_*.json")).Concat(Directory.GetFiles(Folder, "desktop_*.json.tmp"));
        // uma imagem pode estar terminando de ser gravada: tenta por até 2 segundos
        for (var attempt = 0; attempt < 10; attempt++)
        {
            foreach (var path in Left().ToList())
                try { if (Directory.Exists(path)) Directory.Delete(path, true); else File.Delete(path); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (!Left().Any()) return true;
            await Task.Delay(200);
        }
        return false;
    }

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
        if (!pins.Remove(achievement))
        {
            pins.Add(achievement);
            // fixar é pedir para vê-la: volta à tela Jogando, se estava pulada, e passa à frente
            if (Data.Play.Skipped.GetValueOrDefault(game)?.Remove(achievement) == true && Data.Play.Skipped[game].Count == 0) Data.Play.Skipped.Remove(game);
            Data.Play.Trying.Remove(game);
        }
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
        var path = PathOf(name);
        if (File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < ListMaxAge
            && Read<List<T>>(path) is { } cached) return cached;
        var data = await fetch();
        Store(name, data);
        return data;
    }

    string PathOf(string name) => Path.Combine(Folder, $"desktop_{name}.json");
    internal T? Load<T>(string name) => Read<T>(PathOf(name));
    internal void Store<T>(string name, T data) { if (!_erased) Write(PathOf(name), data); }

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
