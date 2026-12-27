namespace CasualNoMore;

/// <summary>Resumo de um jogo com todas as conquistas obtidas em hardcore.</summary>
public sealed record Mastery(Achievement Rarest, double Percent, DateTime First, DateTime Last, int Total, int Points, TimeSpan Played)
{
    /// <summary>Dias entre a primeira e a última conquista, no horário local.</summary>
    public int Days => (Last.Date - First.Date).Days;

    /// <summary>null se ainda falta alguma, ou se o jogo não tem conquistas.</summary>
    public static Mastery? From(Game? game)
    {
        if (game is not { Mastered: true }) return null;
        var all = game.Achievements.Values;
        double Share(Achievement a) => AchievementItem.Percent(Math.Max(a.NumAwarded, a.NumAwardedHardcore), game.Players);
        var rarest = all.OrderBy(Share).ThenBy(a => a.Order).First();
        return new(rarest, Share(rarest), all.Min(a => a.EarnedHardcore!.Value).ToLocalTime(), all.Max(a => a.EarnedHardcore!.Value).ToLocalTime(), all.Count, game.PointsTotal, game.Played);
    }

    public string DaysText => Days switch { 0 => Lang.T("masterySameDay"), 1 => Lang.T("masteryDay"), _ => Lang.T("masteryDays", Days) };
    /// <summary>Vazio se o site não tem essa informação.</summary>
    public string PlayedText => Played.TotalMinutes < 1 ? ""
        : Lang.T("masteryPlayed", Played.TotalHours < 1 ? $"{Played.Minutes} min" : string.Create(Lang.Culture, $"{Math.Floor(Played.TotalHours):N0} h {Played.Minutes} min"));
    public string PeriodText => Days == 0 ? Last.ToString("d", Lang.Culture) : $"{First.ToString("d", Lang.Culture)} – {Last.ToString("d", Lang.Culture)}";
}
