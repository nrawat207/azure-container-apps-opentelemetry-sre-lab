using SreLab.OrderApi.Clients;
using SreLab.OrderApi.Domain;
using SreLab.OrderApi.Services;
using SreLab.Tests.Fakes;
using Xunit;

namespace SreLab.Tests.Unit;

public sealed class OrderServiceTests
{
    private static readonly OrderRequest Request = new("customer-1", [new OrderLine("SKU-1", 2, 500)]);

    private readonly InMemoryOrderRepository _repository = new();
    private readonly FakeInventoryClient _inventory = new();
    private readonly FakePaymentClient _payments = new();
    private readonly RecordingOrderPublisher _publisher = new();

    private OrderService CreateService(FakeInventoryClient? inventory = null) =>
        new(_repository, inventory ?? _inventory, _payments, _publisher, TimeProvider.System);

    [Fact]
    public async Task NewOrderIsConfirmedChargedAndPublishedOnce()
    {
        var result = await CreateService().CreateAsync(Request, "key-1", CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.Accepted, result.Outcome);
        Assert.Equal(OrderStatus.Confirmed, result.Order!.Status);
        Assert.Equal(1000, result.Order.TotalCents);
        Assert.Single(_payments.Charges);
        Assert.Equal(result.Order.Id, _payments.Charges[0].OrderId);
        Assert.Single(_publisher.Published);
    }

    [Fact]
    public async Task ReplayOfConfirmedOrderRepublishesWithoutChargingAgain()
    {
        var service = CreateService();
        var first = await service.CreateAsync(Request, "key-1", CancellationToken.None);

        var replay = await service.CreateAsync(Request, "key-1", CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.Existing, replay.Outcome);
        Assert.Equal(first.Order!.Id, replay.Order!.Id);
        Assert.Single(_payments.Charges);
        Assert.Equal(2, _publisher.Published.Count);
    }

    [Fact]
    public async Task ReplayOfFulfilledOrderDoesNotTouchDownstreamServices()
    {
        var service = CreateService();
        var first = await service.CreateAsync(Request, "key-1", CancellationToken.None);
        _repository.Seed(first.Order! with { Status = OrderStatus.Fulfilled });
        var reservationsBefore = _inventory.ReservedOrderIds.Count;

        var replay = await service.CreateAsync(Request, "key-1", CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.Existing, replay.Outcome);
        Assert.Equal(reservationsBefore, _inventory.ReservedOrderIds.Count);
        Assert.Single(_payments.Charges);
    }

    [Fact]
    public async Task OutOfStockRejectsOrderWithoutChargingOrPublishing()
    {
        var service = CreateService(new FakeInventoryClient(ReservationOutcome.OutOfStock));

        var result = await service.CreateAsync(Request, "key-1", CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.OutOfStock, result.Outcome);
        Assert.Equal(OrderStatus.Rejected, result.Order!.Status);
        Assert.Empty(_payments.Charges);
        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task OrderCreationCounterRecordsOutOfStockOutcome()
    {
        using var telemetry = new TelemetryCapture();
        var before = telemetry.CounterSum("srelab.orders.created", "outcome", "out_of_stock");
        var service = CreateService(new FakeInventoryClient(ReservationOutcome.OutOfStock));

        await service.CreateAsync(Request, "key-1", CancellationToken.None);

        Assert.Equal(before + 1, telemetry.CounterSum("srelab.orders.created", "outcome", "out_of_stock"));
    }

    [Fact]
    public async Task ReusedKeyWithDifferentPayloadIsRejected()
    {
        var service = CreateService();
        await service.CreateAsync(Request, "key-1", CancellationToken.None);
        var different = new OrderRequest("customer-1", [new OrderLine("SKU-1", 5, 500)]);

        var result = await service.CreateAsync(different, "key-1", CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.KeyReuseMismatch, result.Outcome);
        Assert.Single(_payments.Charges);
    }

    [Fact]
    public async Task InventoryFailureSurfacesAsDependencyUnavailable()
    {
        var inventory = new FakeInventoryClient { ThrowOnCall = new HttpRequestException("boom") };
        var service = CreateService(inventory);

        var ex = await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => service.CreateAsync(Request, "key-1", CancellationToken.None));

        Assert.Equal("inventory is unavailable.", ex.Message);
        Assert.Empty(_payments.Charges);
        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task InvalidRequestIsReturnedWithoutCallingDependencies()
    {
        var result = await CreateService().CreateAsync(Request, idempotencyKey: null, CancellationToken.None);

        Assert.Equal(CreateOrderOutcome.Invalid, result.Outcome);
        Assert.NotEmpty(result.Errors!);
        Assert.Empty(_inventory.ReservedOrderIds);
    }
}
