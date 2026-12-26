using System.Text.Json;

namespace CasualNoMore;

public sealed record RecentUnlock(int AchievementId, bool Hardcore, DateTime Date)
{
    public static List<RecentUnlock> ParseList(JsonElement e) => e.Items()
        .Select(r => new RecentUnlock(r.Int("AchievementID"), r.Int("HardcoreMode") == 1,
            r.Date("Date") ?? DateTime.UtcNow)).ToList();
}
