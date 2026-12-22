using System.Security.Cryptography;
using System.Text;

namespace SreLab.OrderApi.Domain;

public static class OrderRules
{
    public const int MaxLines = 20;
    public const int MaxQuantity = 100;
    public const long MaxUnitPriceCents = 1_000_000;

    public static IReadOnlyList<string> Validate(OrderRequest request, string? idempotencyKey)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            errors.Add("Idempotency-Key header is required.");
        }

        if (string.IsNullOrWhiteSpace(request.CustomerId))
        {
            errors.Add("customerId is required.");
        }

        var items = request.Items ?? [];
        if (items.Count is < 1 or > MaxLines)
        {
            errors.Add($"items must contain between 1 and {MaxLines} lines.");
        }

        foreach (var line in items)
        {
            if (string.IsNullOrWhiteSpace(line.Sku))
            {
                errors.Add("sku is required on every line.");
            }

            if (line.Quantity is < 1 or > MaxQuantity)
            {
                errors.Add($"quantity for '{line.Sku}' must be between 1 and {MaxQuantity}.");
            }

            if (line.UnitPriceCents is < 0 or > MaxUnitPriceCents)
            {
                errors.Add($"unitPriceCents for '{line.Sku}' must be between 0 and {MaxUnitPriceCents}.");
            }
        }

        if (items.Select(i => i.Sku).Distinct(StringComparer.OrdinalIgnoreCase).Count() != items.Count)
        {
            errors.Add("each sku may appear only once per order.");
        }

        return errors;
    }

    /// <summary>Derives a stable order id from the customer and idempotency key, so retries map to the same order.</summary>
    public static string DeriveOrderId(string customerId, string idempotencyKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{customerId}\u001f{idempotencyKey}"));
        return new Guid(hash.AsSpan(0, 16)).ToString("N");
    }

    /// <summary>Canonical hash of the request payload. A reused key with a different payload is rejected.</summary>
    public static string Fingerprint(OrderRequest request)
    {
        var canonical = string.Join(
            ";",
            (request.Items ?? [])
                .OrderBy(i => i.Sku, StringComparer.OrdinalIgnoreCase)
                .Select(i => $"{i.Sku}:{i.Quantity}:{i.UnitPriceCents}"));
        var payload = $"{request.CustomerId}|{canonical}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    public static long TotalCents(IEnumerable<OrderLine> items) =>
        items.Sum(i => i.Quantity * i.UnitPriceCents);
}
