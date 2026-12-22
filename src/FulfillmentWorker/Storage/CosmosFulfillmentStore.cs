using System.Text.Json;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using SreLab.FulfillmentWorker.Processing;

namespace SreLab.FulfillmentWorker.Storage;

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Account key. Leave empty to authenticate with managed identity.</summary>
    public string? Key { get; set; }

    public string DatabaseName { get; set; } = "srelab";

    /// <summary>The worker updates documents in the same container that OrderApi writes.</summary>
    public string ContainerName { get; set; } = "orders";
}

public interface IFulfillmentStore
{
    /// <summary>
    /// Moves a confirmed order to fulfilled. Returns <see cref="FulfillmentOutcome.AlreadyFulfilled"/> when it already is.
    /// Throws when the order is missing or not yet confirmed, so the message is retried.
    /// </summary>
    Task<FulfillmentOutcome> MarkFulfilledAsync(string orderId, CancellationToken cancellationToken);
}

public sealed class CosmosFulfillmentStore(CosmosClient client, IOptions<CosmosOptions> options) : IFulfillmentStore
{
    private const string ConfirmedFilter = "from c where c.status = 'confirmed'";
    private readonly CosmosOptions _options = options.Value;

    private Container Container => client.GetContainer(_options.DatabaseName, _options.ContainerName);

    public async Task<FulfillmentOutcome> MarkFulfilledAsync(string orderId, CancellationToken cancellationToken)
    {
        try
        {
            // Conditional patch: succeeds only while the order is still confirmed. Makes redelivery safe.
            await Container.PatchItemAsync<object>(
                orderId,
                new PartitionKey(orderId),
                [PatchOperation.Set("/status", "fulfilled")],
                new PatchItemRequestOptions { FilterPredicate = ConfirmedFilter },
                cancellationToken);
            return FulfillmentOutcome.Fulfilled;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.PreconditionFailed)
        {
            return await ResolveUnmatchedAsync(orderId, cancellationToken);
        }
    }

    private async Task<FulfillmentOutcome> ResolveUnmatchedAsync(string orderId, CancellationToken cancellationToken)
    {
        using var response = await Container.ReadItemStreamAsync(orderId, new PartitionKey(orderId), cancellationToken: cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException($"Order {orderId} does not exist yet.");
        }

        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(response.Content, cancellationToken: cancellationToken);
        var status = document.RootElement.GetProperty("status").GetString();

        return status == "fulfilled"
            ? FulfillmentOutcome.AlreadyFulfilled
            : throw new InvalidOperationException($"Order {orderId} is '{status}', not confirmed.");
    }
}
