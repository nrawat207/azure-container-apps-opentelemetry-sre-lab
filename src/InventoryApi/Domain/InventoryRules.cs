namespace SreLab.InventoryApi.Domain;

public static class InventoryRules
{
    public const int MaxLines = 20;
    public const int MaxQuantity = 100;
    public const int MaxAvailable = 1_000_000;
    public const int MaxSkuLength = 64;

    public static bool IsValidSku(string? sku) =>
        !string.IsNullOrWhiteSpace(sku)
        && sku.Length <= MaxSkuLength
        && sku.All(c => char.IsLetterOrDigit(c) || c is '-' or '_');

    public static IDictionary<string, string[]> ValidateReservation(ReservationRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.OrderId) || request.OrderId.Length > 64)
        {
            errors.Add("orderId is required (max 64 characters).");
        }

        if (request.Items is null || request.Items.Count is 0 or > MaxLines)
        {
            errors.Add($"items must contain 1 to {MaxLines} lines.");
        }
        else
        {
            if (request.Items.Any(line => !IsValidSku(line.Sku) || line.Quantity is < 1 or > MaxQuantity))
            {
                errors.Add($"each line needs a valid sku and a quantity from 1 to {MaxQuantity}.");
            }

            if (request.Items.Select(line => line.Sku).Distinct(StringComparer.Ordinal).Count() != request.Items.Count)
            {
                errors.Add("items must not repeat a sku.");
            }
        }

        return ToProblem(errors);
    }

    public static IDictionary<string, string[]> ValidateStock(string sku, StockUpdate update)
    {
        var errors = new List<string>();

        if (!IsValidSku(sku))
        {
            errors.Add($"sku must be 1 to {MaxSkuLength} letters, digits, '-' or '_'.");
        }

        if (update.Available is < 0 or > MaxAvailable)
        {
            errors.Add($"available must be from 0 to {MaxAvailable}.");
        }

        return ToProblem(errors);
    }

    private static Dictionary<string, string[]> ToProblem(List<string> errors) =>
        errors.Count == 0
            ? []
            : new Dictionary<string, string[]> { ["request"] = errors.ToArray() };
}
