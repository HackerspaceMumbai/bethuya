using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;

namespace Microsoft.Extensions.Hosting;

/// <summary>Excludes intentional AI-unavailable responses from HTTP resilience failures.</summary>
public static class AIAvailabilityHttpExtensions
{
    /// <summary>Header identifying an intentional AI-unavailable response.</summary>
    public const string UnavailableHeader = "X-Bethuya-AI-Unavailable";

    /// <summary>Preserves the normal retry and circuit-breaker predicates for other responses.</summary>
    public static IServiceCollection ExcludeAIUnavailableFromResilience(this IServiceCollection services)
    {
        services.PostConfigureAll<HttpStandardResilienceOptions>(options =>
        {
            var shouldRetry = options.Retry.ShouldHandle;
            options.Retry.ShouldHandle = arguments =>
                arguments.Outcome.Result?.Headers.Contains(UnavailableHeader) == true
                    ? ValueTask.FromResult(false)
                    : shouldRetry(arguments);

            var shouldBreak = options.CircuitBreaker.ShouldHandle;
            options.CircuitBreaker.ShouldHandle = arguments =>
                arguments.Outcome.Result?.Headers.Contains(UnavailableHeader) == true
                    ? ValueTask.FromResult(false)
                    : shouldBreak(arguments);
        });

        return services;
    }
}
