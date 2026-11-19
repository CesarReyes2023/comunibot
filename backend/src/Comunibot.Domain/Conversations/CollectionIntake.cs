using System.Globalization;
using System.Text.RegularExpressions;

namespace Comunibot.Domain.Conversations;

public sealed record CollectionIntake(string Step = "issue", string? Material = null,
    string? Neighborhood = null, string? Intersection = null, string? ScheduledDate = null)
{
    public CollectionIntake Advance(string input, DateOnly today)
    {
        var text = input.Trim();
        if ((text.Equals("restart", StringComparison.OrdinalIgnoreCase) || text.Equals("reiniciar", StringComparison.OrdinalIgnoreCase))) return new();
        if (IsSubmissionRequest(text) || HumanHandoff.IsRequest(text) || Step == "ready") return this;
        if (Step is "issue" or "material")
        {
            var garbage = Regex.IsMatch(text, @"\b(basura|garbage|trash)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var recycling = Regex.IsMatch(text, @"\b(reciclaje|recycling)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (garbage == recycling) return this;
            return this with { Material = garbage ? "basura" : "reciclaje", Step = "borough" };
        }
        if (Step == "borough") return text.Equals("Queens", StringComparison.OrdinalIgnoreCase) ? this with { Step = "neighborhood" } : this;
        if (Step == "neighborhood") return IsLocation(text) ? this with { Neighborhood = text, Step = "intersection" } : this;
        if (Step == "intersection") return IsLocation(text) ? this with { Intersection = text, Step = "date" } : this;
        if (Step == "date") return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date <= today ? this with { ScheduledDate = text, Step = "review" } : this;
        if (Step == "review") return (text.Equals("confirm", StringComparison.OrdinalIgnoreCase) || text.Equals("confirmar", StringComparison.OrdinalIgnoreCase)) ? this with { Step = "ready" } : this;
        return this;
    }

    public static bool IsSubmissionRequest(string input) => input.Trim().ToLowerInvariant() is
        "send" or "send request" or "authorize" or "approve" or "enviar" or "enviar solicitud" or "autorizo" or "autorizo el envío" or "autorizo el envio" or "aprobar";

    private static bool IsLocation(string text) => text.Length is >= 2 and <= 120 && !text.Any(char.IsControl);
}
