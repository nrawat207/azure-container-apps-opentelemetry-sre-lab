using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using SreLab.InventoryApi.Domain;

namespace SreLab.InventoryApi.Storage;

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    [Required]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Account key. Leave empty to authenticate with <see cref="Azure.Identity.DefaultAzureCredential"/>.</summary>
    public string? Key { get; set; }

    public string DatabaseName { get; set; } = "srelab";

    public string ContainerName { get; set; } = "inventory";

    /// <summary>Creates the database and container at startup. Enabled in local compose only.</summary>
    public bool CreateIfMissing { get; set; }
}

public sealed class CosmosStockRepository(CosmosClient client, IOptions<CosmosOptions> options) : IStockRepository
{
    private const int MaxAttempts = 3;

    private readonly CosmosOptions _options = options.Value;

    private Container Container => client.GetContainer(_options.DatabaseName, _options.ContainerName);

    private static PartitionKey Partition => new(StockIds.PartitionValue);

    public async Task<ReserveOutcome> ReserveAsync(string orderId, IReadOnlyList<ReservationLine> lines, CancellationToken cancellationToken)
    {
        var reservationId = StockIds.ForReservation(orderId);

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (await ReservationExistsAsync(reservationId, cancellationToken))
            {
                return ReserveOutcome.AlreadyReserved;
            }

            var batch = Container.CreateTransactionalBatch(Partition);
            foreach (var line in lines)
            {
                var current = await ReadStockAsync(line.Sku, cancellationToken);
                if (current is null || current.Value.Item.Available < line.Quantity)
                {
                    return ReserveOutcome.OutOfStock;
                }

                var (item, etag) = current.Value;
                var updated = item with { Available = item.Available - line.Quantity };
                batch.ReplaceItem(updated.Id, updated, new TransactionalBatchItemRequestOptions { IfMatchEtag = etag });
            }

            batch.CreateItem(new ReservationDocument(
                reservationId,
                StockIds.PartitionValue,
                orderId,
                lines,
                DateTimeOffset.UtcNow));

            using var response = await batch.ExecuteAsync(cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return ReserveOutcome.Reserved;
            }

            // A concurrent request wrote the reservation first; the batch was rolled back, so nothing was decremented twice.
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                return ReserveOutcome.AlreadyReserved;
            }

            // Stock changed between read and write (ETag mismatch). Re-read and try again.
            if (response.StatusCode != HttpStatusCode.PreconditionFailed)
            {
                throw new InvalidOperationException($"Reservation batch failed with status {(int)response.StatusCode}.");
            }
        }

        throw new InvalidOperationException($"Reservation for '{orderId}' did not succeed after {MaxAttempts} attempts due to concurrent stock updates.");
    }

    public async Task SetAvailableAsync(string sku, int available, CancellationToken cancellationToken)
    {
        var item = new StockItem(StockIds.ForSku(sku), StockIds.PartitionValue, sku, available);
        await Container.UpsertItemAsync(item, Partition, cancellationToken: cancellationToken);
    }

    /// <summary>Creates the database and container when they are missing. Used by local compose only.</summary>
    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        var database = await client.CreateDatabaseIfNotExistsAsync(_options.DatabaseName, cancellationToken: cancellationToken);
        await database.Database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(_options.ContainerName, "/pk"),
            cancellationToken: cancellationToken);
    }

    private async Task<bool> ReservationExistsAsync(string reservationId, CancellationToken cancellationToken)
    {
        using var response = await Container.ReadItemStreamAsync(reservationId, Partition, cancellationToken: cancellationToken);
        return response.StatusCode == HttpStatusCode.OK;
    }

    private async Task<(StockItem Item, string ETag)?> ReadStockAsync(string sku, CancellationToken cancellationToken)
    {
        try
        {
            var response = await Container.ReadItemAsync<StockItem>(StockIds.ForSku(sku), Partition, cancellationToken: cancellationToken);
            return (response.Resource, response.ETag);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
