using Azure.Identity;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using SreLab.FulfillmentWorker.Messaging;
using SreLab.FulfillmentWorker.Processing;
using SreLab.FulfillmentWorker.Storage;
using SreLab.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();

builder.Services.AddOptions<CosmosOptions>()
    .Bind(builder.Configuration.GetSection(CosmosOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Endpoint), "Cosmos:Endpoint is required.");
builder.Services.AddOptions<ServiceBusOptions>()
    .Bind(builder.Configuration.GetSection(ServiceBusOptions.SectionName))
    .ValidateDataAnnotations();

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<CosmosOptions>>().Value;
    var clientOptions = new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway };

    return string.IsNullOrWhiteSpace(options.Key)
        ? new CosmosClient(options.Endpoint, new DefaultAzureCredential(), clientOptions)
        : new CosmosClient(options.Endpoint, options.Key, clientOptions);
});
builder.Services.AddSingleton<IFulfillmentStore, CosmosFulfillmentStore>();
builder.Services.AddSingleton<OrderFulfillmentProcessor>();

builder.Services.AddSingleton(sp =>
    ServiceBusClientFactory.Create(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value));
builder.Services.AddHostedService<ServiceBusFulfillmentService>();

var host = builder.Build();
host.Run();
