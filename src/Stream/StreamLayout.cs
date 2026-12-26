namespace CasualNoMore;

/// <summary>Opções da moldura.</summary>
public sealed class StreamOptions
{
    public bool Enabled { get; set; }
    /// <summary>Jogo 16:9; falso = 4:3.</summary>
    public bool Wide { get; set; } = true;
    public bool Webcam { get; set; } = true;
    /// <summary>Webcam 16:9; falso = 4:3.</summary>
    public bool WebcamWide { get; set; } = true;
    /// <summary>No pé da coluna, em vez do alto.</summary>
    public bool WebcamAtBottom { get; set; }

    // O que o card de conquistas mostra, uma por vez, alternando.
    public bool ShowNext { get; set; } = true;
    public bool ShowMissable { get; set; } = true;
    public bool ShowHunting { get; set; } = true;
    public bool ShowLast { get; set; }
    public int Slots() => new[] { ShowNext, ShowMissable, ShowHunting, ShowLast }.Count(on => on);

    public bool Chat { get; set; } = true;
    public bool ColumnOnRight { get; set; } = true;
    /// <summary>Altura da tela do OBS: 1080 ou 1440.</summary>
    public int Resolution { get; set; } = 1080;
    public int Port { get; set; } = DefaultPort;
    /// <summary>Segundos de cada conquista no card.</summary>
    public int Turn { get; set; } = DefaultTurn;
    /// <summary>Opacidade do fundo da moldura e dos cards, de 0 a 100. O texto fica sempre firme.</summary>
    public int Opacity { get; set; } = 100;

    /// <summary>Áreas que o usuário mudou na prévia (x, y, largura e altura numa tela de 1080), para cada combinação de opções.</summary>
    public Dictionary<string, Dictionary<string, double[]>> Custom { get; set; } = [];
    internal string LayoutKey => string.Join(" ", Wide ? "16:9" : "4:3",
        !Webcam ? "sem webcam" : (WebcamWide ? "webcam 16:9 " : "webcam 4:3 ") + (WebcamAtBottom ? "embaixo" : "em cima"),
        Chat ? "chat" : "sem chat", ColumnOnRight ? "direita" : "esquerda");

    public const int DefaultPort = 1337, DefaultTurn = 5;
    public static readonly int[] Turns = [3, 5, 10];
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
    public static (int Width, int Height) Screen(StreamOptions o) => o.Resolution == 1440 ? (2560, 1440) : (1920, 1080);

    /// <summary>As posições em uso: as originais, com as mudanças feitas pelo usuário. As informações ficam por cima dos espaços.</summary>
    public static List<StreamBox> Build(StreamOptions o) =>
        Standard(o).Select(b => Changed(o, b)).OrderBy(b => b.IsHole ? 0 : 1).ToList();

    static List<StreamBox> Standard(StreamOptions o)
    {
        var (width, height) = Screen(o);
        int Size(double at1080) => (int)Math.Round(at1080 * height / 1080);
        var gap = Size(24);
        // Medidas exatas de 16:9 e 4:3 em cada resolução, para o jogo não precisar ser esticado.
        var (gameW, gameH) = (o.Wide, height) switch
        {
            (true, 1080) => (1424, 801),
            (true, _) => (1904, 1071),
            (false, 1080) => (1376, 1032),
            (false, _) => (1832, 1374),
        };
        var x = gap + gameW + gap;
        var w = width - gap - x;
        var bottom = height - gap;
        var y = gap;
        var boxes = new List<StreamBox> { new("game", gap, gap, gameW, gameH) };

        void Column(string kind, int size)
        {
            boxes.Add(new(kind, x, y, w, size));
            y += size + gap;
        }

        var ratio = o.WebcamWide ? 16 / 9.0 : 4 / 3.0;
        var webcam = (int)Math.Round(w / ratio);
        if (o.Webcam)
        {
            boxes.Add(new("webcam", x, o.WebcamAtBottom ? bottom - webcam : gap, w, webcam));
            // o resto da coluna fica com o que sobrou
            if (o.WebcamAtBottom) bottom -= webcam + gap; else y += webcam + gap;
        }
        var floor = height - gap;
        if (o.Wide)
        {
            var stripY = gap + gameH + gap;
            if (o.Chat)
            {
                Column("chat", bottom - y);
                boxes.Add(new("progress", gap, stripY, Size(380), floor - stripY));
                boxes.Add(new("targets", gap + Size(380) + gap, stripY, gameW - Size(380) - gap, floor - stripY));
            }
            else
            {
                Column("progress", Size(160));
                Column("targets", bottom - y);
                boxes.Add(new("recent", gap, stripY, gameW, floor - stripY));
            }
        }
        else if (o.Chat)
        {
            Column("progress", Size(140));
            Column("targets", Size(172)); // uma conquista por vez
            Column("chat", bottom - y);
        }
        else
        {
            Column("progress", Size(150));
            Column("targets", bottom - y);
        }
        return o.ColumnOnRight ? boxes : boxes.Select(b => b with { X = width - b.X - b.W }).ToList();
    }

    /// <summary>
    /// Onde entra o aviso de desbloqueio: em cima das informações, nunca do jogo, da webcam ou do chat.
    /// Com as áreas mudadas de lugar, se não houver um espaço livre assim, usa o maior card, que já ocupava aquele pedaço.
    /// </summary>
    public static StreamBox Alert(StreamOptions o)
    {
        var standard = Over(o, Standard(o));
        if (!IsCustom(o)) return standard;
        var all = Build(o);
        var alert = Over(o, all);
        var unit = Unit(o);
        if (alert.W < 380 * unit || alert.H < 150 * unit || all.Any(b => b.IsHole && Overlap(alert, b)))
            alert = all.Where(b => !b.IsHole).MaxBy(b => (long)b.W * b.H)! with { Kind = "alert" };
        return Scaled(alert, standard);
    }

    static StreamBox Over(StreamOptions o, List<StreamBox> all)
    {
        var over = all.Where(b => o.Wide && !o.Chat ? b.Kind == "recent" : b.Kind is "progress" or "targets").ToList();
        var (left, top) = (over.Min(b => b.X), over.Min(b => b.Y));
        return new("alert", left, top, over.Max(b => b.X + b.W) - left, over.Max(b => b.Y + b.H) - top);
    }

    static bool Overlap(StreamBox a, StreamBox b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
    static StreamBox Scaled(StreamBox b, StreamBox standard) =>
        b with { Scale = Math.Round(Math.Min((double)b.W / standard.W, (double)b.H / standard.H), 3) };

    // ---------- tamanho livre ----------

    const double Gap = 24, Pull = 20; // distância em que uma borda "gruda" na linha de outra área
    static double Unit(StreamOptions o) => o.Resolution == 1440 ? 1440 / 1080.0 : 1;

    public static bool IsCustom(StreamOptions o) => o.Custom.GetValueOrDefault(o.LayoutKey) is { Count: > 0 };

    /// <summary>Volta às posições originais desta combinação de opções.</summary>
    public static void Reset(StreamOptions o) => o.Custom.Remove(o.LayoutKey);

    /// <summary>Guarda a posição escolhida. Vale para 1080p e 1440p.</summary>
    public static void Keep(StreamOptions o, StreamBox box)
    {
        if (o.Custom.GetValueOrDefault(o.LayoutKey) is not { } mine) o.Custom[o.LayoutKey] = mine = [];
        mine[box.Kind] = new double[] { box.X, box.Y, box.W, box.H }.Select(v => Math.Round(v / Unit(o), 3)).ToArray();
    }

    static StreamBox Changed(StreamOptions o, StreamBox standard)
    {
        if (o.Custom.GetValueOrDefault(o.LayoutKey)?.GetValueOrDefault(standard.Kind) is not { Length: 4 } saved) return standard;
        // o arquivo pode ter sido editado à mão
        var v = saved.Select(n => (double.IsFinite(n) ? Math.Clamp(n, 0, 1920) : 0) * Unit(o)).ToArray();
        return Scaled(Shape(o, standard.Kind, v[0], v[1], v[2], v[3]), standard);
    }

    /// <summary>O jogo e a webcam não podem ser distorcidos.</summary>
    static double? Ratio(StreamOptions o, string kind) => kind switch
    {
        "game" => o.Wide ? 16 / 9.0 : 4 / 3.0,
        "webcam" => o.WebcamWide ? 16 / 9.0 : 4 / 3.0,
        _ => null,
    };

    static (double W, double H) Minimum(StreamOptions o, string kind)
    {
        var (w, h) = kind switch { "game" => (480, 0), "webcam" => (160, 0), "chat" => (160, 160), "progress" => (220, 90), _ => (300, 110) };
        return (Math.Floor(w * Unit(o)), Math.Floor(h * Unit(o))); // inteiro: arredondar para cima passaria da tela
    }

    /// <summary>Pixels inteiros, dentro da tela, com o tamanho mínimo e a proporção certa.</summary>
    static StreamBox Shape(StreamOptions o, string kind, double x, double y, double w, double h, Edges held = Edges.None)
    {
        var (width, height) = Screen(o);
        var (minW, minH) = Minimum(o, kind);
        int finalW, finalH;
        if (Ratio(o, kind) is { } ratio)
        {
            w = Math.Clamp(w, minW, Math.Min(width, height * ratio));
            var (a, b) = o.Wide ? (16, 9) : (4, 3);
            var steps = (int)Math.Floor(w / a + 0.01); // só medidas exatas para o jogo
            (finalW, finalH) = kind == "game" ? (steps * a, steps * b) : ((int)Math.Round(w), (int)Math.Round(Math.Round(w) / ratio));
        }
        else (finalW, finalH) = ((int)Math.Round(Math.Clamp(w, minW, width)), (int)Math.Round(Math.Clamp(h, minH, height)));
        // a borda oposta à que foi arrastada não sai do lugar
        if (held.HasFlag(Edges.Left)) x += w - finalW;
        if (held.HasFlag(Edges.Top)) y += h - finalH;
        return new(kind, (int)Math.Round(Math.Clamp(x, 0, width - finalW)), (int)Math.Round(Math.Clamp(y, 0, height - finalH)), finalW, finalH);
    }

    /// <summary>
    /// A área depois de arrastar <paramref name="edges"/> por (dx, dy) a partir de <paramref name="start"/>.
    /// Perto das margens ou da linha de outra área, a borda gruda nela, para o alinhamento sair exato.
    /// </summary>
    public static StreamBox Drag(StreamOptions o, StreamBox start, Edges edges, double dx, double dy, bool snap = true)
    {
        var (width, height) = Screen(o);
        var (gap, reach) = (Gap * Unit(o), Pull * Unit(o));
        var others = Build(o).Where(b => b.Kind != start.Kind).ToList();
        double? Near(double value, IEnumerable<double> lines)
        {
            var moves = lines.Select(l => l - value).Where(d => snap && Math.Abs(d) <= reach).ToList();
            return moves.Count == 0 ? null : moves.MinBy(Math.Abs);
        }
        double? NearStart(double value, Func<StreamBox, (double From, double To)> side) =>
            Near(value, others.Select(side).SelectMany(s => new[] { s.From, s.To + gap }).Concat([0, gap]));
        double? NearEnd(double value, double end, Func<StreamBox, (double From, double To)> side) =>
            Near(value, others.Select(side).SelectMany(s => new[] { s.To, s.From - gap }).Concat([end, end - gap]));
        (double, double) Across(StreamBox b) => (b.X, b.X + b.W);
        (double, double) Down(StreamBox b) => (b.Y, b.Y + b.H);

        double left = start.X, top = start.Y, right = start.X + start.W, bottom = start.Y + start.H;
        if (edges == Edges.None)
        {
            double Closest(double? a, double? b) => a == null || b != null && Math.Abs(b.Value) < Math.Abs(a.Value) ? b ?? 0 : a.Value;
            left += dx + Closest(NearStart(left + dx, Across), NearEnd(right + dx, width, Across));
            top += dy + Closest(NearStart(top + dy, Down), NearEnd(bottom + dy, height, Down));
            return Shape(o, start.Kind, left, top, start.W, start.H);
        }

        var (minW, minH) = Minimum(o, start.Kind);
        if (edges.HasFlag(Edges.Left)) left = Math.Clamp(left + dx + (NearStart(left + dx, Across) ?? 0), 0, right - minW);
        if (edges.HasFlag(Edges.Right)) right = Math.Clamp(right + dx + (NearEnd(right + dx, width, Across) ?? 0), left + minW, width);
        if (edges.HasFlag(Edges.Top)) top = Math.Clamp(top + dy + (NearStart(top + dy, Down) ?? 0), 0, bottom - minH);
        if (edges.HasFlag(Edges.Bottom)) bottom = Math.Clamp(bottom + dy + (NearEnd(bottom + dy, height, Down) ?? 0), top + minH, height);
        var (w, h) = (right - left, bottom - top);
        if (Ratio(o, start.Kind) is { } ratio)
        {
            // Num canto, manda a direção que mais mudou; numa borda, a outra medida acompanha.
            var sideways = (edges & (Edges.Left | Edges.Right)) != 0;
            var upright = (edges & (Edges.Top | Edges.Bottom)) != 0;
            if (upright && (!sideways || Math.Abs(h / start.H - 1) > Math.Abs(w / start.W - 1))) w = h * ratio;
            var roomW = edges.HasFlag(Edges.Left) ? start.X + start.W : width - start.X;
            var roomH = edges.HasFlag(Edges.Top) ? start.Y + start.H : height - start.Y;
            w = Math.Max(minW, Math.Min(w, Math.Min(roomW, roomH * ratio)));
            h = w / ratio;
            left = edges.HasFlag(Edges.Left) ? start.X + start.W - w : start.X;
            top = edges.HasFlag(Edges.Top) ? start.Y + start.H - h : start.Y;
        }
        return Shape(o, start.Kind, left, top, w, h, edges);
    }
}
