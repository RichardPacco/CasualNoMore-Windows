using System.Text.Json.Serialization;

namespace CasualNoMore;

/// <summary>Como a pessoa arrumou as áreas.</summary>
public sealed class Arrangement
{
    /// <summary>De cada área: x, y, largura, altura e as medidas que ela tinha antes de ser mudada, para saber quanto o conteúdo cresceu.</summary>
    public Dictionary<string, double[]> Places { get; set; } = [];
    /// <summary>De trás para a frente. Vazio = a ordem original.</summary>
    public List<string> Order { get; set; } = [];
}

/// <summary>Opções da moldura.</summary>
public sealed class StreamOptions
{
    public bool Enabled { get; set; }
    /// <summary>Jogo 16:9; falso = 4:3.</summary>
    public bool Wide { get; set; } = true;
    // As áreas da moldura: cada uma pode ficar de fora.
    public bool Game { get; set; } = true;
    public bool Webcam { get; set; } = true;
    /// <summary>Webcam 16:9; falso = 4:3.</summary>
    public bool WebcamWide { get; set; } = true;

    // O que o card de conquistas mostra, uma por vez, alternando.
    public bool ShowNext { get; set; } = true;
    public bool ShowMissable { get; set; } = true;
    public bool ShowHunting { get; set; } = true;
    public bool ShowLast { get; set; }
    public int Slots() => new[] { ShowNext, ShowMissable, ShowHunting, ShowLast }.Count(on => on);

    public bool Chat { get; set; } = true;
    public bool Progress { get; set; } = true;
    /// <summary>O card de conquistas.</summary>
    public bool Targets { get; set; } = true;
    // Os avisos que aparecem por cima da moldura.
    public bool UnlockAlert { get; set; } = true;
    public bool MasteryAlert { get; set; } = true;
    public int Port { get; set; } = DefaultPort;
    /// <summary>Segundos de cada conquista no card.</summary>
    public int Turn { get; set; } = DefaultTurn;
    /// <summary>Opacidade da moldura em volta das áreas, de 0 a 100. A de cada card fica em <see cref="Styles"/>.</summary>
    public int Opacity { get; set; } = 100;
    /// <summary>A grade com os ícones de todas as conquistas do jogo.</summary>
    public bool Wall { get; set; }
    /// <summary>As desbloqueadas nesta live. Vazio só em configurações antigas, em que aparecia sozinho no 16:9 sem chat.</summary>
    public bool? Recent { get; set; }
    /// <summary>Os cantos de todas as áreas, do jogo aos cards.</summary>
    public string Corners { get; set; } = DefaultCorners;
    public int Radius => CornerRadius.GetValueOrDefault(Corners, 16);
    /// <summary>A comemoração de set masterizado cobre a tela toda, em vez de usar o lugar do aviso.</summary>
    public bool FullMastery { get; set; }
    /// <summary>Com <see cref="FullMastery"/>: cobre só o jogo, sem passar por cima da webcam e do chat.</summary>
    public bool MasteryOnGame { get; set; }
    /// <summary>O desenho da coroa de masterização, na live e no app.</summary>
    public string Crown { get; set; } = Crowns.Default;
    /// <summary>A aparência de cada card, pelo tipo da área.</summary>
    public Dictionary<string, CardStyle> Styles { get; set; } = [];
    public CardStyle StyleOf(string kind) => Styles.TryGetValue(kind, out var style) ? style : Styles[kind] = CardStyles.Default(kind);
    /// <summary>A borda do jogo, da webcam e do chat.</summary>
    public Dictionary<string, SpaceStyle> Spaces { get; set; } = [];
    public SpaceStyle SpaceOf(string kind) => Spaces.TryGetValue(kind, out var space) ? space : Spaces[kind] = CardStyles.DefaultSpace(kind);

    /// <summary>Posição de cada área e quem fica por cima; null = tudo no lugar original.</summary>
    public Arrangement? Layout { get; set; }

    /// <summary>Uma versão de teste guardou um arranjo para cada formato de jogo. Só é lido.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Arrangement>? Arranged { get; set; }

    /// <summary>Até a 0.5.0, as posições eram guardadas para cada combinação de opções. Só é lido, para a migração.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Dictionary<string, double[]>>? Custom { get; set; }
    // "em cima" e "direita" já foram opções; continuam no nome para as posições salvas não se perderem.
    internal string OldKey => string.Join(" ", Wide ? "16:9" : "4:3", !Webcam ? "sem webcam" : (WebcamWide ? "webcam 16:9" : "webcam 4:3") + " em cima",
        Chat ? "chat" : "sem chat", "direita") + (Wall ? " grade" : "") + RecentKey
        + (Game ? "" : " sem jogo") + (Progress ? "" : " sem progresso") + (Targets ? "" : " sem conquistas");
    // no 16:9 sem chat, as posições salvas antes da opção já contavam com este card
    string RecentKey => Wide && !Chat ? (Recent == true ? "" : " sem recentes") : Recent == true ? " recentes" : "";

    /// <summary>As opções que um nome antigo descreve.</summary>
    internal static StreamOptions FromOldKey(string key)
    {
        var o = new StreamOptions
        {
            Wide = key.StartsWith("16:9"), Webcam = !key.Contains("sem webcam"), WebcamWide = !key.Contains("webcam 4:3"), Chat = !key.Contains("sem chat"), Wall = key.Contains(" grade"),
            Game = !key.Contains("sem jogo"), Progress = !key.Contains("sem progresso"), Targets = !key.Contains("sem conquistas"),
        };
        o.Recent = o.Wide && !o.Chat ? !key.Contains("sem recentes") : key.Contains(" recentes");
        return o;
    }

    /// <summary>Se a área ou o aviso está ligado.</summary>
    public bool Has(string kind) => kind switch
    {
        "game" => Game, "webcam" => Webcam, "chat" => Chat, "progress" => Progress, "targets" => Targets, "wall" => Wall, "recent" => Recent == true,
        "alert" => UnlockAlert, "mastery" => MasteryAlert, _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    internal void Set(string kind, bool on)
    {
        switch (kind)
        {
            case "game": Game = on; break;
            case "webcam": Webcam = on; break;
            case "chat": Chat = on; break;
            case "progress": Progress = on; break;
            case "targets": Targets = on; break;
            case "wall": Wall = on; break;
            case "recent": Recent = on; break;
            case "alert": UnlockAlert = on; break;
            case "mastery": MasteryAlert = on; break;
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    public const int DefaultPort = 1337, DefaultTurn = 5;
    public static readonly int[] Turns = [3, 5, 10];
    public const string DefaultCorners = "round";
    public static readonly Dictionary<string, int> CornerRadius = new() { ["square"] = 0, [DefaultCorners] = 16, ["rounder"] = 40 };
    internal const int OldPort = 4747;
}

/// <summary>Uma área da moldura, em pixels da tela do OBS.</summary>
public sealed record StreamBox(string Kind, int X, int Y, int W, int H)
{
    /// <summary>Espaço transparente: o OBS mostra ali o que estiver por baixo.</summary>
    public bool IsHole => Kind is "game" or "webcam" or "chat";
    /// <summary>Quanto a área cresceu em relação ao tamanho original: acima de 1, o conteúdo cresce junto.</summary>
    public double Scale { get; init; } = 1;
}

/// <summary>As bordas que estão sendo arrastadas; nenhuma = mover a área inteira.</summary>
[Flags]
public enum Edges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

/// <summary>Posição de cada área. Usada pela página do OBS e pela prévia.</summary>
public static class StreamLayout
{
    /// <summary>A moldura é desenhada nesta tela, e a página a amplia para o tamanho da fonte no OBS (1440p, por exemplo).</summary>
    public const int Width = 1920, Height = 1080;
    const int Gap = 24;

    /// <summary>As posições em uso, de trás para a frente: as originais, com as mudanças feitas pela pessoa.</summary>
    public static List<StreamBox> Build(StreamOptions o)
    {
        var order = Order(o);
        return Standard(o).Select(b => Changed(o, b)).OrderBy(b => order.IndexOf(b.Kind)).ToList();
    }

    /// <summary>As medidas que não dependem do que está ligado: o jogo, a coluna ao lado (x e largura) e a faixa embaixo do jogo.</summary>
    static (int GameW, int GameH, int X, int W, int StripY) Measures(bool wide)
    {
        // Medidas exatas de 16:9 e 4:3, para o jogo não precisar ser esticado.
        var (gameW, gameH) = wide ? (1424, 801) : (1376, 1032);
        var x = Gap + gameW + Gap;
        return (gameW, gameH, x, Width - Gap - x, Gap + gameH + Gap);
    }

    const int Bottom = Height - Gap;

    /// <summary>
    /// As posições originais. O que está desligado sai, e o vizinho que se estica ocupa o lugar dele quando dá.
    /// O jogo não muda de tamanho nem de lugar.
    /// </summary>
    static List<StreamBox> Standard(StreamOptions o)
    {
        var (gameW, gameH, x, w, stripY) = Measures(o.Wide);
        var y = Gap;
        var boxes = new List<StreamBox>();
        if (o.Game) boxes.Add(new("game", Gap, Gap, gameW, gameH));

        void Column(string kind, int size)
        {
            if (!o.Has(kind)) return;
            boxes.Add(new(kind, x, y, w, size));
            y += size + Gap;
        }

        // Os cards opcionais, deixando pelo menos `rest` de altura para o que vem depois: um embaixo do outro ou, sem espaço, lado a lado.
        void Extras(int rest)
        {
            var kinds = new[] { "wall", "recent" }.Where(o.Has).ToList();
            if (kinds.Count == 0) return;
            var size = Math.Min(230, (Bottom - y - rest) / kinds.Count - Gap);
            if (kinds.Count == 1 || size >= 110)
            {
                foreach (var kind in kinds) Column(kind, size);
                return;
            }
            var (half, height) = ((w - Gap) / 2, Math.Min(230, Bottom - y - rest - Gap));
            boxes.Add(new(kinds[0], x, y, half, height));
            boxes.Add(new(kinds[1], x + half + Gap, y, half, height));
            y += height + Gap;
        }

        Column("webcam", (int)Math.Round(w / (o.WebcamWide ? 16 / 9.0 : 4 / 3.0)));
        if (o.Wide)
        {
            void Strip(string kind, int from, int width) => boxes.Add(new(kind, from, stripY, width, Bottom - stripY));
            if (o.Chat)
            {
                Extras(290);
                Column("chat", Bottom - y);
                if (o.Progress) Strip("progress", Gap, o.Targets ? 380 : gameW);
                if (o.Targets) Strip("targets", o.Progress ? Gap + 380 + Gap : Gap, o.Progress ? gameW - 380 - Gap : gameW);
            }
            else if (o.Recent == true)
            {
                Column("progress", 160);
                Column("wall", 230);
                Column("targets", Bottom - y);
                Strip("recent", Gap, gameW);
            }
            else
            {
                Column("wall", 230);
                Column("targets", Bottom - y);
                if (o.Progress) Strip("progress", Gap, gameW);
            }
        }
        else if (o.Chat)
        {
            Column("progress", 140);
            Column("targets", 172); // uma conquista por vez
            Extras(Math.Max(160, (int)((Bottom - y) * 0.55))); // sem apertar demais o chat
            Column("chat", Bottom - y);
        }
        else
        {
            Column("progress", 150);
            Extras(o.Targets ? 172 : 0);
            Column("targets", Bottom - y);
        }
        return boxes;
    }

    /// <summary>
    /// Onde entra o aviso de desbloqueio: em cima das informações, nunca do jogo, da webcam ou do chat. Só no 4:3 com chat e sem nenhum card
    /// não há um lugar assim, e ele aparece no alto do chat.
    /// Com as áreas mudadas de lugar, se não houver um espaço livre assim, usa o maior card, que já ocupava aquele pedaço.
    /// </summary>
    public static StreamBox Alert(StreamOptions o)
    {
        var standard = Place(o);
        if (!IsCustom(o)) return standard;
        // o maior lugar que seja só de cards: um deles ou o progresso e as conquistas juntos
        var all = Build(o);
        var cards = all.Where(b => !b.IsHole).ToList();
        var spots = cards.Append(Around(cards.Where(b => b.Kind is "progress" or "targets"))).OfType<StreamBox>();
        static long Size(StreamBox b) => (long)b.W * b.H;
        var alert = spots.Where(s => s.W >= 380 && s.H >= 150 && !all.Any(b => b.IsHole && Overlap(s, b))).MaxBy(Size) ?? cards.MaxBy(Size);
        if (alert != null) return Scaled(alert with { Kind = "alert" }, standard.W, standard.H);
        // sem nenhum card: a faixa embaixo do jogo, se estiver livre
        return all.Any(b => Overlap(standard, b)) && !all.Any(b => Overlap(Strip(), b)) ? Strip() : standard;
    }

    static StreamBox Strip()
    {
        var (gameW, _, _, _, stripY) = Measures(true);
        return new("alert", Gap, stripY, gameW, Bottom - stripY);
    }

    /// <summary>O lugar do aviso nas posições originais.</summary>
    static StreamBox Place(StreamOptions o)
    {
        var (_, _, x, w, _) = Measures(o.Wide);
        if (o.Wide) return Strip(); // nunca tem webcam nem chat
        var all = Standard(o);
        if (o.Chat) return Around(all.Where(b => o.Progress && o.Targets ? b.Kind is "progress" or "targets" : !b.IsHole)) ?? new("alert", x, all.First(b => b.Kind == "chat").Y, w, 336);
        var top = all.Find(b => b.Kind == "webcam") is { } cam ? cam.Y + cam.H + Gap : Gap;
        return new("alert", x, top, w, Bottom - top);
    }

    /// <summary>O retângulo em volta de todas; null se não há nenhuma.</summary>
    static StreamBox? Around(IEnumerable<StreamBox> boxes)
    {
        var over = boxes.ToList();
        if (over.Count == 0) return null;
        var (left, top) = (over.Min(b => b.X), over.Min(b => b.Y));
        return new("alert", left, top, over.Max(b => b.X + b.W) - left, over.Max(b => b.Y + b.H) - top);
    }

    internal static bool Overlap(StreamBox a, StreamBox b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
    static StreamBox Scaled(StreamBox b, double originalW, double originalH) =>
        b with { Scale = Math.Round(Math.Min(b.W / originalW, b.H / originalH), 3) };

    // ---------- tamanho livre ----------

    const double Pull = 20; // distância em que uma borda "gruda" na linha de outra área

    static bool Same(StreamBox a, StreamBox b) => (a.X, a.Y, a.W, a.H) == (b.X, b.Y, b.W, b.H);

    /// <summary>Alguma área está fora da posição original dela.</summary>
    public static bool IsCustom(StreamOptions o)
    {
        if (o.Layout == null) return false;
        var standard = Standard(o);
        return Build(o).Any(b => !Same(b, standard.First(x => x.Kind == b.Kind)));
    }

    /// <summary>Volta tudo às posições e à ordem originais.</summary>
    public static void Reset(StreamOptions o) => o.Layout = null;

    static Arrangement Mine(StreamOptions o) => o.Layout ??= new();

    static bool IsWide(StreamOptions o, string kind) => kind == "game" ? o.Wide : o.WebcamWide;

    // o jogo e a webcam têm um tamanho para cada proporção
    static string Key(StreamOptions o, string kind) => kind is "game" or "webcam" && !IsWide(o, kind) ? kind + " 4:3" : kind;

    static double[]? Saved(StreamOptions o, string kind) =>
        o.Layout?.Places.GetValueOrDefault(Key(o, kind)) is { Length: 4 or 6 } saved ? saved : null;

    /// <summary>As medidas que contam como tamanho normal do conteúdo. Não mudam depois que a área é mexida pela primeira vez.</summary>
    static (double W, double H) Original(StreamOptions o, StreamBox box) =>
        Saved(o, box.Kind) is { Length: 6 } saved && saved[4] >= 1 && saved[5] >= 1 ? (saved[4], saved[5])
        : Standard(o).Find(b => b.Kind == box.Kind) is { } standard ? (standard.W, standard.H) : (box.W, box.H);

    /// <summary>Guarda a posição da área, que passa a ser dela, esteja o que estiver ligado.</summary>
    public static void Keep(StreamOptions o, StreamBox box)
    {
        var (w, h) = Original(o, box);
        Mine(o).Places[Key(o, box.Kind)] = [box.X, box.Y, box.W, box.H, w, h];
    }

    /// <summary>Guarda a posição de tudo o que está na tela, para nada andar com a mudança que vem a seguir.</summary>
    static void Hold(StreamOptions o) { foreach (var box in Build(o)) Keep(o, box); }

    /// <summary>Liga ou desliga uma área ou um aviso. As outras não saem do lugar, e a que volta aparece onde estava.</summary>
    public static void Toggle(StreamOptions o, string kind, bool on)
    {
        if (kind is "alert" or "mastery") { o.Set(kind, on); return; }
        Hold(o);
        o.Set(kind, on);
        if (on && Saved(o, kind) == null) Keep(o, Free(o, kind));
    }

    /// <summary>Muda a proporção do jogo ou da webcam, sem sair do lugar nem mexer nas outras áreas: a nova cabe onde estava a antiga.</summary>
    public static void SetRatio(StreamOptions o, string kind, bool wide)
    {
        if (IsWide(o, kind) == wide) return;
        Hold(o);
        var now = Build(o).Find(b => b.Kind == kind);
        if (kind == "game") o.Wide = wide; else o.WebcamWide = wide;
        if (now == null) return; // fora da moldura
        if (Saved(o, kind) is { } before && (before[0], before[1]) == (now.X, now.Y)) return; // ida e volta não encolhe
        Keep(o, Shape(o, kind, now.X, now.Y, Math.Min(now.W, now.H * Ratio(o, kind)!.Value), 0));
    }

    /// <summary>
    /// Onde pôr uma área que aparece pela primeira vez: no lugar original, se estiver livre, ou no espaço vazio mais perto dele, nem que seja um
    /// pouco menor. Sem espaço nenhum, no lugar original mesmo, por cima ou por baixo do que estiver lá.
    /// </summary>
    static StreamBox Free(StreamOptions o, string kind)
    {
        var standard = Standard(o).First(b => b.Kind == kind);
        var others = Build(o).Where(b => b.Kind != kind).ToList();
        if (!others.Any(b => Overlap(standard, b))) return standard;
        foreach (var part in new[] { 1, 0.8, 0.6 })
        {
            var size = Shape(o, kind, 0, 0, standard.W * part, standard.H * part);
            // alinhada às margens ou às outras áreas
            var xs = others.SelectMany(b => new[] { b.X, b.X + b.W - size.W, b.X + b.W + Gap, b.X - Gap - size.W }).Concat([Gap, Width - Gap - size.W]);
            var ys = others.SelectMany(b => new[] { b.Y, b.Y + b.H - size.H, b.Y + b.H + Gap, b.Y - Gap - size.H }).Concat([Gap, Height - Gap - size.H]);
            var free = (from x in xs.Distinct() from y in ys.Distinct() select size with { X = x, Y = y })
                .Where(b => b.X >= 0 && b.Y >= 0 && b.X + b.W <= Width && b.Y + b.H <= Height)
                .Where(b => !others.Any(other => Overlap(b with { X = b.X - Gap + 1, Y = b.Y - Gap + 1, W = b.W + 2 * Gap - 2, H = b.H + 2 * Gap - 2 }, other)))
                .MinBy(b => Math.Pow(b.X - standard.X, 2) + Math.Pow(b.Y - standard.Y, 2));
            if (free != null) return free;
        }
        return standard;
    }

    static StreamBox Changed(StreamOptions o, StreamBox standard)
    {
        if (Saved(o, standard.Kind) is not { } saved) return standard;
        // o arquivo pode ter sido editado à mão
        var v = saved.Take(4).Select(n => double.IsFinite(n) ? Math.Clamp(n, 0, Width) : 0).ToArray();
        return Rescale(o, Shape(o, standard.Kind, v[0], v[1], v[2], v[3]));
    }

    /// <summary>A mesma área, com o conteúdo no tamanho que ela pede.</summary>
    public static StreamBox Rescale(StreamOptions o, StreamBox box)
    {
        var (w, h) = Original(o, box);
        return Scaled(box, w, h);
    }

    // ---------- quem fica por cima ----------

    /// <summary>De trás para a frente: os espaços embaixo e as informações por cima.</summary>
    static readonly string[] Layers = ["game", "webcam", "chat", "recent", "wall", "progress", "targets"];

    /// <summary>Todas as áreas, ligadas ou não, de trás para a frente.</summary>
    public static List<string> Order(StreamOptions o)
    {
        var order = (o.Layout?.Order ?? []).Where(Layers.Contains).Distinct().ToList();
        for (var i = 0; i < Layers.Length; i++) // o que falta entra logo acima do vizinho original
            if (!order.Contains(Layers[i])) order.Insert(i == 0 ? 0 : order.IndexOf(Layers[i - 1]) + 1, Layers[i]);
        return order;
    }

    /// <summary>A próxima área ligada na direção pedida, ou null se já é a última.</summary>
    static string? Neighbor(StreamOptions o, string kind, bool forward)
    {
        var order = Order(o);
        if (!forward) order.Reverse();
        return order.Skip(order.IndexOf(kind) + 1).FirstOrDefault(o.Has);
    }

    public static bool CanMove(StreamOptions o, string kind, bool forward) => Neighbor(o, kind, forward) != null;

    /// <summary>Passa a área para a frente ou para trás da próxima que está ligada.</summary>
    public static void Move(StreamOptions o, string kind, bool forward)
    {
        if (Neighbor(o, kind, forward) is not { } next) return;
        Hold(o); // mudar a ordem também é arrumar: o resto fica como está
        var order = Order(o);
        order.Remove(kind);
        order.Insert(order.IndexOf(next) + (forward ? 1 : 0), kind);
        Mine(o).Order = order;
    }

    // ---------- posições antigas ----------

    /// <summary>
    /// Junta as posições que eram de cada combinação em uma por área. O que está na tela continua igual;
    /// o que está desligado usa a combinação mais parecida.
    /// </summary>
    internal static void Migrate(StreamOptions o)
    {
        var (old, arranged) = (o.Custom, o.Arranged);
        (o.Custom, o.Arranged) = (null, null);
        if (o.Layout is not (null or { Places: not null, Order: not null })) o.Layout = null; // editado à mão
        if (o.Layout != null) return;
        if (arranged?.GetValueOrDefault(o.Wide ? "16:9" : "4:3") is { Places: not null, Order: not null } saved)
        {
            o.Layout = saved;
            if (!o.Wide && saved.Places.Remove("game", out var game)) saved.Places["game 4:3"] = game;
            return;
        }
        var combinations = (old ?? []).Where(p => p.Value is { Count: > 0 }).Select(p => (p.Key, Options: StreamOptions.FromOldKey(p.Key), Places: p.Value)).Where(c => c.Options.OldKey == c.Key).ToList();
        if (combinations.Count == 0) return;
        static double[] Place(double[] at, StreamBox standard) => [at[0], at[1], at[2], at[3], standard.W, standard.H];
        // primeiro, o que está na tela, com ou sem mudança
        var now = old!.GetValueOrDefault(o.OldKey);
        var boxes = Standard(o);
        var mine = o.Layout = new() { Order = boxes.OrderBy(b => b.IsHole ? 0 : 1).Select(b => b.Kind).ToList() };
        foreach (var b in boxes) mine.Places[Key(o, b.Kind)] = Place(now?.GetValueOrDefault(b.Kind) is { Length: 4 } at ? at : [b.X, b.Y, b.W, b.H], b);
        int Likeness(StreamOptions other) => new[] { "game", "webcam", "chat", "progress", "targets", "wall", "recent" }.Count(k => other.Has(k) == o.Has(k)) + (other.WebcamWide == o.WebcamWide ? 1 : 0) + (other.Wide == o.Wide ? 10 : 0);
        foreach (var c in combinations.OrderByDescending(c => Likeness(c.Options)))
            foreach (var b in Standard(c.Options))
                if (c.Places.GetValueOrDefault(b.Kind) is { Length: 4 } at) mine.Places.TryAdd(Key(c.Options, b.Kind), Place(at, b));
    }

    /// <summary>O jogo e a webcam não podem ser distorcidos.</summary>
    static double? Ratio(StreamOptions o, string kind) => kind switch
    {
        "game" => o.Wide ? 16 / 9.0 : 4 / 3.0,
        "webcam" => o.WebcamWide ? 16 / 9.0 : 4 / 3.0,
        _ => null,
    };

    static (int W, int H) Minimum(string kind) => kind switch
    {
        "game" => (480, 0), "webcam" => (160, 0), "chat" => (160, 160), "progress" => (220, 90), "wall" => (160, 90), "recent" => (220, 90), _ => (300, 110),
    };

    /// <summary>Pixels inteiros, dentro da tela, com o tamanho mínimo e a proporção certa.</summary>
    static StreamBox Shape(StreamOptions o, string kind, double x, double y, double w, double h, Edges held = Edges.None)
    {
        var (minW, minH) = Minimum(kind);
        int finalW, finalH;
        if (Ratio(o, kind) is { } ratio)
        {
            w = Math.Clamp(w, minW, Math.Min(Width, Height * ratio));
            var (a, b) = o.Wide ? (16, 9) : (4, 3);
            var steps = (int)Math.Floor(w / a + 0.01); // só medidas exatas para o jogo
            (finalW, finalH) = kind == "game" ? (steps * a, steps * b) : ((int)Math.Round(w), (int)Math.Round(Math.Round(w) / ratio));
        }
        else (finalW, finalH) = ((int)Math.Round(Math.Clamp(w, minW, Width)), (int)Math.Round(Math.Clamp(h, minH, Height)));
        // a borda oposta à que foi arrastada não sai do lugar
        if (held.HasFlag(Edges.Left)) x += w - finalW;
        if (held.HasFlag(Edges.Top)) y += h - finalH;
        return new(kind, (int)Math.Round(Math.Clamp(x, 0, Width - finalW)), (int)Math.Round(Math.Clamp(y, 0, Height - finalH)), finalW, finalH);
    }

    /// <summary>
    /// A área depois de arrastar <paramref name="edges"/> por (dx, dy) a partir de <paramref name="start"/>.
    /// Perto das margens ou da linha de outra área, a borda gruda nela, para o alinhamento sair exato.
    /// </summary>
    public static StreamBox Drag(StreamOptions o, StreamBox start, Edges edges, double dx, double dy, bool snap = true)
    {
        if (dx == 0 && dy == 0) return start;
        var others = Build(o).Where(b => b.Kind != start.Kind).ToList();
        // a linha nunca puxa mais do que a pessoa moveu: senão, um toque de leve já faria a área pular
        double? Near(double value, double moved, IEnumerable<double> lines)
        {
            var moves = lines.Select(l => l - value).Where(d => snap && Math.Abs(d) <= Math.Min(Pull, Math.Abs(moved))).ToList();
            return moves.Count == 0 ? null : moves.MinBy(Math.Abs);
        }
        double? NearStart(double value, double moved, Func<StreamBox, (double From, double To)> side) =>
            Near(value, moved, others.Select(side).SelectMany(s => new[] { s.From, s.To + Gap }).Concat([0, Gap]));
        double? NearEnd(double value, double moved, double end, Func<StreamBox, (double From, double To)> side) =>
            Near(value, moved, others.Select(side).SelectMany(s => new[] { s.To, s.From - Gap }).Concat([end, end - Gap]));
        (double, double) Across(StreamBox b) => (b.X, b.X + b.W);
        (double, double) Down(StreamBox b) => (b.Y, b.Y + b.H);

        double left = start.X, top = start.Y, right = start.X + start.W, bottom = start.Y + start.H;
        if (edges == Edges.None)
        {
            double Closest(double? a, double? b) => a == null || b != null && Math.Abs(b.Value) < Math.Abs(a.Value) ? b ?? 0 : a.Value;
            left += dx + Closest(NearStart(left + dx, dx, Across), NearEnd(right + dx, dx, Width, Across));
            top += dy + Closest(NearStart(top + dy, dy, Down), NearEnd(bottom + dy, dy, Height, Down));
            return Shape(o, start.Kind, left, top, start.W, start.H);
        }

        var (minW, minH) = Minimum(start.Kind);
        if (edges.HasFlag(Edges.Left)) left = Math.Clamp(left + dx + (NearStart(left + dx, dx, Across) ?? 0), 0, right - minW);
        if (edges.HasFlag(Edges.Right)) right = Math.Clamp(right + dx + (NearEnd(right + dx, dx, Width, Across) ?? 0), left + minW, Width);
        if (edges.HasFlag(Edges.Top)) top = Math.Clamp(top + dy + (NearStart(top + dy, dy, Down) ?? 0), 0, bottom - minH);
        if (edges.HasFlag(Edges.Bottom)) bottom = Math.Clamp(bottom + dy + (NearEnd(bottom + dy, dy, Height, Down) ?? 0), top + minH, Height);
        var (w, h) = (right - left, bottom - top);
        if (Ratio(o, start.Kind) is { } ratio)
        {
            // Num canto, manda a direção que mais mudou; numa borda, a outra medida acompanha.
            var sideways = (edges & (Edges.Left | Edges.Right)) != 0;
            var upright = (edges & (Edges.Top | Edges.Bottom)) != 0;
            if (upright && (!sideways || Math.Abs(h / start.H - 1) > Math.Abs(w / start.W - 1))) w = h * ratio;
            var roomW = edges.HasFlag(Edges.Left) ? start.X + start.W : Width - start.X;
            var roomH = edges.HasFlag(Edges.Top) ? start.Y + start.H : Height - start.Y;
            w = Math.Max(minW, Math.Min(w, Math.Min(roomW, roomH * ratio)));
            h = w / ratio;
            left = edges.HasFlag(Edges.Left) ? start.X + start.W - w : start.X;
            top = edges.HasFlag(Edges.Top) ? start.Y + start.H - h : start.Y;
        }
        return Shape(o, start.Kind, left, top, w, h, edges);
    }
}
