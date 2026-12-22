using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;

namespace SreLab.ServiceDefaults.Telemetry;

public static class SreLabTelemetry
{
    public const string SourceName = "SreLab";

    public static readonly ActivitySource ActivitySource = new(SourceName);
    public static readonly Meter Meter = new(SourceName);

    public static readonly Counter<long> OrdersCreated =
        Meter.CreateCounter<long>("srelab.orders.created", description: "Order creation attempts by outcome.");

    public static readonly Histogram<double> FulfillmentDuration =
        Meter.CreateHistogram<double>("srelab.order.fulfillment.duration", unit: "s",
            description: "Time taken to fulfil an order message by outcome.");

    public static readonly Counter<long> MessagesDeadLettered =
        Meter.CreateCounter<long>("srelab.messaging.deadlettered", description: "Messages dead-lettered by reason.");

    public const string ProducerSpanName = "order-created publish";
    public const string ConsumerSpanName = "order-created process";
    public const string FulfilmentSpanName = "fulfil order";

    // Explicit W3C propagator: the global default is a no-op until a host configures it.
    private static readonly TextMapPropagator Propagator = new TraceContextPropagator();

    public static void InjectTraceContext(ActivityContext context, IDictionary<string, object> applicationProperties)
    {
        ArgumentNullException.ThrowIfNull(applicationProperties);
        Propagator.Inject(new PropagationContext(context, Baggage.Current), applicationProperties,
            static (carrier, key, value) => carrier[key] = value);
    }

    public static ActivityContext ExtractTraceContext(IReadOnlyDictionary<string, object> applicationProperties)
    {
        ArgumentNullException.ThrowIfNull(applicationProperties);
        var result = Propagator.Extract(default, applicationProperties,
            static (carrier, key) => carrier.TryGetValue(key, out var value) && value is not null
                ? new[] { value.ToString() ?? string.Empty }
                : Array.Empty<string>());
        return result.ActivityContext;
    }
}
