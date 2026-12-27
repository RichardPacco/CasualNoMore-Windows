using System.Text.Json;

namespace CasualNoMore;

/// <summary>Pontos de partida para a moldura. Mudam as áreas e o visual, não o que é da pessoa: porta, coroa e o que o card mostra.</summary>
public static class StreamModels
{
    public static readonly string[] All = ["classic", "full", "retro", "essential"];

    public static void Apply(string id, StreamOptions o)
    {
        (o.Wide, o.Webcam, o.WebcamWide, o.Chat, o.Wall, o.Recent, o.Opacity, o.Corners) = (true, true, true, true, false, false, 100, StreamOptions.DefaultCorners);
        (o.Game, o.Progress, o.Targets) = (true, true, true);
        void Look(string kind, string format, int opacity)
        {
            var style = o.StyleOf(kind);
            style.Format = format;
            style.SetBackground(opacity);
        }
        Look("targets", "panel", 100);
        Look("progress", "bar", 100);
        Look("recent", "list", 100);
        Look("wall", "grid", 100);
        switch (id)
        {
            case "full": // jogo na tela toda e informações por cima, sem fundo
                o.Chat = false;
                Look("targets", "panel", 0);
                Look("progress", "score", 0);
                Place(new("game", 0, 0, 1920, 1080), new("webcam", 1560, 40, 320, 180), new("progress", 40, 40, 460, 150), new("targets", 40, 850, 820, 190));
                return;
            case "retro":
                (o.Wide, o.Wall, o.Corners) = (false, true, "square");
                Look("targets", "plate", 100);
                Look("progress", "blocks", 100);
                foreach (var kind in CardStyles.Formats.Keys) o.StyleOf(kind).SetScheme("score");
                break;
            case "essential": // só o jogo, com uma faixa embaixo
                (o.Webcam, o.Chat) = (false, false);
                Look("targets", "strip", 100);
                Place(new("game", 168, 24, 1584, 891), new("progress", 168, 939, 420, 117), new("targets", 612, 939, 1140, 117));
                return;
        }
        Place();

        void Place(params StreamBox[] boxes)
        {
            StreamLayout.Reset(o);
            foreach (var box in boxes) StreamLayout.Keep(o, box);
        }
    }

    public static StreamOptions Copy(StreamOptions o) => JsonSerializer.Deserialize<StreamOptions>(JsonSerializer.Serialize(o))!;
}
