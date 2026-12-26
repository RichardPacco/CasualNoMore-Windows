namespace CasualNoMore;

public sealed record Interval(int Seconds)
{
    public static string Format(int s) => s == 1 ? Lang.T("second") : s < 60 || s % 60 != 0 ? Lang.T("seconds", s)
        : s == 60 ? Lang.T("minute") : Lang.T("minutes", s / 60);
    public override string ToString() => Format(Seconds);

    public static List<Interval> Options(int current, params int[] presets) =>
        presets.Append(current).Distinct().Order().Select(s => new Interval(s)).ToList();
}
