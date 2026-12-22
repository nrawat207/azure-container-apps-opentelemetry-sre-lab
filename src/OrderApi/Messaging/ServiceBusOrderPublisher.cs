using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using SreLab.OrderApi.Domain;
using SreLab.ServiceDefaults.Chaos;
using SreLab.ServiceDefaults.Telemetry;

namespace SreLab.OrderApi.Messaging;

public sealed class ServiceBusOptions
{
    public const string SectionName = "ServiceBus";

    /// <summary>Connection string for the emulator or local development. Leave empty to use managed identity.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Namespace host, for example contoso.servicebus.windows.net. Used when no connection string is set.</summary>
    public string? FullyQualifiedNamespace { get; set; }

    [Required]
    public string QueueName { get; set; } = "order-created";
}

public interface IOrderPublisher
{
    Task PublishAsync(OrderCreatedMessage message, CancellationToken cancellationToken);
}

public sealed class ServiceBusOrderPublisher(ServiceBusSender sender, ChaosInjector chaos) : IOrderPublisher
{
    private static readonly string PoisonBody = "{\"orderId\":";

    public async Task PublishAsync(OrderCreatedMessage message, CancellationToken cancellationToken)
    {
        using var activity = SreLabTelemetry.ActivitySource.StartActivity(SreLabTelemetry.ProducerSpanName, ActivityKind.Producer);
        activity?.SetTag("srelab.order.id", message.OrderId);

        // Chaos poison: send a malformed body so the worker dead-letters it after max delivery.
        var body = chaos.ShouldPoison() ? PoisonBody : JsonSerializer.Serialize(message, OrderJson.Options);
        var serviceBusMessage = new ServiceBusMessage(body)
        {
            MessageId = message.OrderId,
            ContentType = "application/json",
        };
        // The Service Bus SDK does not propagate trace context, so carry it in application properties.
        SreLabTelemetry.InjectTraceContext(activity?.Context ?? default, serviceBusMessage.ApplicationProperties);
        await sender.SendMessageAsync(serviceBusMessage, cancellationToken);
    }
}

public static class ServiceBusClientFactory
{
    public static ServiceBusClient Create(ServiceBusOptions options) =>
        !string.IsNullOrWhiteSpace(options.ConnectionString)
            ? new ServiceBusClient(options.ConnectionString)
            : new ServiceBusClient(
                options.FullyQualifiedNamespace ?? throw new InvalidOperationException("ServiceBus:FullyQualifiedNamespace or ServiceBus:ConnectionString is required."),
                new DefaultAzureCredential());
}
