using Comunibot.Domain.Conversations;
using Comunibot.Application.Knowledge;

namespace Comunibot.Application.Conversations;

public sealed record CollectionTurn(CollectionIntake State, string Response, Guid? EvidenceId = null, string? HandoffReason = null);

public static class CollectionIntakeFlow
{
    public static CollectionTurn Advance(CollectionIntake current, string message, DateOnly today, KnowledgeEntry? evidence = null)
    {
        if (HumanHandoff.IsRequest(message))
            return new(current, "Your request has been added to the human support queue. Your intake details are preserved. " +
                "This does not start a live conversation or confirm a response time. No request has been sent to an institution.", HandoffReason: "citizen_request");
        if (CollectionIntake.IsSubmissionRequest(message))
            return new(current, "No authorization has been recorded and no request has been sent. " +
                "Authorization requires the separate workflow for the exact draft and recipient. " +
                "Confirming details and operator review do not replace that authorization. " +
                "Your intake details are preserved; continue the pending step or enter restart to correct them.");
        var communityTurn = CommunityQuestions.TryAnswer(current, message, today, evidence);
        if (communityTurn is not null) return communityTurn;
        var state = current.Advance(message, today);
        if (evidence?.State != "approved" || evidence.Document.Material != state.Material || evidence.Document.ReviewBy < today)
            evidence = null;
        var material = state.Material == "basura" ? "garbage" : "recycling";
        var facts = $"Type: {material}. Neighborhood: {state.Neighborhood}, Queens. Approximate intersection: {state.Intersection}. Reported scheduled date: {state.ScheduledDate}.";
        var response = state.Step switch
        {
            "issue" or "material" => "I am Comunibot, an automated assistant. This pilot prepares drafts for missed collections in Queens. Was it garbage or recycling? Choose one. Do not share names, phone numbers or a full address. We do not submit requests or confirm deadlines. Enter human for human support or topics to explore housing, health, employment and other services.",
            "borough" => $"Recorded: {material}. To continue, confirm the borough by entering Queens. This pilot does not cover other boroughs. Enter restart to correct the waste type.",
            "neighborhood" => "In which Queens neighborhood did this happen? Enter only the neighborhood, between 2 and 120 characters. Do not include your full address.",
            "intersection" => "What is the approximate intersection? Enter the two streets, between 2 and 120 characters, without a house number or personal details.",
            "date" => "What was the scheduled date of the missed collection? Use YYYY-MM-DD, for example 2026-01-15. Enter a valid date that is not in the future.",
            "review" => $"Review your details: {facts}\nEnter confirm to prepare the draft, or restart to correct the details. Confirming these details does not authorize sending.",
            "ready" => $"YOUR SUMMARY\nYou reported a missed {material} collection in {state.Neighborhood}, Queens, scheduled for {state.ScheduledDate}. The next step is for an operator to review the details and validate the official procedure and recipient.\n\nDRAFT FOR REVIEW\nRecipient: pending validation.\nSubject: request to review a missed collection in Queens.\nI am reporting the following situation based on the information provided: {facts}\nPlease review what happened and explain the applicable procedure for addressing it.\n\nNot sent. No verified legal grounds, contacts or deadlines. No request has been submitted to NYC 311. Enter restart to correct the details.",
            _ => throw new InvalidOperationException("Unrecognized intake state.")
        };
        if (current.Step == "issue" && state.Step != "issue")
            response = "I am Comunibot, an automated assistant. We will prepare a draft without sending it. Do not share personal information. " + response;
        if (state.Step == "ready" && evidence is not null)
        {
            var source = evidence.Document;
            var citation = $"Reviewed source: {source.Title}\n{source.SourceUrl}\nRevision: {evidence.Id}";
            response = $"YOUR SUMMARY\nYou reported a missed {material} collection in {state.Neighborhood}, Queens, scheduled for {state.ScheduledDate}.\nApproved guidance: {source.Guidance}\n\nDRAFT FOR REVIEW\nRecipient validated by the reviewer: {source.Recipient}\nContact channel: {source.ContactUrl}\nSubject: request to review a missed collection in Queens.\nI am reporting the following situation based on the information provided: {facts}\nPlease review what happened and explain the applicable procedure for addressing it.\n\n{citation}\nThe source supports the guidance and recipient; it does not verify the reported facts.\nNot sent. This is not legal advice and does not confirm eligibility or deadlines. No request has been submitted to NYC 311. Review and citizen authorization are required before sending anything. Enter restart to correct the details.";
        }
        if (state.Step == "ready" && evidence is null)
            response += "\nThe conversation has been added to the human review queue because approved evidence is unavailable. This is not legal advice.";
        return new(state, response, state.Step == "ready" ? evidence?.Id : null, state.Step == "ready" && evidence is null ? "missing_evidence" : null);
    }
}
