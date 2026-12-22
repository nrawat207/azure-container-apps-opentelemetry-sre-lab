using SreLab.FulfillmentWorker.Processing;
using SreLab.GatewayApi.Endpoints;
using SreLab.InventoryApi.Domain;
using SreLab.OrderApi.Domain;
using SreLab.PaymentApi.Endpoints;
using Xunit;

namespace SreLab.Tests.Architecture;

/// <summary>Services may depend on ServiceDefaults only. They must not reference each other's assemblies.</summary>
public sealed class ServiceBoundaryTests
{
    private const string ServiceDefaultsAssembly = "SreLab.ServiceDefaults";

    public static TheoryData<string, System.Reflection.Assembly> Services => new()
    {
        { "OrderApi", typeof(OrderRules).Assembly },
        { "InventoryApi", typeof(InventoryRules).Assembly },
        { "PaymentApi", typeof(PaymentEndpoints).Assembly },
        { "GatewayApi", typeof(GatewayEndpoints).Assembly },
        { "FulfillmentWorker", typeof(OrderFulfillmentProcessor).Assembly },
    };

    [Theory]
    [MemberData(nameof(Services))]
    public void ServiceReferencesOnlyServiceDefaultsFromSreLabAssemblies(string service, System.Reflection.Assembly assembly)
    {
        var sreLabReferences = assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null && name.StartsWith("SreLab.", StringComparison.Ordinal))
            .ToList();

        var foreign = sreLabReferences.Where(name => name != ServiceDefaultsAssembly).ToList();

        Assert.True(foreign.Count == 0, $"{service} references other SreLab assemblies: {string.Join(", ", foreign)}");
    }
}
