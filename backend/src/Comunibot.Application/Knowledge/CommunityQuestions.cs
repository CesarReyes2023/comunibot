using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Comunibot.Application.Conversations;
using Comunibot.Domain.Conversations;

namespace Comunibot.Application.Knowledge;

public sealed record CommunityQuestion(string Id, int TopicNumber, string Topic, string[] Keywords,
    string Question, string[] Aliases, KnowledgeDraft Document);

// The embedded catalog routes questions only. Answers always come from approved database revisions.
public static class CommunityQuestions
{
    public static IReadOnlyList<CommunityQuestion> All { get; } = Load();
    private static IReadOnlyList<CommunityQuestion> Load()
    {
        using var stream = typeof(CommunityQuestions).Assembly.GetManifestResourceStream(
            "Comunibot.Application.Knowledge.community-questions.json")!;
        return Array.AsReadOnly(JsonSerializer.Deserialize<CommunityQuestion[]>(stream,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
    }
    public static string Normalize(string text)
    {
        var builder = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }
    public static CommunityQuestion? Find(string message)
    {
        var text = Normalize(message);
        return All.FirstOrDefault(q => text == Normalize(q.Id)
            || text == $"{q.TopicNumber} {int.Parse(q.Id[^2..], CultureInfo.InvariantCulture)}"
            || text == Normalize(q.Question) || q.Aliases.Any(a => text == Normalize(a)));
    }
    public static string Menu => "I am Comunibot, an automated assistant. Community guidance for Queens, New York.\n"
        + string.Join("\n", All.GroupBy(q => q.TopicNumber).Select(g => $"{g.Key}. {g.First().Topic}"))
        + "\nEnter a topic number or name, or your question. To prepare a missed collection report, enter garbage or recycling. For human support, enter human. Do not share personal information.";

    public static CollectionTurn? TryAnswer(CollectionIntake current, string message, DateOnly today, KnowledgeEntry? evidence)
    {
        var text = Normalize(message);
        var question = Find(message);
        if (question is not null)
        {
            if (evidence is null || evidence.Document.Material != question.Id || evidence.State != "approved" || evidence.Document.ReviewBy < today)
                return new(current, "No approved, current answer is available for this question. Your query has been added to the human review queue. Enter topics to explore other questions. No request has been sent.", HandoffReason: "missing_evidence");
            var doc = evidence.Document;
            return new(current, $"{question.Question}\n\n{doc.Guidance}\n\nSource: {doc.Title}\n{doc.SourceUrl}\nAgency: {doc.Recipient}\nOfficial channel: {doc.ContactUrl}\nRevision: {evidence.Id} · Valid through: {doc.ReviewBy:yyyy-MM-dd}\nGuidance for Queens/NYC; this does not confirm eligibility or submit requests. Enter topics to explore another question.", evidence.Id);
        }
        if (text is "topics" or "help" or "questions" or "hello" or "hi" or "what can you do" or "temas" or "menu" or "ayuda" or "preguntas" or "hola" or "que puedes hacer")
            return new(current, Menu);
        // Exact category or token matches suggest questions; no guessed substantive answers.
        var topics = All.GroupBy(q => q.TopicNumber).Where(g => text == g.Key.ToString(CultureInfo.InvariantCulture)
            || text == Normalize(g.First().Topic)
            || g.First().Keywords.Any(k => (" " + text + " ").Contains(" " + Normalize(k) + " "))).ToArray();
        // Preserve the established collection report entry points and free-text capture fields.
        if ((text.Contains("garbage") || text.Contains("trash") || text.Contains("basura") || text.Contains("reciclaje") || text.Contains("recycling"))
            && !All.Any(q => text == Normalize(q.Topic))) return null;
        if (topics.Length == 1 && (current.Step == "issue" || text == Normalize(topics[0].First().Topic)
            || text == topics[0].Key.ToString(CultureInfo.InvariantCulture)))
            return new(current, topics[0].First().Topic + "\n"
                + string.Join("\n", topics[0].Select(q => $"{q.TopicNumber}.{int.Parse(q.Id[^2..], CultureInfo.InvariantCulture)} {q.Question}"))
                + "\nEnter the full code (for example " + topics[0].Key + ".1) or copy a question. Your intake details are preserved.");
        if (current.Step == "issue" && topics.Length > 1)
            return new(current, "Your query may match several topics. Choose one for a more specific answer.\n" + Menu);
        return null;
    }
}
