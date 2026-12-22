using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SreLab.FulfillmentWorker.Storage;
using SreLab.ServiceDefaults.Chaos;
using SreLab.ServiceDefaults.Telemetry;

namespace SreLab.FulfillmentWorker.Processing;

/// <summary>Minimal view of an <c>order-created</c> message. Only the order id is needed to fulfil the order.</summary>
public sealed record OrderCreatedPayload([property: JsonPropertyName("orderId")] string? OrderId);

public enum FulfillmentOutcome
{
    Fulfilled,
    AlreadyFulfilled,
    Poison,
}

public sealed class OrderFulfillmentProcessor(IFulfillmentStore store, ChaosInjector chaos)
{
    public async Task<FulfillmentOutcome> ProcessAsync(string body, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        using var activity = SreLabTelemetry.ActivitySource.StartActivity(SreLabTelemetry.FulfilmentSpanName);
        var outcome = "failed";
        try
        {
            if (!TryReadOrderId(body, out var orderId))
            {
                outcome = "poison";
                return FulfillmentOutcome.Poison;
            }

            activity?.SetTag("srelab.order.id", orderId);
            await chaos.ApplyProcessingDelayAsync(cancellationToken);

            var result = await store.MarkFulfilledAsync(orderId, cancellationToken);
            outcome = result == FulfillmentOutcome.AlreadyFulfilled ? "already_fulfilled" : "fulfilled";
            return result;
        }
        finally
        {
            SreLabTelemetry.FulfillmentDuration.Record(
                Stopwatch.GetElapsedTime(started).TotalSeconds,
                new TagList { { "outcome", outcome } });
        }
    }

    private static bool TryReadOrderId(string body, out string orderId)
    {
        orderId = string.Empty;
        try
        {
            var payload = JsonSerializer.Deserialize<OrderCreatedPayload>(body);
            if (string.IsNullOrWhiteSpace(payload?.OrderId))
            {
                return false;
            }

            orderId = payload.OrderId;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
