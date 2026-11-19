namespace Comunibot.Domain.Knowledge;

public static class KnowledgeRules
{
    public static bool IsMaterial(string? value) => value is "basura" or "reciclaje" || IsCommunityQuestion(value);
    public static bool IsCommunityQuestion(string? value) => value is not null
        && System.Text.RegularExpressions.Regex.IsMatch(value, @"\Afaq-(0[1-9]|10)-0[1-5]\z");
    public static bool IsText(string? value, int max) => !string.IsNullOrWhiteSpace(value)
        && value.Length <= max && value == value.Trim() && !value.Any(char.IsControl);
    public static bool IsUrl(string? value) => IsText(value, 400)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https"
        && string.IsNullOrEmpty(uri.UserInfo) && !string.IsNullOrWhiteSpace(uri.Host);
    public static bool CanTransition(string current, string next) =>
        (current, next) is ("draft", "approved") or ("draft", "withdrawn") or ("approved", "withdrawn");
}
