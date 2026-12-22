using SreLab.OrderApi.Domain;

namespace SreLab.OrderApi.Storage;

public interface IOrderRepository
{
    Task<Order?> GetAsync(string id, CancellationToken cancellationToken);

    /// <summary>Creates the order. Returns false when an order with the same id already exists.</summary>
    Task<bool> TryCreateAsync(Order order, CancellationToken cancellationToken);

    Task SaveAsync(Order order, CancellationToken cancellationToken);
}
