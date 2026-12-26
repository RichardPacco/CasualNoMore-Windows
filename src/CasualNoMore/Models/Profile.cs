using System.Text.Json;

namespace CasualNoMore;

public sealed record Profile(string User, string Picture, int LastGameId, string RichPresence,
    int Points, int SoftcorePoints)
{
    public static Profile Parse(JsonElement e) => new(e.Text("User"), e.Text("UserPic"),
        e.Int("LastGameID"), e.Text("RichPresenceMsg"), e.Int("TotalPoints"),
        e.Int("TotalSoftcorePoints"));
}
