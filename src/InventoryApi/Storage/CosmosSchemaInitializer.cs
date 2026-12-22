using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;

namespace SreLab.InventoryApi.Storage;

/// <summary>
/// Creates the Cosmos database and container when <see cref="CosmosOptions.CreateIfMissing"/> is set.
/// Runs in the background so the HTTP listener is not blocked while the emulator warms up.
/// </summary>
public sealed partial class CosmosSchemaInitializer(
    CosmosStockRepository repository,
    IOptions<CosmosOptions> options,
    ILogger<CosmosSchemaInitializer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.CreateIfMissing)
        {
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await repository.EnsureCreatedAsync(stoppingToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogNotReady(logger, ex, attempt);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cosmos DB is not ready (attempt {Attempt}). Retrying.")]
    private static partial void LogNotReady(ILogger logger, Exception exception, int attempt);
}
