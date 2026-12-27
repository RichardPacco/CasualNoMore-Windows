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

    // O que o card de conquistas mostra, uma por vez, alternando.
    public bool ShowNext { get; set; } = true;
    public bool ShowMissable { get; set; } = true;
    public bool ShowHunting { get; set; } = true;
    public bool ShowLast { get; set; }
    public int Slots() => new[] { ShowNext, ShowMissable, ShowHunting, ShowLast }.Count(on => on);

    public bool Chat { get; set; } = true;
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

    /// <summary>Áreas que o usuário mudou na prévia (x, y, largura e altura), para cada combinação de opções.</summary>
    public Dictionary<string, Dictionary<string, double[]>> Custom { get; set; } = [];
    // "em cima" e "direita" já foram opções; continuam no nome para as posições salvas não se perderem.
    internal string LayoutKey => string.Join(" ", Wide ? "16:9" : "4:3", !Webcam ? "sem webcam" : (WebcamWide ? "webcam 16:9" : "webcam 4:3") + " em cima",
        Chat ? "chat" : "sem chat", "direita") + (Wall ? " grade" : "") + RecentKey;
    // no 16:9 sem chat, as posições salvas antes da opção já contavam com este card
    string RecentKey => Wide && !Chat ? (Recent == true ? "" : " sem recentes") : Recent == true ? " recentes" : "";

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

    /// <summary>As posições em uso: as originais, com as mudanças feitas pelo usuário. As informações ficam por cima dos espaços.</summary>
    public static List<StreamBox> Build(StreamOptions o) =>
        Standard(o).Select(b => Changed(o, b)).OrderBy(b => b.IsHole ? 0 : 1).ToList();

    static List<StreamBox> Standard(StreamOptions o)
    {
        // Medidas exatas de 16:9 e 4:3, para o jogo não precisar ser esticado.
        var (gameW, gameH) = o.Wide ? (1424, 801) : (1376, 1032);
        var x = Gap + gameW + Gap;
        var w = Width - Gap - x;
        const int bottom = Height - Gap;
        var y = Gap;
        var boxes = new List<StreamBox> { new("game", Gap, Gap, gameW, gameH) };

        void Column(string kind, int size)
        {
            boxes.Add(new(kind, x, y, w, size));
            y += size + Gap;
        }

        // Os cards opcionais, deixando pelo menos `rest` de altura para o que vem depois: um embaixo do outro ou, sem espaço, lado a lado.
        void Extras(int rest)
        {
            var kinds = new[] { o.Wall ? "wall" : "", o.Recent == true ? "recent" : "" }.Where(k => k != "").ToList();
            if (kinds.Count == 0) return;
            var size = Math.Min(230, (bottom - y - rest) / kinds.Count - Gap);
            if (kinds.Count == 1 || size >= 110)
            {
                foreach (var kind in kinds) Column(kind, size);
                return;
            }
            var (half, height) = ((w - Gap) / 2, Math.Min(230, bottom - y - rest - Gap));
            boxes.Add(new(kinds[0], x, y, half, height));
            boxes.Add(new(kinds[1], x + half + Gap, y, half, height));
            y += height + Gap;
        }

        var ratio = o.WebcamWide ? 16 / 9.0 : 4 / 3.0;
        var webcam = (int)Math.Round(w / ratio);
        if (o.Webcam) Column("webcam", webcam);
        if (o.Wide)
        {
            var stripY = Gap + gameH + Gap;
            if (o.Chat)
            {
                Extras(290);
                Column("chat", bottom - y);
                boxes.Add(new("progress", Gap, stripY, 380, bottom - stripY));
                boxes.Add(new("targets", Gap + 380 + Gap, stripY, gameW - 380 - Gap, bottom - stripY));
            }
            else if (o.Recent == true)
            {
                Column("progress", 160);
                if (o.Wall) Column("wall", 230);
                Column("targets", bottom - y);
                boxes.Add(new("recent", Gap, stripY, gameW, bottom - stripY));
            }
            else
            {
                if (o.Wall) Column("wall", 230);
                Column("targets", bottom - y);
                boxes.Add(new("progress", Gap, stripY, gameW, bottom - stripY));
            }
        }
        else if (o.Chat)
        {
            Column("progress", 140);
            Column("targets", 172); // uma conquista por vez
            Extras(Math.Max(160, (int)((bottom - y) * 0.55))); // sem apertar demais o chat
            Column("chat", bottom - y);
        }
        else
        {
            Column("progress", 150);
            Extras(172);
            Column("targets", bottom - y);
        }
        return boxes;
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
        if (alert.W < 380 || alert.H < 150 || all.Any(b => b.IsHole && Overlap(alert, b)))
            alert = all.Where(b => !b.IsHole).MaxBy(b => (long)b.W * b.H)! with { Kind = "alert" };
        return Scaled(alert, standard);
    }

    static StreamBox Over(StreamOptions o, List<StreamBox> all)
    {
        var over = all.Where(b => o.Wide && !o.Chat ? b.Kind == (o.Recent == true ? "recent" : "progress") : b.Kind is "progress" or "targets").ToList();
        var (left, top) = (over.Min(b => b.X), over.Min(b => b.Y));
        return new("alert", left, top, over.Max(b => b.X + b.W) - left, over.Max(b => b.Y + b.H) - top);
    }

    internal static bool Overlap(StreamBox a, StreamBox b) => a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
    static StreamBox Scaled(StreamBox b, StreamBox standard) =>
        b with { Scale = Math.Round(Math.Min((double)b.W / standard.W, (double)b.H / standard.H), 3) };

    // ---------- tamanho livre ----------

    const double Pull = 20; // distância em que uma borda "gruda" na linha de outra área

    public static bool IsCustom(StreamOptions o) => o.Custom.GetValueOrDefault(o.LayoutKey) is { Count: > 0 };

    /// <summary>Volta às posições originais desta combinação de opções.</summary>
    public static void Reset(StreamOptions o) => o.Custom.Remove(o.LayoutKey);

    /// <summary>Guarda a posição escolhida.</summary>
    public static void Keep(StreamOptions o, StreamBox box)
    {
        if (o.Custom.GetValueOrDefault(o.LayoutKey) is not { } mine) o.Custom[o.LayoutKey] = mine = [];
        mine[box.Kind] = [box.X, box.Y, box.W, box.H];
    }

    static StreamBox Changed(StreamOptions o, StreamBox standard)
    {
        if (o.Custom.GetValueOrDefault(o.LayoutKey)?.GetValueOrDefault(standard.Kind) is not { Length: 4 } saved) return standard;
        // o arquivo pode ter sido editado à mão
        var v = saved.Select(n => double.IsFinite(n) ? Math.Clamp(n, 0, Width) : 0).ToArray();
        return Scaled(Shape(o, standard.Kind, v[0], v[1], v[2], v[3]), standard);
    }

    /// <summary>A mesma área, com o conteúdo no tamanho que ela pede. Para desenhar no meio de um arraste.</summary>
    public static StreamBox Rescale(StreamOptions o, StreamBox box) => Scaled(box, Standard(o).First(b => b.Kind == box.Kind));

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
        var others = Build(o).Where(b => b.Kind != start.Kind).ToList();
        double? Near(double value, IEnumerable<double> lines)
        {
            var moves = lines.Select(l => l - value).Where(d => snap && Math.Abs(d) <= Pull).ToList();
            return moves.Count == 0 ? null : moves.MinBy(Math.Abs);
        }
        double? NearStart(double value, Func<StreamBox, (double From, double To)> side) =>
            Near(value, others.Select(side).SelectMany(s => new[] { s.From, s.To + Gap }).Concat([0, Gap]));
        double? NearEnd(double value, double end, Func<StreamBox, (double From, double To)> side) =>
            Near(value, others.Select(side).SelectMany(s => new[] { s.To, s.From - Gap }).Concat([end, end - Gap]));
        (double, double) Across(StreamBox b) => (b.X, b.X + b.W);
        (double, double) Down(StreamBox b) => (b.Y, b.Y + b.H);

        double left = start.X, top = start.Y, right = start.X + start.W, bottom = start.Y + start.H;
        if (edges == Edges.None)
        {
            double Closest(double? a, double? b) => a == null || b != null && Math.Abs(b.Value) < Math.Abs(a.Value) ? b ?? 0 : a.Value;
            left += dx + Closest(NearStart(left + dx, Across), NearEnd(right + dx, Width, Across));
            top += dy + Closest(NearStart(top + dy, Down), NearEnd(bottom + dy, Height, Down));
            return Shape(o, start.Kind, left, top, start.W, start.H);
        }

        var (minW, minH) = Minimum(start.Kind);
        if (edges.HasFlag(Edges.Left)) left = Math.Clamp(left + dx + (NearStart(left + dx, Across) ?? 0), 0, right - minW);
        if (edges.HasFlag(Edges.Right)) right = Math.Clamp(right + dx + (NearEnd(right + dx, Width, Across) ?? 0), left + minW, Width);
        if (edges.HasFlag(Edges.Top)) top = Math.Clamp(top + dy + (NearStart(top + dy, Down) ?? 0), 0, bottom - minH);
        if (edges.HasFlag(Edges.Bottom)) bottom = Math.Clamp(bottom + dy + (NearEnd(bottom + dy, Height, Down) ?? 0), top + minH, Height);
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
