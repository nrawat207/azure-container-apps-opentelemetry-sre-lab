using SreLab.OrderApi.Domain;
using Xunit;

namespace SreLab.Tests.Unit;

public sealed class OrderRulesTests
{
    private static OrderRequest Request(params OrderLine[] lines) => new("customer-1", lines);

    [Fact]
    public void DeriveOrderIdIsStableForSameCustomerAndKey()
    {
        var first = OrderRules.DeriveOrderId("customer-1", "key-a");
        var second = OrderRules.DeriveOrderId("customer-1", "key-a");

        Assert.Equal(first, second);
    }

    [Fact]
    public void DeriveOrderIdDiffersWhenKeyChanges()
    {
        Assert.NotEqual(
            OrderRules.DeriveOrderId("customer-1", "key-a"),
            OrderRules.DeriveOrderId("customer-1", "key-b"));
    }

    [Fact]
    public void FingerprintIgnoresLineOrder()
    {
        var a = new OrderLine("SKU-1", 1, 500);
        var b = new OrderLine("SKU-2", 2, 300);

        Assert.Equal(
            OrderRules.Fingerprint(Request(a, b)),
            OrderRules.Fingerprint(Request(b, a)));
    }

    [Fact]
    public void FingerprintChangesWhenQuantityChanges()
    {
        Assert.NotEqual(
            OrderRules.Fingerprint(Request(new OrderLine("SKU-1", 1, 500))),
            OrderRules.Fingerprint(Request(new OrderLine("SKU-1", 2, 500))));
    }

    [Fact]
    public void ValidateRequiresIdempotencyKey()
    {
        var errors = OrderRules.Validate(Request(new OrderLine("SKU-1", 1, 500)), idempotencyKey: " ");

        Assert.Contains(errors, e => e.Contains("Idempotency-Key", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateRejectsDuplicateSkuAndOutOfRangeQuantity()
    {
        var errors = OrderRules.Validate(
            Request(new OrderLine("SKU-1", 1, 500), new OrderLine("sku-1", 0, 500)),
            idempotencyKey: "key");

        Assert.Contains(errors, e => e.Contains("may appear only once", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("quantity for 'sku-1'", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateAcceptsWellFormedOrder()
    {
        var errors = OrderRules.Validate(Request(new OrderLine("SKU-1", 2, 500)), idempotencyKey: "key");

        Assert.Empty(errors);
    }

    [Fact]
    public void TotalCentsMultipliesQuantityByUnitPrice()
    {
        var total = OrderRules.TotalCents([new OrderLine("SKU-1", 2, 500), new OrderLine("SKU-2", 3, 100)]);

        Assert.Equal(1300, total);
    }
}
