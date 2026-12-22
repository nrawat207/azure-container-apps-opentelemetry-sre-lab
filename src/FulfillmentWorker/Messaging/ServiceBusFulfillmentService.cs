using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using SreLab.FulfillmentWorker.Processing;
using SreLab.ServiceDefaults.Telemetry;

namespace SreLab.FulfillmentWorker.Messaging;

public sealed class ServiceBusOptions
{
    public const string SectionName = "ServiceBus";

    /// <summary>Connection string for the emulator or local development. Leave empty to use managed identity.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Namespace host, for example contoso.servicebus.windows.net. Used when no connection string is set.</summary>
    public string? FullyQualifiedNamespace { get; set; }

    [Required]
    public string QueueName { get; set; } = "order-created";

    [Range(1, 32)]
    public int MaxConcurrentCalls { get; set; } = 4;
}

/// <summary>Receives <c>order-created</c> messages and fulfils orders. Settles each message explicitly.</summary>
public sealed partial class ServiceBusFulfillmentService(
    ServiceBusClient client,
    IOptions<ServiceBusOptions> options,
    OrderFulfillmentProcessor processor,
    ILogger<ServiceBusFulfillmentService> logger) : BackgroundService
{
    private ServiceBusProcessor? _processor;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dead-lettering malformed message {messageId}.")]
    private partial void LogDeadLettering(string? messageId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Message {messageId} settled as {outcome}.")]
    private partial void LogSettled(string? messageId, FulfillmentOutcome outcome);

    [LoggerMessage(Level = LogLevel.Error, Message = "Fulfilment failed for message {messageId}. Abandoning for redelivery.")]
    private partial void LogFulfilmentFailed(Exception exception, string? messageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Service Bus error in {errorSource} for {entityPath}.")]
    private partial void LogProcessorError(Exception exception, ServiceBusErrorSource errorSource, string entityPath);

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        _processor = client.CreateProcessor(settings.QueueName, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = settings.MaxConcurrentCalls,
            ReceiveMode = ServiceBusReceiveMode.PeekLock,
        });
        _processor.ProcessMessageAsync += HandleMessageAsync;
        _processor.ProcessErrorAsync += HandleErrorAsync;

        await _processor.StartProcessingAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Message handling runs on the processor's own threads. Keep this service alive until shutdown.
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }

    private async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        var parent = SreLabTelemetry.ExtractTraceContext(args.Message.ApplicationProperties);
        using var consumer = SreLabTelemetry.ActivitySource.StartActivity(
            SreLabTelemetry.ConsumerSpanName, ActivityKind.Consumer, parent);
        consumer?.SetTag("srelab.order.id", args.Message.MessageId);

        var body = args.Message.Body.ToString();
        try
        {
            var outcome = await processor.ProcessAsync(body, args.CancellationToken);
            if (outcome == FulfillmentOutcome.Poison)
            {
                LogDeadLettering(args.Message.MessageId);
                SreLabTelemetry.MessagesDeadLettered.Add(1, new TagList { { "reason", "invalid_message" } });
                await args.DeadLetterMessageAsync(args.Message, "InvalidMessage", "Body is not a valid order-created payload.", args.CancellationToken);
                return;
            }

            LogSettled(args.Message.MessageId, outcome);
            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Abandon so the broker redelivers. After MaxDeliveryCount it dead-letters the message.
            LogFulfilmentFailed(ex, args.Message.MessageId);
            await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
        }
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        LogProcessorError(args.Exception, args.ErrorSource, args.EntityPath);
        return Task.CompletedTask;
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
