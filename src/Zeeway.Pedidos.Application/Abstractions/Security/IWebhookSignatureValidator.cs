namespace Zeeway.Pedidos.Application.Abstractions.Security;

public interface IWebhookSignatureValidator
{
    WebhookSignatureStatus Validate(string body, string? signature);
}

public enum WebhookSignatureStatus
{
    Valid,
    Invalid,
    NotConfigured
}
