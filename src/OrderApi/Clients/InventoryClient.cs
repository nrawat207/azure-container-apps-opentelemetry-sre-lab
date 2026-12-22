using System.Net;
using System.Net.Http.Json;
using SreLab.OrderApi.Domain;

namespace SreLab.OrderApi.Clients;

public enum ReservationOutcome
{
    Reserved,
    OutOfStock,
}

public interface IInventoryClient
{
    Task<ReservationOutcome> ReserveAsync(string orderId, IReadOnlyList<OrderLine> items, CancellationToken cancellationToken);
}

public sealed class InventoryClient(HttpClient httpClient) : IInventoryClient
{
    public async Task<ReservationOutcome> ReserveAsync(string orderId, IReadOnlyList<OrderLine> items, CancellationToken cancellationToken)
    {
        var body = new
        {
            orderId,
            items = items.Select(i => new { sku = i.Sku, quantity = i.Quantity }),
        };

        using var response = await httpClient.PostAsJsonAsync("/reservations", body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return ReservationOutcome.OutOfStock;
        }

        response.EnsureSuccessStatusCode();
        return ReservationOutcome.Reserved;
    }
}
