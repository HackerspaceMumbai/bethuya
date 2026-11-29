using System.Globalization;
using System.Text.Json;
using GitHub.Copilot;
using Hackmum.Bethuya.AI.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hackmum.Bethuya.AI.CopilotSdk;

/// <summary>Configuration for the Copilot SDK date recommendation service.</summary>
public sealed class CopilotSdkOptions
{
    public const string SectionName = "CopilotSdk";

    /// <summary>Explicitly enables the external Copilot SDK integration.</summary>
    public bool Enabled { get; set; }

    /// <summary>GitHub personal access token for authenticating with the Copilot CLI.</summary>
    public string? GitHubToken { get; set; }

    /// <summary>Model to use for recommendations (default: "gpt-4.1").</summary>
    public string Model { get; set; } = "gpt-4.1";
}

/// <summary>
/// Recommends optimal event dates using the GitHub Copilot SDK.
/// Manages a singleton <see cref="CopilotClient"/> and creates sessions per request.
/// </summary>
public sealed partial class DateRecommendationService : IDateRecommendationService, IAsyncDisposable
{
    private readonly IOptions<CopilotSdkOptions> _options;
    private readonly ILogger<DateRecommendationService> _logger;
    private readonly SemaphoreSlim _clientLock = new(1, 1);
    private CopilotClient? _client;
    private bool _disposed;

    public DateRecommendationService(
        IOptions<CopilotSdkOptions> options,
        ILogger<DateRecommendationService> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task<DateRecommendation> RecommendAsync(
        DateRecommendationContext context,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!_options.Value.Enabled)
        {
            throw new AIProviderUnavailableException(
                "Copilot date recommendations are disabled. Explicitly enable ExternalServices:CopilotSdk:Enabled and configure Copilot authentication, or select event dates manually.");
        }

        try
        {
            return await RecommendCoreAsync(context, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AIProviderUnavailableException(
                "Copilot could not be reached. Check the enabled integration or pick event dates manually.", ex);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new AIProviderUnavailableException(
                "Copilot could not be started. Check the Copilot CLI installation or pick event dates manually.", ex);
        }
        catch (IOException ex)
        {
            throw new AIProviderUnavailableException(
                "The Copilot connection was interrupted. Check the enabled integration or pick event dates manually.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AIProviderUnavailableException(
                "Copilot date recommendations timed out. Retry later or pick event dates manually.", ex);
        }
    }

    private async Task<DateRecommendation> RecommendCoreAsync(DateRecommendationContext context, CancellationToken ct)
    {
        var client = await GetOrCreateClientAsync(ct);

        var userPrompt = BuildUserPrompt(context);
        var title = context.Title ?? "(untitled)";

        LogRequestingRecommendation(_logger, title);

        var responseBuilder = new System.Text.StringBuilder();
        var done = new TaskCompletionSource();

        await using var session = await client.CreateSessionAsync(new SessionConfig
        {
            Model = _options.Value.Model,
            SystemMessage = new SystemMessageConfig
            {
                Mode = SystemMessageMode.Replace,
                Content = CommunityEventPatterns.GetSystemPrompt()
            },
            OnPermissionRequest = PermissionHandler.ApproveAll
        }, ct);


        // Assistant message stream
        session.On<AssistantMessageEvent>(msg =>
        {
            if (msg.Data.Content is not null)
            {
                responseBuilder.Append(msg.Data.Content);
                Console.WriteLine(msg.Data.Content);
            }
        });

        // Session completion
        session.On<SessionIdleEvent>(_ =>
        {
            done.TrySetResult();
        });


        await session.SendAsync(new MessageOptions { Prompt = userPrompt }, ct);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        linked.Token.Register(() => done.TrySetCanceled());

        await done.Task;

        var responseText = responseBuilder.ToString();
        LogRawResponse(_logger, responseText);

        return ParseResponse(responseText);
    }

    private static string BuildUserPrompt(DateRecommendationContext context)
    {
        var parts = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"Today's date: {DateTime.UtcNow:yyyy-MM-dd}")
        };

        if (!string.IsNullOrWhiteSpace(context.Title))
            parts.Add($"Event title: {context.Title}");
        if (!string.IsNullOrWhiteSpace(context.Type))
            parts.Add($"Event type: {context.Type}");
        if (!string.IsNullOrWhiteSpace(context.Description))
            parts.Add($"Description: {context.Description}");
        if (!string.IsNullOrWhiteSpace(context.Location))
            parts.Add($"Location: {context.Location}");
        if (context.Capacity.HasValue)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"Expected capacity: {context.Capacity.Value}"));

        parts.Add("Recommend the optimal start date/time and end date/time for this event.");

        return string.Join('\n', parts);
    }

    internal static DateRecommendation ParseResponse(string responseText)
    {
        var text = responseText.Trim();

        // Strip markdown JSON fencing if present
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = text.IndexOf('\n');
            if (firstNewline >= 0) text = text[(firstNewline + 1)..];
            var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) text = text[..lastFence];
            text = text.Trim();
        }

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;

        var startDate = DateOnly.Parse(root.GetProperty("startDate").GetString()!, CultureInfo.InvariantCulture);
        var startTime = TimeOnly.Parse(root.GetProperty("startTime").GetString()!, CultureInfo.InvariantCulture);
        var endDate = DateOnly.Parse(root.GetProperty("endDate").GetString()!, CultureInfo.InvariantCulture);
        var endTime = TimeOnly.Parse(root.GetProperty("endTime").GetString()!, CultureInfo.InvariantCulture);
        var reasoning = root.TryGetProperty("reasoning", out var r) ? r.GetString() : null;

        return new DateRecommendation(startDate, startTime, endDate, endTime, reasoning);
    }

    private async Task<CopilotClient> GetOrCreateClientAsync(CancellationToken ct)
    {
        if (_client != null)
            return _client;

        await _clientLock.WaitAsync(ct);

        try
        {
            if (_client is null)
            {
                _client = await CreateClientAsync(ct);
            }

            return _client;
        }
        finally
        {
            _clientLock.Release();
        }
    }

    private async Task<CopilotClient> CreateClientAsync(CancellationToken ct)
    {
        try
        {
            var options = new CopilotClientOptions
            {
                GitHubToken = string.IsNullOrWhiteSpace(_options.Value.GitHubToken)
                    ? null
                    : _options.Value.GitHubToken
            };

            var client = new CopilotClient(options);

            await client.StartAsync(ct);

            LogClientStarted(_logger);

            return client;
        }
        catch (InvalidOperationException ex) when (IsMissingCopilotRuntime(ex))
        {
            LogClientStartFailed(_logger, ex);
            throw new AIProviderUnavailableException(
                "Copilot could not be started. Check the Copilot CLI installation or pick event dates manually.", ex);
        }
        catch (Exception ex)
        {
            LogClientStartFailed(_logger, ex);
            throw;
        }
    }

    internal static bool IsMissingCopilotRuntime(InvalidOperationException exception) =>
        exception.Message.StartsWith("Copilot runtime not found at '", StringComparison.Ordinal)
        && exception.Message.Contains("'. Ensure the SDK NuGet package was restored correctly", StringComparison.Ordinal);

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        if (_client is not null)
        {
            try
            {
                await _client.StopAsync();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (ObjectDisposedException ex)
            {
                LogClientStopError(_logger, ex);
            }
            catch (Exception ex)
            {
                LogClientStopError(_logger, ex);
                throw;
            }
        }

        _clientLock.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Requesting date recommendation for event: {Title}")]
    private static partial void LogRequestingRecommendation(ILogger logger, string title);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Copilot SDK raw response: {Response}")]
    private static partial void LogRawResponse(ILogger logger, string response);

    [LoggerMessage(Level = LogLevel.Information, Message = "CopilotClient started successfully")]
    private static partial void LogClientStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to start CopilotClient")]
    private static partial void LogClientStartFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Error stopping CopilotClient")]
    private static partial void LogClientStopError(ILogger logger, Exception ex);
}
