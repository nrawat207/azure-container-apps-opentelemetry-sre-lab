using System.Collections.Concurrent;
using SreLab.FulfillmentWorker.Processing;
using SreLab.FulfillmentWorker.Storage;
using SreLab.OrderApi.Clients;
using SreLab.OrderApi.Domain;
using SreLab.OrderApi.Messaging;
using SreLab.OrderApi.Storage;

namespace SreLab.Tests.Fakes;

public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<string, Order> _orders = new();

    public Task<Order?> GetAsync(string id, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.TryGetValue(id, out var order) ? order : null);

    public Task<bool> TryCreateAsync(Order order, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.TryAdd(order.Id, order));

    public Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public void Seed(Order order) => _orders[order.Id] = order;
}

public sealed class FakeInventoryClient(ReservationOutcome outcome = ReservationOutcome.Reserved) : IInventoryClient
{
    public List<string> ReservedOrderIds { get; } = [];

    public Exception? ThrowOnCall { get; set; }

    public Task<ReservationOutcome> ReserveAsync(string orderId, IReadOnlyList<OrderLine> items, CancellationToken cancellationToken)
    {
        if (ThrowOnCall is not null)
        {
            throw ThrowOnCall;
        }

        ReservedOrderIds.Add(orderId);
        return Task.FromResult(outcome);
    }
}

public sealed class FakePaymentClient : IPaymentClient
{
    public List<(string OrderId, long AmountCents)> Charges { get; } = [];

    public Task ChargeAsync(string orderId, long amountCents, CancellationToken cancellationToken)
    {
        Charges.Add((orderId, amountCents));
        return Task.CompletedTask;
    }
}

public sealed class RecordingOrderPublisher : IOrderPublisher
{
    public List<OrderCreatedMessage> Published { get; } = [];

    public Task PublishAsync(OrderCreatedMessage message, CancellationToken cancellationToken)
    {
        Published.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class FakeFulfillmentStore(FulfillmentOutcome outcome = FulfillmentOutcome.Fulfilled) : IFulfillmentStore
{
    public List<string> MarkedOrderIds { get; } = [];

    public Task<FulfillmentOutcome> MarkFulfilledAsync(string orderId, CancellationToken cancellationToken)
    {
        MarkedOrderIds.Add(orderId);
        return Task.FromResult(outcome);
    }
}
