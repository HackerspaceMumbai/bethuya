using System.Diagnostics;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Planning;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hackmum.Bethuya.Backend.Agents;

/// <summary>
/// Planner invoker implementation using Foundry-compatible Responses protocol.
/// </summary>
public sealed class FoundryResponsesInvoker(
    IPlannerResponsesApi responsesApi,
    IOptions<PlannerInvokerOptions> options) : IAgentInvoker
{
    private readonly PlannerInvokerOptions _options = options.Value;

    public async Task<PlannerInvocationResult> InvokePlannerAsync(
        PlannerInvocationInput input,
        string conversationId,
        string workItemId,
        string? traceParent,
        string? correlationId,
        CancellationToken ct = default)
    {
        var activity = Activity.Current;
        activity?.SetTag("gen_ai.system", _options.DevelopmentSample ? "development-sample" : "foundry");
        activity?.SetTag("gen_ai.request.model", _options.Model ?? "planner-chat");
        activity?.SetTag("gen_ai.operation.name", "planner.schedule_draft");
        activity?.SetTag("mcp.server.identity", _options.AgentName ?? "planner-hosted");
        activity?.SetTag("mcp.tool.name", "planner.responses");

        PlannerResponsesApiResponse apiResponse;
        try
        {
            apiResponse = await responsesApi.CreateResponseAsync(
                new PlannerResponsesApiRequest(
                    ConversationId: conversationId,
                    WorkItemId: workItemId,
                    Input: input,
                    Model: _options.Model),
                traceParent,
                correlationId,
                ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AIProviderUnavailableException(
                "The hosted planner could not be reached. Check the enabled planner service or configure a reachable PlannerInvoker endpoint.", ex);
        }
        catch (Refit.ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable
            && ex.Headers.Contains("X-Bethuya-Planner-Unimplemented"))
        {
            throw new AIProviderUnavailableException(
                "Model-backed hosted planner inference is not implemented. Configure a real PlannerInvoker Responses endpoint, or enable the development sample.", ex);
        }
        catch (Refit.ApiException ex) when ((int)ex.StatusCode is 408 or 429 or 502 or 503 or 504)
        {
            throw new AIProviderUnavailableException(
                "The hosted planner is temporarily unavailable. Check its provider status and retry later.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AIProviderUnavailableException(
                "The hosted planner timed out. Check the enabled planner service and retry.", ex);
        }
        catch (TimeoutRejectedException ex) when (!ct.IsCancellationRequested)
        {
            throw new AIProviderUnavailableException(
                "The hosted planner timed out. Check the enabled planner service and retry.", ex);
        }
        catch (BrokenCircuitException ex) when (!ct.IsCancellationRequested)
        {
            throw new AIProviderUnavailableException(
                "The hosted planner is temporarily unavailable. Check its provider status and retry later.", ex);
        }

        activity?.SetTag("gen_ai.response.id", apiResponse.ResponseId);
        activity?.SetTag("bethuya.agent.name", apiResponse.AgentName);
        activity?.SetTag("bethuya.agent.version", apiResponse.AgentVersion ?? "unknown");

        var schemaErrors = PlanningAgendaValidator.Validate(apiResponse.AgendaJson);
        if (schemaErrors.Count > 0)
        {
            throw new InvalidOperationException($"Planner agenda_json failed validation: {string.Join("; ", schemaErrors)}");
        }

        var markdownErrors = PlanningAgendaValidator.ValidateMarkdownConsistency(apiResponse.AgendaJson, apiResponse.MarkdownAgenda);
        if (markdownErrors.Count > 0)
        {
            throw new InvalidOperationException($"Planner markdown_agenda is inconsistent with agenda_json: {string.Join("; ", markdownErrors)}");
        }

        return new PlannerInvocationResult(
            MarkdownAgenda: apiResponse.MarkdownAgenda,
            AgendaJson: apiResponse.AgendaJson,
            ResponseId: apiResponse.ResponseId,
            AgentName: apiResponse.AgentName,
            AgentVersionTag: apiResponse.AgentVersion);
    }
}
