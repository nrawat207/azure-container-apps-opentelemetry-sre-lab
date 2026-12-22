using Azure.Identity;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using SreLab.OrderApi.Clients;
using SreLab.OrderApi.Domain;
using SreLab.OrderApi.Endpoints;
using SreLab.OrderApi.Messaging;
using SreLab.OrderApi.Services;
using SreLab.OrderApi.Storage;
using SreLab.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

builder.Services.AddOptions<CosmosOptions>()
    .Bind(builder.Configuration.GetSection(CosmosOptions.SectionName))
    .ValidateDataAnnotations();
builder.Services.AddOptions<ServiceBusOptions>()
    .Bind(builder.Configuration.GetSection(ServiceBusOptions.SectionName))
    .ValidateDataAnnotations();

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<CosmosOptions>>().Value;
    var clientOptions = new CosmosClientOptions
    {
        ConnectionMode = ConnectionMode.Gateway,
        UseSystemTextJsonSerializerWithOptions = OrderJson.Options,
    };

    return string.IsNullOrWhiteSpace(options.Key)
        ? new CosmosClient(options.Endpoint, new DefaultAzureCredential(), clientOptions)
        : new CosmosClient(options.Endpoint, options.Key, clientOptions);
});
builder.Services.AddSingleton<CosmosOrderRepository>();
builder.Services.AddSingleton<IOrderRepository>(sp => sp.GetRequiredService<CosmosOrderRepository>());
builder.Services.AddHostedService<CosmosSchemaInitializer>();

builder.Services.AddSingleton(sp =>
    ServiceBusClientFactory.Create(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value));
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<Azure.Messaging.ServiceBus.ServiceBusClient>()
        .CreateSender(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value.QueueName));
builder.Services.AddSingleton<IOrderPublisher, ServiceBusOrderPublisher>();

builder.Services.AddHttpClient<IInventoryClient, InventoryClient>(client =>
        client.BaseAddress = new Uri(builder.Configuration["Services:InventoryUrl"]
            ?? throw new InvalidOperationException("Services:InventoryUrl is required.")))
    .AddStandardResilienceHandler();
builder.Services.AddHttpClient<IPaymentClient, PaymentClient>(client =>
        client.BaseAddress = new Uri(builder.Configuration["Services:PaymentUrl"]
            ?? throw new InvalidOperationException("Services:PaymentUrl is required.")))
    .AddStandardResilienceHandler();

builder.Services.AddScoped<OrderService>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
});

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapOrderEndpoints();

app.Run();

public partial class Program;
