using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace CasualNoMore;

/// <summary>
/// Desenha os cards da prévia com o conteúdo do momento. Segue as medidas e as regras de overlay.html: o texto usa as linhas que
/// couberem e, antes de cortar, a letra diminui um pouco.
/// </summary>
sealed class CardPainter(StreamController stream, ImageCache images)
{
    static readonly (int Name, int Text)[] Lines = [(4, 8), (4, 6), (4, 4), (3, 4), (3, 3), (2, 3), (2, 2), (1, 2)];
    static readonly FontFamily Pixel = new(new Uri("pack://application:,,,/"), "/CasualNoMore;component/Assets/Fonts/#Jersey 20");
    static FontFamily Body => (FontFamily)Application.Current.FindResource("Body");
    Mastery? Won => Mastery.From(stream.Game);
    static FontFamily Display => (FontFamily)Application.Current.FindResource("Display");

    /// <summary>O que vale para o card que está sendo desenhado.</summary>
    sealed record Pen(CardStyle Style, CardColors Colors, double W, double H, bool Compact, (int Name, int Text) Lines)
    {
        public Brush Ink { get; } = Theme.Brush(Colors.Name);
        public Brush Soft { get; } = Theme.Brush(Colors.Text);
        public Brush Accent { get; } = Theme.Brush(Colors.Accent);
        public Brush Line { get; } = Theme.Brush(Colors.Line);
        /// <summary>Uma cor do app, ou o destaque quando o card tem cores próprias.</summary>
        public Brush Tint(string name) => Colors.Themed ? Theme.Brush(Theme.Colors[name]) : Accent;
        public bool Pixelated => Style.Format == "arcade";
    }

    public FrameworkElement Paint(StreamBox box)
    {
        var o = stream.Options;
        // No WPF, o canto vale para o meio da borda; na página, para o lado de fora.
        CornerRadius Radius(int thick) => new(Math.Max(0, Math.Min(o.Radius, Math.Min(box.W, box.H) / 2.0) - thick / 2.0));
        if (box.IsHole)
        {
            var (space, game) = (o.SpaceOf(box.Kind), box.Kind == "game");
            var width = space.Border ? CardStyles.Thickness(space) : 0;
            return new Border
            {
                Width = box.W, Height = box.H, CornerRadius = Radius(width), Background = game ? Scene : Theme.Brush(Theme.Colors["Hover"]), BorderThickness = new(width),
                BorderBrush = Theme.Brush(CardStyles.BorderColor(space, Theme.Colors["Line"], Theme.Colors["Accent"])),
                Child = game ? null : new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new(16, 8, 16, 8), Child = Text(Lang.T("area_" + box.Kind), 46, Theme.Brush(Theme.Colors["Ink"]), FontWeights.SemiBold) },
            };
        }

        var gold = box.Kind == "mastery";
        var style = gold ? new CardStyle { Format = "panel" } : o.StyleOf(box.Kind == "alert" ? "targets" : box.Kind);
        var colors = gold ? Golden : CardStyles.Colors(style, Theme.Colors);
        var alert = box.Kind == "alert";
        // o aviso tem borda dourada e, com as cores do app, fundo e texto próprios
        var original = alert ? colors.Themed ? Theme.Colors["Gold"] : colors.Accent : colors.Line;
        var line = !style.Border ? Brushes.Transparent : Theme.Brush(Won != null && box.Kind == "progress" ? "#F5B120" : CardStyles.BorderColor(style, original, colors.Accent));
        if (alert && colors.Themed) colors = colors with { Back = Theme.Colors["GoldSoft"], Text = colors.Name };
        var thick = gold ? 5 : CardStyles.Thickness(style, alert);
        var content = Fit(box, style, colors, thick);
        return new Border
        {
            Width = box.W, Height = box.H, CornerRadius = Radius(thick), ClipToBounds = true, BorderThickness = new(thick), BorderBrush = line,
            Background = Theme.Brush($"#{style.Opacity * 255 / 100:X2}{colors.Back[1..]}"), Child = content,
        };
    }

    FrameworkElement Fit(StreamBox box, CardStyle style, CardColors colors, int thick)
    {
        var first = Math.Clamp(box.Scale, 1, 3);
        // uma borda mais grossa que a original tira espaço do conteúdo
        double w = (box.W - 2 * (thick - 2)) / first, h = (box.H - 2 * (thick - 2)) / first;
        double innerW = Math.Max(1, box.W - 2 * thick) / first, innerH = Math.Max(1, box.H - 2 * thick) / first;
        var (padX, padY) = box.Kind is "alert" or "mastery" ? (w < 700 ? 24 : 40, 8) : style.Format == "pill" ? (32, 8) : (24, 16);
        FrameworkElement? Try(double zoom, bool compact, (int, int) lines)
        {
            var pen = new Pen(style, colors, w, h, compact, lines);
            var (element, dots) = Draw(box.Kind, pen);
            if (style.Outline) Outline(element, Theme.Brush(colors.Edge));
            var room = new Size(Math.Max(1, innerW / zoom - 2 * padX), Math.Max(1, innerH / zoom - 2 * padY - (dots ? 20 : 0)));
            element.Measure(new(room.Width, double.PositiveInfinity));
            var fits = element.DesiredSize.Height <= room.Height + 1;
            if (!fits && zoom > 0.4) return null;
            element.VerticalAlignment = VerticalAlignment.Center;
            var inside = new Grid { Width = innerW / zoom, Height = innerH / zoom, Children = { new Border { Padding = new(padX, padY, padX, padY), Child = element } } };
            if (dots) inside.Children.Add(Won != null ? Dots(pen, 3, 0) : Dots(pen, stream.Targets().Count, Shown(stream.Targets())));
            return new Viewbox { Child = inside, Stretch = Stretch.Fill };
        }
        foreach (var zoom in new[] { 1, 0.92, 0.85 })
            foreach (var compact in new[] { false, true })
                if (Try(zoom, compact, (0, 0)) is { } whole) return whole; // 0 = quantas linhas precisar
        for (var zoom = 1.0; ; zoom = Math.Max(0.4, zoom * 0.94))
            foreach (var lines in Lines)
                if (Try(zoom, true, lines) is { } cut) return cut;
    }

    (FrameworkElement Element, bool Dots) Draw(string kind, Pen p) => kind switch
    {
        "alert" or "mastery" => (Notice(p, kind == "mastery"), false),
        "progress" => (Progress(p), false),
        "recent" => (Recent(p), false),
        "wall" => (Wall(p), false),
        _ when Won is { } mastery => (Facts(p, mastery), p.W <= 700 && p.H is > 150 and <= 300),
        _ => (Target(p), stream.Targets().Count > 1 && p.H > 150 && p.Style.Format != "pill"),
    };

    // ---------- peças ----------

    /// <param name="lines">0 = quantas precisar.</param>
    static OutlinedText Text(string text, double size, Brush brush, FontWeight? weight = null, FontFamily? font = null, int lines = 0, double height = 1.3, bool single = false) =>
        new(text, size, brush, new(font ?? Body, FontStyles.Normal, font == Pixel ? FontWeights.Normal : weight ?? FontWeights.Normal, FontStretches.Normal), height, lines) { Single = single }; // a pixelada só tem um peso

    static void Outline(DependencyObject element, Brush edge)
    {
        if (element is OutlinedText text) text.Edge ??= edge;
        foreach (var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>()) Outline(child, edge);
    }

    Border Badge(string path, double size, Brush border, double corner = 0.19, double thick = 3)
    {
        var brush = new ImageBrush { Stretch = Stretch.UniformToFill };
        _ = Load();
        var round = stream.Options.Radius == 0 ? 0 : size * corner;
        return new Border
        {
            Width = size, Height = size, CornerRadius = new(round), BorderBrush = border, BorderThickness = new(thick), Background = Theme.Brush(Theme.Colors["Card"]), VerticalAlignment = VerticalAlignment.Center,
            Child = new Border { CornerRadius = new(Math.Max(0, round - thick)), Background = brush },
        };
        async Task Load() => brush.ImageSource = await images.GetAsync(path); // já baixada: preenche na hora
    }

    static Grid Row(double gap, params (FrameworkElement Element, bool Stretch)[] parts)
    {
        var grid = new Grid();
        for (var i = 0; i < parts.Length; i++)
        {
            var (element, stretch) = parts[i];
            grid.ColumnDefinitions.Add(new() { Width = stretch ? new(1, GridUnitType.Star) : GridLength.Auto });
            element.VerticalAlignment = VerticalAlignment.Center;
            if (i > 0) element.Margin = new(gap, 0, 0, 0);
            Grid.SetColumn(element, i);
            grid.Children.Add(element);
        }
        return grid;
    }

    static StackPanel Column(double gap, params FrameworkElement?[] parts)
    {
        var panel = new StackPanel();
        foreach (var part in parts)
        {
            if (part == null) continue;
            if (gap > 0 && panel.Children.Count > 0) part.Margin = new(part.Margin.Left, gap, part.Margin.Right, part.Margin.Bottom);
            panel.Children.Add(part);
        }
        return panel;
    }

    static T Center<T>(T element) where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;
        if (element is OutlinedText text) text.Align = TextAlignment.Center;
        if (element is Panel panel and not WrapPanel) foreach (FrameworkElement child in panel.Children) Center(child);
        return element;
    }

    /// <summary>A que o card mostra na prévia, que não alterna: a caçada, se houver.</summary>
    static int Shown(List<(string Kind, Achievement Achievement)> targets) => Math.Max(0, targets.FindIndex(t => t.Kind == "hunting"));

    static StackPanel Dots(Pen p, int count, int on)
    {
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 22, 14) };
        for (var i = 0; i < count; i++) dots.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new(8, 0, 0, 0), Fill = i == on ? p.Ink : p.Line });
        return dots;
    }

    static Path Glyph(string shape, Brush color) => new() { Data = (Geometry)Application.Current.FindResource(shape), Stroke = color, StrokeThickness = 2, Stretch = Stretch.Uniform, Width = 20, Height = 20 };

    Image Crown(double size) => new() { Source = Crowns.Image(stream.Options.Crown), Width = size, Height = size };

    // ---------- cards ----------

    FrameworkElement Target(Pen p)
    {
        var targets = stream.Targets();
        if (targets.Count == 0)
            return Text(Lang.T(stream.Game is not { } game ? "noGame" : game.Achievements.Count > 0 && game.Achievements.Values.All(a => a.Unlocked) ? "streamAllDone" : "streamEmpty"), 19, p.Soft);
        var (kind, a) = targets[Shown(targets)];
        var percent = AchievementItem.Percent(Math.Max(a.NumAwarded, a.NumAwardedHardcore), stream.Game!.Players);
        var tint = p.Tint("Rarity" + AchievementItem.TierOf(percent));
        var (wide, tall, format) = (p.W > 700 && p.H > 170, p.W <= 700 && p.H > 300, p.Style.Format);
        if (format == "poster") (wide, tall) = p.W > p.H * 1.5 ? (wide, false) : (false, true);
        var pixel = p.Pixelated;
        var (nameSize, textSize, slotSize) = (wide, tall, pixel) switch
        {
            (true, _, false) => (34.0, 23.0, 22.0), (_, true, false) => (28, 21, 21), (_, _, false) => (25, 19, 19),
            (true, _, true) => (42, 28, 27), (_, true, true) => (35, 26, 26), _ => (31, 23, 23),
        };
        var font = pixel ? Pixel : format == "plate" ? Display : Body;
        var missable = a.Type == AchievementType.Missable && !a.Unlocked;
        // nos formatos sem rótulo, o triângulo vai junto do nome
        var name = missable && (format is "strip" or "pill" or "plate")
            ? new OutlinedText("⚠ " + a.Title, nameSize, p.Ink, new(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 1.25, p.Lines.Name) { Lead = p.Tint("Danger") }
            : Text(a.Title, nameSize, p.Ink, pixel ? FontWeights.Normal : FontWeights.SemiBold, font, p.Lines.Name, pixel ? 1.05 : 1.25);
        var text = Text(a.Description, textSize, p.Soft, null, pixel ? Pixel : Body, p.Lines.Text, pixel ? 1.15 : 1.32);
        var rate = Text(stream.Game.Players > 0 ? AchievementItem.Format(percent) : "", format == "strip" ? wide ? 32 : 22 : slotSize, tint, FontWeights.SemiBold, pixel ? Pixel : Body, single: true);
        var iconSize = format switch
        {
            "poster" when !tall => Math.Min(p.H - 40, p.W * 0.4), "poster" => p.Compact ? 92 : 190,
            "plate" => wide ? 144 : 104, _ => wide ? 124 : tall ? p.Compact ? 92 : 150 : 84,
        };
        var icon = Badge($"/Badge/{a.Badge}{(kind == "last" ? "" : "_lock")}.png", iconSize, tint, pixel ? 0 : format == "pill" ? 0.5 : format == "plate" ? 0.04 : 0.18);
        var (shape, color) = kind switch
        {
            "next" => ("FlagIcon", p.Accent), "missable" => ("WarnIcon", p.Tint("Danger")), "hunting" => ("TargetIcon", p.Tint("Gold")), _ => ("TrophyIcon", p.Tint("RarityUncommon")),
        };
        var glyph = Glyph(shape, color);
        var label = Text(stream.Label(kind), slotSize, color, FontWeights.SemiBold, pixel ? Pixel : Body, single: true);
        FrameworkElement Slot()
        {
            var left = new StackPanel { Orientation = Orientation.Horizontal, Children = { glyph, Spaced(label, 7) } };
            var space = p.W - 48 - (tall ? 0 : iconSize + (wide ? 28 : 18));
            double Wide(FrameworkElement e) { e.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); return e.DesiredSize.Width; }
            if (missable && kind != "missable")
            {
                var tag = new StackPanel { Orientation = Orientation.Horizontal, Children = { Glyph("WarnIcon", p.Tint("Danger")) } };
                var word = Text(Lang.T("missable"), slotSize, p.Tint("Danger"), FontWeights.SemiBold, pixel ? Pixel : Body, single: true);
                // sem espaço, a etiqueta fica só com o triângulo
                if (Wide(left) + Wide(word) + 37 + Wide(rate) + 14 <= space) tag.Children.Add(Spaced(word, 5));
                left.Children.Add(Spaced(tag, 12));
            }
            label.MaxWidth = Math.Max(20, space - (Wide(left) - Wide(label)) - Wide(rate) - 7);
            if (!wide && !tall) return Row(7, (left, true), (rate, false));
            left.Children.Add(Spaced(rate, 14));
            return left;
        }

        FrameworkElement body = format switch
        {
            "pill" => name,
            "strip" => Column(0, name, text),
            "plate" => Column(0, Center(name), new Rectangle { Height = 3, Fill = p.Accent, Margin = new(0, 7, 0, 7) }, Center(text)),
            _ => Column(0, Slot(), name, text),
        };
        var points = Text(a.Points.ToString(), 34, p.Accent, FontWeights.Bold, Display, height: 1.1, single: true);
        (points.Edge, points.Margin, points.VerticalAlignment, points.HorizontalAlignment) = (Brushes.Black, new(9, 0, 0, 3), VerticalAlignment.Bottom, HorizontalAlignment.Left);
        FrameworkElement art = format != "plate" ? icon : new Grid
        {
            Children = { icon, points },
        };
        var gap = wide ? 28 : 18;
        if (tall) return Column(p.Compact ? 12 : 22, Center(art), Center(body), format == "strip" ? Center(rate) : null);
        if (format == "pill") return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { art, Bounded(name, p.W - iconSize - 100, gap) } };
        return format == "strip" ? Row(gap, (art, false), (body, true), (rate, false)) : Row(gap, (art, false), (body, true));

        static T Spaced<T>(T element, double left) where T : FrameworkElement { element.Margin = new(left, 0, 0, 0); return element; }
        static FrameworkElement Bounded(FrameworkElement block, double width, double left) { (block.MaxWidth, block.Margin, block.VerticalAlignment) = (Math.Max(60, width), new(left, 0, 0, 0), VerticalAlignment.Center); return block; }
    }

    FrameworkElement Progress(Pen p)
    {
        if (stream.Game is not { } game) return Text(Lang.T("noGame"), 28, p.Ink, FontWeights.Bold, Display);
        var (done, total) = (game.NumUnlocked, game.Achievements.Count);
        var title = Text(game.Title, 28, p.Ink, FontWeights.Bold, Display, p.Lines.Name, 1.2);
        var count = Text(Lang.T("streamProgress", done, total), 20, p.Soft);
        if (Won is { } mastery)
        {
            var seal = new Border { Background = Theme.Brush("#F5B120"), CornerRadius = new(stream.Options.Radius == 0 ? 0 : 6), Padding = new(12, 1, 12, 1), HorizontalAlignment = HorizontalAlignment.Left, Child = Text(Lang.T("masteryBadge"), 18, Theme.Brush("#1B1405"), FontWeights.SemiBold) };
            return Row(20, (Crown(112), false), (Column(4, seal, title, Text(StreamController.Count(mastery.Total), 20, p.Soft)), true));
        }
        var part = total == 0 ? 0 : (double)done / total;
        var percent = Text(total == 0 ? "" : $"{100 * done / total}%", 20, p.Ink, FontWeights.SemiBold);
        if (p.Style.Format == "score")
        {
            var rest = Text("/" + total, 34, p.Soft, FontWeights.Bold, Display, height: 1.2, single: true);
            (rest.VerticalAlignment, rest.Margin) = (VerticalAlignment.Bottom, new(0, 0, 0, 5));
            var score = new StackPanel { Orientation = Orientation.Horizontal, Children = { Text(done.ToString(), 64, p.Accent, FontWeights.Bold, Display, height: 1, single: true), rest } };
            return Row(20, (score, false), (Column(4, title, Text(Lang.T("streamUnit"), 20, p.Soft)), true));
        }
        if (p.Style.Format == "ring")
        {
            percent = Text(total == 0 ? "" : $"{100 * done / total}%", 24, p.Ink, FontWeights.SemiBold);
            var dial = new Grid { Width = 108, Height = 108, Children = { Arc(1, p.Line), Arc(part, p.Accent), Center(percent) } };
            percent.VerticalAlignment = VerticalAlignment.Center;
            return Row(20, (dial, false), (Column(4, title, count), true));
        }
        var foot = Row(10, (count, true), (percent, false));
        if (p.Style.Format == "blocks")
        {
            var dense = total > 100;
            var blocks = new UniformGrid { Columns = Math.Max(1, dense ? (int)Math.Ceiling(total / 5.0) : Math.Min(20, total)) };
            for (var i = 0; i < total; i++) blocks.Children.Add(new Rectangle { Height = dense ? 9 : 14, Margin = new(dense ? 1 : 2), Fill = i < done ? p.Accent : p.Line });
            return Column(12, title, blocks, foot);
        }
        var bar = new Grid { Height = 10, ColumnDefinitions = { new() { Width = new(part, GridUnitType.Star) }, new() { Width = new(1 - part, GridUnitType.Star) } } };
        var track = new Border { CornerRadius = new(5), Background = p.Line };
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        bar.Children.Add(new Border { CornerRadius = new(5), Background = part == 1 ? p.Tint("Gold") : p.Accent });
        return Column(14, title, bar, foot);
    }

    static Path Arc(double part, Brush brush)
    {
        const double r = 43, c = 54;
        Geometry shape;
        if (part >= 1) shape = new EllipseGeometry(new(c, c), r, r);
        else
        {
            var angle = part * 2 * Math.PI;
            var end = new Point(c + r * Math.Sin(angle), c - r * Math.Cos(angle));
            shape = new PathGeometry([new PathFigure(new(c, c - r), [new ArcSegment(end, new(r, r), 0, part > 0.5, SweepDirection.Clockwise, true)], false)]);
        }
        return new Path { Data = shape, Stroke = brush, StrokeThickness = part <= 0 ? 0 : 12 };
    }

    FrameworkElement Recent(Pen p)
    {
        var green = p.Tint("RarityUncommon");
        var head = Row(9, (Glyph("TrophyIcon", green), false), (Text(Lang.T("streamRecent"), 19, green, FontWeights.SemiBold), true));
        var recent = stream.Recent;
        if (recent.Count == 0) return Column(14, head, Text(Lang.T("streamNone"), 19, p.Soft));
        var (columns, rows) = (Math.Clamp((int)(p.W / 330), 1, 4), Math.Max(1, (int)((p.H - 54) / 90)));
        var list = new UniformGrid { Columns = columns };
        foreach (var (a, at) in recent.Take(Math.Min(StreamController.MaxRecent, columns * rows)))
        {
            var item = Row(14, (Badge($"/Badge/{a.Badge}.png", 72, green), false), (Column(0, Text(a.Title, 24, p.Ink, FontWeights.SemiBold, null, p.Lines.Name == 0 ? 0 : Math.Max(2, p.Lines.Name)), Text(Ago(at), 19, p.Soft)), true));
            item.Margin = new(0, 0, 16, 8);
            list.Children.Add(item);
        }
        return Column(10, head, list);
    }

    FrameworkElement Wall(Pen p)
    {
        var all = stream.Game?.Achievements.Values.OrderBy(a => a.Order).ThenBy(a => a.Id).ToList() ?? [];
        if (all.Count == 0) return Text(Lang.T("noGame"), 19, p.Soft);
        double gap = all.Count > 60 ? 5 : 8, w = p.W - 56, h = p.H - 40;
        var (columns, size) = (1, 0.0);
        for (var c = 1; c <= all.Count; c++)
        {
            var rows = Math.Ceiling(all.Count / (double)c);
            var s = Math.Min(Math.Min((w - (c - 1) * gap) / c, (h - (rows - 1) * gap) / rows), 72);
            if (s > size) (columns, size) = (c, s);
        }
        size = Math.Max(4, size);
        var grid = new UniformGrid { Columns = columns, HorizontalAlignment = HorizontalAlignment.Center, Width = columns * (size + gap) };
        foreach (var a in all)
        {
            var badge = Badge(a.BadgePath, size, a.Unlocked ? p.Accent : p.Line, 0.14, 2);
            badge.Margin = new(gap / 2);
            grid.Children.Add(badge);
        }
        return grid;
    }

    FrameworkElement Facts(Pen p, Mastery m)
    {
        var big = p.W > 700;
        FrameworkElement Fact(string label, string value, string note) => Column(0, Text(label, big ? 22 : 19, p.Soft),
            Text(value, big ? 36 : p.H > 300 ? 29 : 25, p.Ink, FontWeights.Bold, Display, p.Lines.Name, 1.2), note == "" ? null : Text(note, big ? 22 : 19, p.Soft));
        var badge = Badge($"/Badge/{m.Rarest.Badge}.png", big ? 104 : p.H > 300 ? p.Compact ? 76 : 112 : 84, p.Tint("Rarity" + AchievementItem.TierOf(m.Percent)));
        var rarest = Fact(Lang.T("masteryFactRarest"), m.Rarest.Title, m.Percent > 0 ? Lang.T("streamRarity", AchievementItem.Format(m.Percent)) : "");
        var days = Fact(Lang.T("masteryFactDays"), m.DaysText, m.PeriodText);
        var points = Fact(Lang.T("masteryFactPoints"), m.Points.ToString("N0", Lang.Culture), m.PlayedText);
        if (big) return Row(28, (Row(18, (badge, false), (rarest, true)), true), (days, false), (points, false));
        if (p.H <= 300) return Row(18, (badge, false), (rarest, true));
        Rectangle Rule() => new() { Height = 2, Fill = p.Line };
        return Column(12, Center(badge), Center(rarest), Rule(), Center(days), Rule(), Center(points));
    }

    // ---------- avisos ----------

    static readonly CardColors Golden = new("#33270D", "#FFFFFF", "#FFE3A1", "#F5B120", "#F5B120", "#000000", false);

    /// <summary>O aviso de desbloqueio ou, em dourado, o de masterização.</summary>
    FrameworkElement Notice(Pen p, bool mastery)
    {
        var (narrow, tall) = (p.W < 700, p.H > p.W * 0.8);
        var (iconSize, nameSize, textSize) = narrow ? (tall ? 170 : 112, 32, 20) : (146, 48, 25);
        var game = stream.Game;
        var sample = game?.Achievements.Values.OrderBy(a => a.Order).ThenBy(a => a.Id).FirstOrDefault();
        var gold = Theme.Brush(mastery ? "#F5B120" : p.Colors.Themed ? Theme.Colors["Gold"] : p.Colors.Accent);
        var font = p.Pixelated ? Pixel : Body;
        var head = Text(Lang.T(mastery ? "masteryHeading" : "streamUnlocked"), textSize - 1, gold, FontWeights.SemiBold, font);
        var title = Text(mastery ? game?.Title ?? Lang.T("masterySample") : sample?.Title ?? Lang.T("streamSample"), nameSize, p.Ink, FontWeights.Bold, p.Pixelated ? Pixel : Display, p.Lines.Name, 1.12);
        var text = mastery ? Text(StreamController.Count(game?.Achievements.Count ?? 40), textSize, p.Soft)
            : Text(sample?.Description ?? Lang.T("streamSampleText"), textSize, p.Soft, null, font, p.Lines.Text, 1.32);
        FrameworkElement points = Text(Lang.T("points", mastery ? game?.PointsTotal ?? 400 : sample?.Points ?? 10), textSize - 2, gold, FontWeights.SemiBold, font, single: true);
        if (!mastery && game is { Players: > 0 } && sample != null)
        {
            var percent = AchievementItem.Percent(Math.Max(sample.NumAwarded, sample.NumAwardedHardcore), game.Players);
            var rate = Text(Lang.T("streamRarity", AchievementItem.Format(percent)), textSize - 2, p.Tint("Rarity" + AchievementItem.TierOf(percent)), FontWeights.SemiBold, font, single: true);
            points.Margin = new(0, 0, narrow ? 12 : 20, 0);
            points = new WrapPanel { Children = { points, rate } };
        }
        FrameworkElement icon = mastery ? Crown(narrow ? 112 : 156) : Badge($"/Badge/{sample?.Badge ?? "00000"}.png", iconSize, gold, p.Pixelated ? 0 : 0.16);
        var body = Column(p.Compact ? 0 : 5, head, title, text, points);
        return tall ? Column(18, Center(icon), Center(body)) : Row(narrow ? 22 : 34, (icon, false), (body, true));
    }

    /// <summary>O que cobre a moldura toda enquanto a masterização é comemorada.</summary>
    public FrameworkElement Celebration()
    {
        var o = stream.Options;
        if (!o.FullMastery)
        {
            var alert = Paint(StreamLayout.Alert(o) with { Kind = "mastery" });
            var frame = new Canvas();
            var at = StreamLayout.Alert(o);
            (alert.Margin, alert.HorizontalAlignment) = (new(at.X, at.Y, 0, 0), HorizontalAlignment.Left);
            foreach (var box in StreamLayout.Build(o).Where(b => b.IsHole)) // os cards ficam embaixo do aviso
                frame.Children.Add(new Border { Width = box.W + 6, Height = box.H + 6, Margin = new(box.X - 3, box.Y - 3, 0, 0), CornerRadius = new(o.Radius), BorderBrush = Theme.Brush("#F5B120"), BorderThickness = new(6) });
            frame.Children.Add(alert); // por cima, como na live
            return frame;
        }
        var inside = o.MasteryOnGame && o.Game;
        var area = inside ? StreamLayout.Build(o).First(b => b.Kind == "game") : new("game", 0, 0, StreamLayout.Width, StreamLayout.Height);
        var center = Column(14, Center(Crown(200)), Center(Text(Lang.T("masteryShout"), 84, Theme.Brush("#F5B120"), FontWeights.Bold, Display, 1, 1.05)),
            Center(Text(stream.Game?.Title ?? Lang.T("masterySample"), 38, Brushes.White, FontWeights.Bold, Display)), Center(Text(StreamController.Count(stream.Game?.Achievements.Count ?? 40), 25, Theme.Brush("#FFE3A1"))));
        (center.Width, center.VerticalAlignment) = (1200, VerticalAlignment.Center);
        return new Border
        {
            Width = area.W, Height = area.H, Margin = new(area.X, area.Y, 0, 0), Background = Theme.Brush("#DB050608"),
            CornerRadius = new(inside ? o.Radius : 0), Child = new Viewbox { Child = new Grid { Width = 1920, Height = 1080, Children = { center } }, Stretch = Stretch.Uniform },
        };
    }

    public static string Ago(DateTime at)
    {
        var minutes = (int)Math.Round((DateTime.UtcNow - at).TotalMinutes);
        var hours = (int)Math.Round(minutes / 60.0);
        return minutes < 1 ? Lang.T("ago0") : minutes == 1 ? Lang.T("agoMinute") : minutes < 60 ? Lang.T("agoMinutes", minutes) : hours == 1 ? Lang.T("agoHour") : Lang.T("agoHours", hours);
    }

    /// <summary>Uma cena simples no lugar do jogo, para dar para julgar os cards transparentes.</summary>
    static readonly Brush Scene = DrawScene();

    static DrawingBrush DrawScene()
    {
        var scene = new DrawingGroup();
        using (var draw = scene.Open())
        {
            void Shape(string color, string path) => draw.DrawGeometry(Theme.Brush(color), null, Geometry.Parse(path));
            Shape("#8CC7EE", "M0,0 H160 V90 H0 Z");
            Shape("#FFF0B0", "M133,18 A7,7 0 1 0 133,32 A7,7 0 1 0 133,18");
            Shape("#F4FAFF", "M15,18 H20 V15 H32 V18 H40 V22 H15 Z M82,11 H87 V8 H97 V11 H103 V15 H82 Z");
            Shape("#5E9FC0", "M0,58 L22,41 40,56 65,32 92,58 114,41 140,60 160,48 V90 H0 Z");
            Shape("#2F6B35", "M7,50 H21 V59 H17 V69 H10 V59 H7 Z M137,49 H152 V58 H148 V67 H141 V58 H137 Z");
            Shape("#8A5A35", "M0,70 H35 V63 H65 V72 H100 V60 H127 V67 H160 V90 H0 Z");
            Shape("#4F9A4A", "M0,68 H35 V71 H0 Z M35,61 H65 V64 H35 Z M65,70 H100 V73 H65 Z M100,58 H127 V61 H100 Z M127,65 H160 V68 H127 Z");
            Shape("#D79B49", "M43,46 H65 V50 H43 Z M84,39 H102 V42 H84 Z");
            Shape("#C13F35", "M52,40 H56 V46 H52 Z"); Shape("#F2C79A", "M52,36 H56 V40 H52 Z");
        }
        scene.Freeze();
        var brush = new DrawingBrush(scene) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }
}
