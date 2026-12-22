using System.Diagnostics;
using System.Diagnostics.Metrics;
using SreLab.OrderApi.Clients;
using SreLab.OrderApi.Domain;
using SreLab.OrderApi.Messaging;
using SreLab.OrderApi.Storage;
using SreLab.ServiceDefaults.Telemetry;

namespace SreLab.OrderApi.Services;

public enum CreateOrderOutcome
{
    /// <summary>The order was newly confirmed and published.</summary>
    Accepted,

    /// <summary>A previous request with the same key already produced this order.</summary>
    Existing,

    /// <summary>The request failed validation.</summary>
    Invalid,

    /// <summary>The idempotency key was reused with a different payload.</summary>
    KeyReuseMismatch,

    /// <summary>The order was rejected because stock was insufficient.</summary>
    OutOfStock,
}

public sealed record CreateOrderResult(CreateOrderOutcome Outcome, Order? Order = null, IReadOnlyList<string>? Errors = null);

/// <summary>A downstream dependency failed. The order is left in a state that a retry with the same key can resume.</summary>
public sealed class DependencyUnavailableException(string dependency, Exception inner)
    : Exception($"{dependency} is unavailable.", inner);

public sealed class OrderService(
    IOrderRepository repository,
    IInventoryClient inventory,
    IPaymentClient payments,
    IOrderPublisher publisher,
    TimeProvider timeProvider)
{
    public async Task<CreateOrderResult> CreateAsync(OrderRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        try
        {
            var result = await CreateCoreAsync(request, idempotencyKey, cancellationToken);
            RecordOutcome(OutcomeTag(result.Outcome));
            return result;
        }
        catch (DependencyUnavailableException)
        {
            RecordOutcome("dependency_unavailable");
            throw;
        }
    }

    private static void RecordOutcome(string outcome) =>
        SreLabTelemetry.OrdersCreated.Add(1, new TagList { { "outcome", outcome } });

    private static string OutcomeTag(CreateOrderOutcome outcome) => outcome switch
    {
        CreateOrderOutcome.Accepted => "accepted",
        CreateOrderOutcome.Existing => "existing",
        CreateOrderOutcome.Invalid => "invalid",
        CreateOrderOutcome.KeyReuseMismatch => "key_reuse_mismatch",
        CreateOrderOutcome.OutOfStock => "out_of_stock",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
    };

    private async Task<CreateOrderResult> CreateCoreAsync(OrderRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var errors = OrderRules.Validate(request, idempotencyKey);
        if (errors.Count > 0)
        {
            return new CreateOrderResult(CreateOrderOutcome.Invalid, Errors: errors);
        }

        var orderId = OrderRules.DeriveOrderId(request.CustomerId, idempotencyKey!);
        Activity.Current?.SetTag("srelab.order.id", orderId);
        var fingerprint = OrderRules.Fingerprint(request);

        var order = await repository.GetAsync(orderId, cancellationToken);
        if (order is null)
        {
            order = new Order(
                orderId,
                request.CustomerId,
                request.Items!,
                OrderRules.TotalCents(request.Items!),
                OrderStatus.Pending,
                fingerprint,
                timeProvider.GetUtcNow());

            if (!await repository.TryCreateAsync(order, cancellationToken))
            {
                // A concurrent request with the same key created the order first.
                order = await repository.GetAsync(orderId, cancellationToken)
                    ?? throw new InvalidOperationException($"Order {orderId} disappeared after a conflicting create.");
            }
        }

        if (order.Fingerprint != fingerprint)
        {
            return new CreateOrderResult(CreateOrderOutcome.KeyReuseMismatch, order);
        }

        switch (order.Status)
        {
            case OrderStatus.Rejected:
                return new CreateOrderResult(CreateOrderOutcome.OutOfStock, order);

            case OrderStatus.Fulfilled:
                return new CreateOrderResult(CreateOrderOutcome.Existing, order);

            case OrderStatus.Confirmed:
                // The earlier attempt saved the order but may not have published it. Publishing again is safe
                // because the worker checks the order status before it fulfils.
                await PublishAsync(order, cancellationToken);
                return new CreateOrderResult(CreateOrderOutcome.Existing, order);

            default:
                return await ConfirmPendingAsync(order, cancellationToken);
        }
    }

    public Task<Order?> GetAsync(string orderId, CancellationToken cancellationToken) =>
        repository.GetAsync(orderId, cancellationToken);

    private async Task<CreateOrderResult> ConfirmPendingAsync(Order order, CancellationToken cancellationToken)
    {
        // Reserve is idempotent per order id, so resuming a pending order cannot reserve stock twice.
        var reservation = await Call("inventory", () => inventory.ReserveAsync(order.Id, order.Items, cancellationToken));
        if (reservation == ReservationOutcome.OutOfStock)
        {
            var rejected = order with { Status = OrderStatus.Rejected };
            await repository.SaveAsync(rejected, cancellationToken);
            return new CreateOrderResult(CreateOrderOutcome.OutOfStock, rejected);
        }

        // Payment uses the order id as its idempotency key, so a resumed attempt does not charge twice.
        await Call("payment", () => payments.ChargeAsync(order.Id, order.TotalCents, cancellationToken));

        var confirmed = order with { Status = OrderStatus.Confirmed };
        await repository.SaveAsync(confirmed, cancellationToken);
        await PublishAsync(confirmed, cancellationToken);
        return new CreateOrderResult(CreateOrderOutcome.Accepted, confirmed);
    }

    private Task PublishAsync(Order order, CancellationToken cancellationToken) =>
        Call("service-bus", () => publisher.PublishAsync(
            new OrderCreatedMessage(order.Id, order.CustomerId, order.TotalCents, order.CreatedAt),
            cancellationToken));

    private static async Task<T> Call<T>(string dependency, Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new DependencyUnavailableException(dependency, ex);
        }
    }

    private static async Task Call(string dependency, Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new DependencyUnavailableException(dependency, ex);
        }
    }
}
