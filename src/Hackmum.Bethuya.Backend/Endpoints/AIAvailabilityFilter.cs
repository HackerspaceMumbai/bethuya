using Hackmum.Bethuya.AI.Routing;

namespace Hackmum.Bethuya.Backend.Endpoints;

/// <summary>Reports optional AI outages without hiding domain, validation, or cancellation errors.</summary>
public sealed partial class AIAvailabilityFilter(ILogger<AIAvailabilityFilter> logger) : IEndpointFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (AIProviderUnavailableException ex)
        {
            LogUnavailable(logger, ex);
            context.HttpContext.Response.Headers[AIAvailabilityHttpExtensions.UnavailableHeader] = "true";
            return Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "AI unavailable",
                detail: ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Optional AI integration unavailable")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
}
