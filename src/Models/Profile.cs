using System.Text.Json;

namespace CasualNoMore;

/// <param name="Seen">Quando o emulador informou a atividade pela última vez; null se o site não disser.</param>
/// <param name="Rank">A posição entre os <paramref name="Ranked"/> do site; 0 para quem não está na classificação.</param>
public sealed record Profile(string User, string Picture, int LastGameId, string RichPresence,
    int Points, int SoftcorePoints, DateTime? Seen = null, int Rank = 0, int Ranked = 0, DateTime? Since = null, string Motto = "")
{
    public static Profile Parse(JsonElement e) => new(e.Text("User"), e.Text("UserPic"),
        e.Int("LastGameID"), e.Text("RichPresenceMsg"), e.Int("TotalPoints"),
        e.Int("TotalSoftcorePoints"), e.Date("RichPresenceMsgDate") ?? e.Date("RichPresenceUpdated"),
        e.Int("Rank"), e.Int("TotalRanked"), e.Date("MemberSince"), e.Text("Motto").Trim());
}
