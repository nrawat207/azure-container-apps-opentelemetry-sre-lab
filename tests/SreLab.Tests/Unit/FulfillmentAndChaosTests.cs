using System.Diagnostics;
using Microsoft.Extensions.Options;
using SreLab.FulfillmentWorker.Processing;
using SreLab.ServiceDefaults.Chaos;
using SreLab.ServiceDefaults.Telemetry;
using SreLab.Tests.Fakes;
using Xunit;

namespace SreLab.Tests.Unit;

public sealed class FulfillmentAndChaosTests
{
    private static ChaosInjector Injector(ChaosOptions? options = null) =>
        new(Options.Create(options ?? new ChaosOptions()), new Random(7));

    [Fact]
    public async Task MalformedMessageIsPoisonAndNeverReachesStore()
    {
        var store = new FakeFulfillmentStore();
        var processor = new OrderFulfillmentProcessor(store, Injector());

        var outcome = await processor.ProcessAsync("{not json", CancellationToken.None);

        Assert.Equal(FulfillmentOutcome.Poison, outcome);
        Assert.Empty(store.MarkedOrderIds);
    }

    [Fact]
    public async Task MessageWithoutOrderIdIsPoison()
    {
        var store = new FakeFulfillmentStore();
        var processor = new OrderFulfillmentProcessor(store, Injector());

        var outcome = await processor.ProcessAsync("""{"customerId":"c1"}""", CancellationToken.None);

        Assert.Equal(FulfillmentOutcome.Poison, outcome);
        Assert.Empty(store.MarkedOrderIds);
    }

    [Fact]
    public async Task ValidMessageDelegatesToStoreWithOrderId()
    {
        var store = new FakeFulfillmentStore(FulfillmentOutcome.AlreadyFulfilled);
        var processor = new OrderFulfillmentProcessor(store, Injector());

        var outcome = await processor.ProcessAsync("""{"orderId":"order-42"}""", CancellationToken.None);

        Assert.Equal(FulfillmentOutcome.AlreadyFulfilled, outcome);
        Assert.Equal(["order-42"], store.MarkedOrderIds);
    }

    [Fact]
    public void DisabledChaosNeverFailsOrPoisonsEvenAtFullRate()
    {
        var injector = Injector(new ChaosOptions { Enabled = false, FailureRate = 1.0, PoisonRate = 1.0 });

        Assert.False(injector.ShouldFail());
        Assert.False(injector.ShouldPoison());
        Assert.False(injector.FailReadiness);
    }

    [Fact]
    public void EnabledChaosAtFullRateAlwaysFailsAndPoisons()
    {
        var injector = Injector(new ChaosOptions { Enabled = true, FailureRate = 1.0, PoisonRate = 1.0 });

        Assert.True(injector.ShouldFail());
        Assert.True(injector.ShouldPoison());
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("uat", true)]
    [InlineData("Production", false)]
    public void ChaosEnabledOnlyAllowedInNonProductionEnvironments(string environment, bool expectedValid)
    {
        var validator = new ChaosOptionsValidator(environment);

        var result = validator.Validate(null, new ChaosOptions { Enabled = true });

        Assert.Equal(expectedValid, result.Succeeded);
    }

    [Fact]
    public async Task PoisonMessageRecordsFulfillmentDurationWithPoisonOutcome()
    {
        using var telemetry = new TelemetryCapture();
        var processor = new OrderFulfillmentProcessor(new FakeFulfillmentStore(), Injector());
        var before = telemetry.HistogramCount("srelab.order.fulfillment.duration", "outcome", "poison");

        await processor.ProcessAsync("{not json", CancellationToken.None);

        var after = telemetry.HistogramCount("srelab.order.fulfillment.duration", "outcome", "poison");
        Assert.Equal(before + 1, after);
    }

    [Fact]
    public async Task ValidMessageRecordsFulfilmentSpanWithOrderIdAndOutcome()
    {
        using var telemetry = new TelemetryCapture();
        var processor = new OrderFulfillmentProcessor(new FakeFulfillmentStore(), Injector());

        await processor.ProcessAsync("""{"orderId":"order-99"}""", CancellationToken.None);

        var span = Assert.Single(telemetry.Spans(SreLabTelemetry.FulfilmentSpanName));
        Assert.Equal("order-99", span.GetTagItem("srelab.order.id"));
        Assert.True(telemetry.HistogramCount("srelab.order.fulfillment.duration", "outcome", "fulfilled") >= 1);
    }

    [Fact]
    public void TraceContextSurvivesServiceBusApplicationPropertiesRoundTrip()
    {
        var original = new ActivityContext(
            ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded);
        var properties = new Dictionary<string, object>();

        SreLabTelemetry.InjectTraceContext(original, properties);
        var extracted = SreLabTelemetry.ExtractTraceContext(properties);

        Assert.Equal(original.TraceId, extracted.TraceId);
        Assert.Equal(original.SpanId, extracted.SpanId);
    }

    [Fact]
    public void ExtractWithoutTraceHeadersReturnsEmptyContext()
    {
        var extracted = SreLabTelemetry.ExtractTraceContext(new Dictionary<string, object>());

        Assert.Equal(default, extracted.TraceId);
    }
}
