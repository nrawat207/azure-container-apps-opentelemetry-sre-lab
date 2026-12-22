using System.Text.Json;
using System.Text.Json.Serialization;

namespace SreLab.InventoryApi.Domain;

public sealed record ReservationLine(string Sku, int Quantity);

public sealed record ReservationRequest(string OrderId, IReadOnlyList<ReservationLine> Items);

public sealed record StockUpdate(int Available);

/// <summary>Stock level for one SKU. Document id is <c>stock-{sku}</c>.</summary>
public sealed record StockItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("pk")] string Pk,
    [property: JsonPropertyName("sku")] string Sku,
    [property: JsonPropertyName("available")] int Available);

/// <summary>Written in the same transaction as the stock decrement. Document id is <c>reservation-{orderId}</c>.</summary>
public sealed record ReservationDocument(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("pk")] string Pk,
    [property: JsonPropertyName("orderId")] string OrderId,
    [property: JsonPropertyName("items")] IReadOnlyList<ReservationLine> Items,
    [property: JsonPropertyName("reservedAt")] DateTimeOffset ReservedAt);

public static class StockIds
{
    public const string PartitionValue = "stock";

    public static string ForSku(string sku) => $"stock-{sku}";

    public static string ForReservation(string orderId) => $"reservation-{orderId}";
}

public static class InventoryJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
