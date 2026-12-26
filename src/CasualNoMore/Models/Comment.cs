using System.Globalization;
using System.Text.Json;

namespace CasualNoMore;

public sealed record Comment(string User, DateTime? Submitted, string Text)
{
    /// <summary>O RA registra as edições da conquista como comentários automáticos deste usuário.</summary>
    public bool IsAutomatic => User.Equals("server", StringComparison.OrdinalIgnoreCase);
    public string PicturePath => $"/UserPic/{User}.png";

    public static Comment Parse(JsonElement e) => new(e.Text("User"),
        DateTime.TryParse(e.Text("Submitted"), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) ? date : null,
        e.Text("CommentText").Trim());
}
