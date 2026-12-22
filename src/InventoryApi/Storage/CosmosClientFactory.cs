using Azure.Identity;
using Microsoft.Azure.Cosmos;
using SreLab.InventoryApi.Domain;

namespace SreLab.InventoryApi.Storage;

public static class CosmosClientFactory
{
    public static CosmosClient Create(CosmosOptions options)
    {
        var clientOptions = new CosmosClientOptions
        {
            ConnectionMode = ConnectionMode.Gateway,
            UseSystemTextJsonSerializerWithOptions = InventoryJson.Options,
        };

        return string.IsNullOrWhiteSpace(options.Key)
            ? new CosmosClient(options.Endpoint, new DefaultAzureCredential(), clientOptions)
            : new CosmosClient(options.Endpoint, options.Key, clientOptions);
    }
}
