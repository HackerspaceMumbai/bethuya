using Hackmum.Bethuya.Agents.Contracts;
using Hackmum.Bethuya.Agents.Base;
using Hackmum.Bethuya.Agents.Implementations;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.Agents;

public sealed class PlannerSpeakerTests
{
    [Test]
    [Arguments("{}")]
    [Arguments("{broken")]
    [Arguments("""{"sessions":[{"title":"Panel","speakers":[{"name":"One","github":"bad_handle"}],"startTime":"09:00","endTime":"10:00"}]}""")]
    [Arguments("""{"sessions":[{"title":"Panel","speakers":[null],"startTime":"09:00","endTime":"10:00"}]}""")]
    [Arguments("""{"sessions":[{"title":"Panel","speakers":[],"startTime":"invalid","endTime":"10:00"}]}""")]
    [Arguments("""{"sessions":[{"title":"   ","speakers":[],"startTime":"09:00","endTime":"10:00"}]}""")]
    public async Task DraftAsync_InvalidOutput_ThrowsActionablePlannerError(string content)
    {
        var client = Substitute.For<IChatClient>();
        client.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant, content)));
        var router = Substitute.For<IAIRouter>();
        router.GetChatClient(Arg.Any<DataSensitivity>()).Returns(client);
        var agent = new PlannerAgent(router, NullLogger<PlannerAgent>.Instance);
        var error = await Assert.That(async () => await agent.DraftAsync(new PlannerRequest(new Event { Title = "Meetup", CreatedBy = "organizer" })))
            .Throws<InvalidPlannerResponseException>();
        await Assert.That(error!.Message).Contains("Retry drafting");
    }

    [Test]
    [Arguments(""" "speakers": [{"name":"One","github":"one"},{"name":"Two","github":"two"}] """, 2)]
    [Arguments(""" "speaker": "Legacy presenter" """, 1)]
    public async Task DraftAsync_SpeakerFormats_PreservesSpeakers(string speakerJson, int count)
    {
        var client = Substitute.For<IChatClient>();
        client.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                $$"""{"sessions":[{"title":"Panel",{{speakerJson}},"startTime":"09:00","endTime":"10:00"}]}""")));
        var router = Substitute.For<IAIRouter>();
        router.GetChatClient(Arg.Any<DataSensitivity>()).Returns(client);
        var agent = new PlannerAgent(router, NullLogger<PlannerAgent>.Instance);
        var result = await agent.DraftAsync(new PlannerRequest(new Event { Title = "Meetup", CreatedBy = "organizer" }));
        await Assert.That(result.DraftAgenda.Sessions.Single().Speakers.Count).IsEqualTo(count);
        await Assert.That(result.RequiresHumanApproval).IsTrue();
    }

    [Test]
    public async Task DraftAsync_FencedJson_ParsesAgenda()
    {
        var client = Substitute.For<IChatClient>();
        client.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                """
                ```json
                {"sessions":[{"title":"Panel","speakers":[{"name":"One"}],"startTime":"09:00","endTime":"10:00"}]}
                ```
                """)));
        var router = Substitute.For<IAIRouter>();
        router.GetChatClient(Arg.Any<DataSensitivity>()).Returns(client);
        var agent = new PlannerAgent(router, NullLogger<PlannerAgent>.Instance);

        var result = await agent.DraftAsync(new PlannerRequest(new Event { Title = "Meetup", CreatedBy = "organizer" }));
        await Assert.That(result.DraftAgenda.Sessions.Single().Speakers.Single().Name).IsEqualTo("One");
    }
}
