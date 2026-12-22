using System.ComponentModel.DataAnnotations;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using SreLab.OrderApi.Domain;

namespace SreLab.OrderApi.Storage;

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    [Required]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Account key. Leave empty to authenticate with <see cref="Azure.Identity.DefaultAzureCredential"/>.</summary>
    public string? Key { get; set; }

    public string DatabaseName { get; set; } = "srelab";

    public string ContainerName { get; set; } = "orders";

    /// <summary>Creates the database and container at startup. Enabled in local compose only.</summary>
    public bool CreateIfMissing { get; set; }
}

public sealed class CosmosOrderRepository(CosmosClient client, IOptions<CosmosOptions> options) : IOrderRepository
{
    private readonly CosmosOptions _options = options.Value;

    private Container Container => client.GetContainer(_options.DatabaseName, _options.ContainerName);

    public async Task<Order?> GetAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            var response = await Container.ReadItemAsync<Order>(id, new PartitionKey(id), cancellationToken: cancellationToken);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> TryCreateAsync(Order order, CancellationToken cancellationToken)
    {
        try
        {
            await Container.CreateItemAsync(order, new PartitionKey(order.Id), cancellationToken: cancellationToken);
            return true;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            return false;
        }
    }

    public async Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        await Container.UpsertItemAsync(order, new PartitionKey(order.Id), cancellationToken: cancellationToken);
    }

    /// <summary>Creates the database and container when they are missing. Used by local compose only.</summary>
    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        var database = await client.CreateDatabaseIfNotExistsAsync(_options.DatabaseName, cancellationToken: cancellationToken);
        await database.Database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(_options.ContainerName, "/id"),
            cancellationToken: cancellationToken);
    }
}
