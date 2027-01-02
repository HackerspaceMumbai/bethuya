using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>
/// Marker service gating Keycloak-specific circuit monitoring in <c>App.razor</c>.
/// Registered only when <c>Authentication:Provider=Keycloak</c>.
/// </summary>
internal interface IKeycloakSessionFeature;

internal sealed class KeycloakSessionFeature : IKeycloakSessionFeature;

/// <summary>
/// Flows the active Blazor <c>InteractiveServer</c> circuit's <see cref="IServiceProvider"/>
/// across <see cref="ExecutionContext"/> via <see cref="AsyncLocal{T}"/> so pooled
/// <see cref="IHttpClientFactory"/> handlers can resolve the caller's circuit session without
/// capturing circuit-scoped services or relying on <c>IHttpContextAccessor</c>.
/// </summary>
/// <remarks>
/// Read <see cref="Services"/> only inside per-request execution (e.g. <c>SendAsync</c>), never
/// inside a handler constructor.
/// </remarks>
internal sealed class BethuyaCircuitServicesAccessor
{
    private readonly AsyncLocal<IServiceProvider?> _services = new();

    public IServiceProvider? Services
    {
        get => _services.Value;
        set => _services.Value = value;
    }
}

/// <summary>
/// Binds the current circuit's <see cref="IServiceProvider"/> into
/// <see cref="BethuyaCircuitServicesAccessor"/> for the duration of every inbound circuit activity
/// and restores the previous value on exit.
/// </summary>
internal sealed class BethuyaSessionCircuitHandler(
    IServiceProvider circuitServices,
    BethuyaCircuitServicesAccessor accessor) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next)
    {
        return async context =>
        {
            var previous = accessor.Services;
            accessor.Services = circuitServices;
            try
            {
                await next(context).ConfigureAwait(false);
            }
            finally
            {
                accessor.Services = previous;
            }
        };
    }
}

/// <summary>
/// Circuit-scoped signal raised when a server-side refresh failure invalidates the current
/// session, letting the Blazor UI initiate a full-page authentication challenge outside the
/// Refit <see cref="DelegatingHandler"/>.
/// </summary>
internal sealed class CircuitSessionNotifier
{
    private int _notified;

    public bool IsInvalidated => Volatile.Read(ref _notified) == 1;

    public event Func<Task>? SessionInvalidated;

    public async Task NotifySessionInvalidatedAsync()
    {
        if (Interlocked.Exchange(ref _notified, 1) != 0)
        {
            return;
        }

        var handler = SessionInvalidated;
        if (handler is not null)
        {
            await handler().ConfigureAwait(false);
        }
    }
}
