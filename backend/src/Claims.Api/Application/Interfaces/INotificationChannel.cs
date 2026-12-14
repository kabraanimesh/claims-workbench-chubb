namespace Claims.Api.Application.Interfaces;

/// <param name="MessageId">Lets a provider drop a repeated send (delivery is at least once).</param>
public sealed record OutboundEmail(Guid MessageId, string To, string Subject, string Body);

/// <param name="Permanent">The provider refused for good (bad address, rejected content): retrying won't help.</param>
public sealed record DeliveryResult(bool Delivered, string? ProviderMessageId, string? Error, bool Permanent)
{
    public static DeliveryResult Success(string providerMessageId) => new(true, providerMessageId, null, false);

    public static DeliveryResult Failure(string error, bool permanent = false) => new(false, null, error, permanent);
}

/// <summary>Outbound delivery to partners (e-mail now; SMS later). Implemented by a stub until a provider is chosen.</summary>
public interface INotificationChannel
{
    Task<DeliveryResult> SendAsync(OutboundEmail email, CancellationToken cancellationToken);
}
