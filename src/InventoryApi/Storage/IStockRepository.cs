using SreLab.InventoryApi.Domain;

namespace SreLab.InventoryApi.Storage;

public enum ReserveOutcome
{
    Reserved,
    AlreadyReserved,
    OutOfStock,
}

public interface IStockRepository
{
    /// <summary>Atomically decrements stock for every line and records the reservation for the order.</summary>
    Task<ReserveOutcome> ReserveAsync(string orderId, IReadOnlyList<ReservationLine> lines, CancellationToken cancellationToken);

    Task SetAvailableAsync(string sku, int available, CancellationToken cancellationToken);
}
