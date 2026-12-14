using Claims.Api.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Claims.Api.Infrastructure.Notifications;

public sealed class StubNotificationOptions
{
    public const string SectionName = "Notifications:Stub";

    /// <summary>Share of sends that fail (0–1), to show retries and failures without a real provider.</summary>
    public double FailureRate { get; set; }
}

/// <summary>
/// Stands in for an e-mail provider: sends nothing, logs the send and returns a made-up provider message id.
/// With a failure rate set, some sends fail as a provider timeout would.
/// </summary>
public sealed partial class StubNotificationChannel(StubNotificationOptions options, ILogger<StubNotificationChannel> logger) : INotificationChannel
{
    public Task<DeliveryResult> SendAsync(OutboundEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
#pragma warning disable CA5394 // Not security: picks which demo sends fail.
        if (Random.Shared.NextDouble() < options.FailureRate)
#pragma warning restore CA5394
        {
            LogFailed(logger, email.MessageId);
            return Task.FromResult(DeliveryResult.Failure("Stub provider: simulated timeout (Notifications:Stub:FailureRate)."));
        }

        var providerId = $"stub-{Guid.CreateVersion7():N}";
        LogSent(logger, email.MessageId, email.To, email.Subject, providerId);
        return Task.FromResult(DeliveryResult.Success(providerId));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stub send of message {MessageId} to {To}: \"{Subject}\", provider id {ProviderMessageId}")]
    private static partial void LogSent(ILogger logger, Guid messageId, string to, string subject, string providerMessageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stub send of message {MessageId} failed (simulated)")]
    private static partial void LogFailed(ILogger logger, Guid messageId);
}
