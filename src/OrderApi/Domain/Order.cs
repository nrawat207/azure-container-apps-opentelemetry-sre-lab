using System.Text.Json;
using System.Text.Json.Serialization;

namespace SreLab.OrderApi.Domain;

public enum OrderStatus
{
    Pending,
    Confirmed,
    Fulfilled,
    Rejected,
}

public sealed record OrderLine(string Sku, int Quantity, long UnitPriceCents);

public sealed record OrderRequest(string CustomerId, IReadOnlyList<OrderLine>? Items);

public sealed record Order(
    string Id,
    string CustomerId,
    IReadOnlyList<OrderLine> Items,
    long TotalCents,
    OrderStatus Status,
    string Fingerprint,
    DateTimeOffset CreatedAt);

public sealed record OrderCreatedMessage(string OrderId, string CustomerId, long TotalCents, DateTimeOffset CreatedAt);

/// <summary>JSON settings shared by the HTTP pipeline and the Cosmos DB serializer so that documents and API payloads match.</summary>
public static class OrderJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}
