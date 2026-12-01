using System.Globalization;
using System.Text.Json;
using Hackmum.Bethuya.Agents.Base;
using Hackmum.Bethuya.Agents.Contracts;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Hackmum.Bethuya.Agents.Implementations;

/// <summary>
/// Planner Agent — drafts agendas, timings, and speaker suggestions.
/// Uses Azure OpenAI (non-sensitive content).
/// </summary>
public sealed partial class PlannerAgent(IAIRouter router, ILogger<PlannerAgent> logger)
    : AgentBase<PlannerRequest, PlannerResponse>(router, logger)
{
    private static readonly JsonSerializerOptions _speakerJsonOptions = new() { PropertyNameCaseInsensitive = true };

    public override string Name => "Planner";

    protected override IList<ChatMessage> BuildPrompt(PlannerRequest request)
    {
        var systemPrompt = """
            You are the Planner Agent for Bethuya, a community event platform.
            Your job is to draft an event agenda with sessions, timings, and speaker suggestions.
            
            Guidelines:
            - Create a balanced agenda with varied session types
            - Suggest realistic time slots (30-60 min per session)
            - Include breaks and networking time
            - Consider the event type and capacity
            
            Respond with a structured agenda in JSON format:
            {
                "sessions": [
                    { "title": "...", "speakers": [{"name": "...", "github": null}], "startTime": "HH:mm", "endTime": "HH:mm", "description": "..." }
                ],
                "reasoning": "..."
            }
            Use an empty speakers array for breaks. Names are required; github is an optional
            valid GitHub username without @. Never invent handles or repeat a handle within a session.
            """;

        var userPrompt = $"""
            Event: {request.Event.Title}
            Type: {request.Event.Type}
            Capacity: {request.Event.Capacity}
            Start: {request.Event.StartDate:g}
            End: {request.Event.EndDate:g}
            Description: {request.Event.Description ?? "N/A"}
            Constraints: {request.Constraints ?? "None"}
            Prior events context: {request.PriorEventsContext ?? "None"}
            """;

        return
        [
            new ChatMessage(ChatRole.System, systemPrompt),
            new ChatMessage(ChatRole.User, userPrompt)
        ];
    }

    protected override PlannerResponse ParseResponse(ChatResponse response, PlannerRequest request)
    {
        try
        {
            return ParsePlannerResponse(response, request);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or ArgumentException or InvalidOperationException)
        {
            LogInvalidAgenda(logger, ex);
            throw new InvalidPlannerResponseException(
                "The planner returned an invalid schedule. Retry drafting; if this persists, check the planner integration. Sessions require titles, HH:mm times with end after start, and valid speaker names and GitHub handles.", ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Planner returned an invalid agenda")]
    private static partial void LogInvalidAgenda(ILogger logger, Exception exception);

    private PlannerResponse ParsePlannerResponse(ChatResponse response, PlannerRequest request)
    {
        var content = (response.Text ?? "").Trim();
        if (content.StartsWith("```", StringComparison.Ordinal) && content.EndsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = content.IndexOf('\n');
            if (firstNewline >= 0)
            {
                content = content[(firstNewline + 1)..^3].Trim();
            }
        }

        using var document = JsonDocument.Parse(content);
        var parsedSessions = document.RootElement.GetProperty("sessions").EnumerateArray()
            .Select((item, index) =>
            {
                List<SessionSpeaker> speakers = [];
                if (item.TryGetProperty("speakers", out var array))
                {
                    speakers = JsonSerializer.Deserialize<List<SessionSpeaker>>(array.GetRawText(),
                        _speakerJsonOptions)
                        ?? throw new JsonException("speakers must be an array.");
                }
                else if (item.TryGetProperty("speaker", out var legacy) && legacy.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(legacy.GetString()))
                {
                    speakers.Add(new SessionSpeaker { Name = legacy.GetString()! });
                }

                var session = new AgendaSession
                {
                    Title = item.GetProperty("title").GetString() is { } title && !string.IsNullOrWhiteSpace(title)
                        ? title.Trim()
                        : throw new JsonException("Session title is required."),
                    Speakers = speakers,
                    StartTime = TimeOnly.ParseExact(item.GetProperty("startTime").GetString()!, "HH:mm", CultureInfo.InvariantCulture),
                    EndTime = TimeOnly.ParseExact(item.GetProperty("endTime").GetString()!, "HH:mm", CultureInfo.InvariantCulture),
                    Description = item.TryGetProperty("description", out var description) ? description.GetString() : null,
                    Order = index + 1
                };
                session.ValidateSpeakers();
                session.ValidateSchedule();
                return session;
            }).ToList();
        if (parsedSessions.Count == 0)
        {
            throw new JsonException("Planner agenda must contain at least one session.");
        }

        var agenda = new Agenda
        {
            EventId = request.Event.Id,
            Status = AgendaStatus.ProposedByAgent,
            CreatedByAgent = Name,
            Sessions = parsedSessions
        };

        return new PlannerResponse(
            DraftAgenda: agenda,
            RequiresHumanApproval: true,
            AgentReasoning: document.RootElement.TryGetProperty("reasoning", out var reasoning) ? reasoning.GetString() : content,
            Recommendation: new RecommendationEnvelope(
                SchemaVersion: "1.0",
                RecommendationKind: "planner-agenda",
                Audience: "organizer",
                Headline: "Review the drafted agenda before publish.",
                Summary: "Planner provided an agenda draft for human review.",
                Actions:
                [
                    new RecommendationAction(
                        ActionKey: "validate-session-flow",
                        Title: "Validate session flow and duration sequencing.",
                        Rationale: "Ensures transitions, cadence, and break placement are realistic.",
                        Priority: "high")
                ],
                Evidence:
                [
                    new RecommendationEvidence(
                        EvidenceKey: "agenda-block-count",
                        Observation: $"Planner parse produced {parsedSessions.Count} session blocks.",
                        Source: "planner-agent")
                ]));
    }
}
