using Comunibot.Application.Conversations;
using Comunibot.Application.Knowledge;
using Comunibot.Domain.Conversations;

namespace Comunibot.Tests;

public sealed class EnglishExperienceTests
{
    [Fact]
    public void EnglishIntakeProducesAnEnglishDraftAndSupportsRestart()
    {
        var today=new DateOnly(2026,11,19);
        var state=new CollectionIntake();
        CollectionTurn? turn=null;
        foreach(var input in new[]{"garbage","Queens","Astoria","31st Ave and 35th St","2026-11-18","confirm"})
        {turn=CollectionIntakeFlow.Advance(state,input,today);state=turn.State;}
        Assert.Equal("ready",state.Step);
        Assert.Contains("YOUR SUMMARY",turn!.Response);
        Assert.Contains("DRAFT FOR REVIEW",turn.Response);
        Assert.Contains("Type: garbage",turn.Response);
        Assert.DoesNotContain("basura",turn.Response);
        Assert.Equal("issue",state.Advance("restart",today).Step);
        Assert.Equal("citizen_request",CollectionIntakeFlow.Advance(state,"human",today).HandoffReason);
    }
    [Theory]
    [InlineData("I need a job","faq-08-01")]
    [InlineData("I have no heating","faq-01-05")]
    [InlineData("food pantry in queens","faq-07-02")]
    public void EnglishQuestionsRouteToReviewedTopics(string question,string id)
        => Assert.Equal(id,CommunityQuestions.Find(question)?.Id);
    [Fact]
    public void EnglishConsentAndAuthorizationRemainSeparateAndExplicit()
    {
        Assert.Null(CitizenConsent.Decide(null,"accept data"));
        Assert.Equal("accepted",CitizenConsent.Decide("offered","ACCEPT DATA"));
        Assert.Equal("revoked",CitizenConsent.Decide("accepted","REVOKE DATA"));
        Assert.Equal("declined",CitizenConsent.Decide("offered","DECLINE DATA"));
        Assert.Equal("offered",CitizenConsent.Decide("revoked","PRIVACY"));
        var id=Guid.NewGuid();
        Assert.Equal(new SubmissionDecision(id,"approved"),SubmissionAuthorization.Parse($"AUTHORIZE SEND {id:D}"));
        Assert.Equal(new SubmissionDecision(id,"rejected"),SubmissionAuthorization.Parse($"REJECT SEND {id:D}"));
        Assert.Equal(new SubmissionDecision(id,"revoked"),SubmissionAuthorization.Parse($"REVOKE SEND {id:D}"));
        Assert.Contains("ACCEPT DATA",CitizenConsentNotice.Text);
        Assert.Equal("local-test-en-2026-11-19",CitizenConsentNotice.Version);
        Assert.Contains("10. Parks",CommunityQuestions.Menu);
    }
}
