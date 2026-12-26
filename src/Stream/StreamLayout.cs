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

    public const int DefaultPort = 1337, DefaultTurn = 5;
    public static readonly int[] Turns = [3, 5, 10];
    internal const int OldPort = 4747;
}

/// <summary>Uma área da moldura, em pixels da tela do OBS.</summary>
public sealed record StreamBox(string Kind, int X, int Y, int W, int H)
{
    /// <summary>Espaço transparente: o OBS mostra ali o que estiver por baixo.</summary>
    public bool IsHole => Kind is "game" or "webcam" or "chat";
}

/// <summary>Posição de cada área. Usada pela página do OBS e pela prévia.</summary>
public static class StreamLayout
{
    public static (int Width, int Height) Screen(StreamOptions o) => o.Resolution == 1440 ? (2560, 1440) : (1920, 1080);

    public static List<StreamBox> Build(StreamOptions o)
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

    /// <summary>Onde entra o aviso de desbloqueio: em cima das informações, nunca do jogo, da webcam ou do chat.</summary>
    public static StreamBox Alert(StreamOptions o)
    {
        var all = Build(o);
        var over = all.Where(b => o.Wide && !o.Chat ? b.Kind == "recent" : b.Kind is "progress" or "targets").ToList();
        var (left, top) = (over.Min(b => b.X), over.Min(b => b.Y));
        return new("alert", left, top, over.Max(b => b.X + b.W) - left, over.Max(b => b.Y + b.H) - top);
    }
}
