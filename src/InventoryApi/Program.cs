using Microsoft.Extensions.Options;
using SreLab.InventoryApi.Endpoints;
using SreLab.InventoryApi.Storage;
using SreLab.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

builder.Services.AddOptions<CosmosOptions>()
    .Bind(builder.Configuration.GetSection(CosmosOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(sp =>
    CosmosClientFactory.Create(sp.GetRequiredService<IOptions<CosmosOptions>>().Value));
builder.Services.AddSingleton<CosmosStockRepository>();
builder.Services.AddSingleton<IStockRepository>(sp => sp.GetRequiredService<CosmosStockRepository>());
builder.Services.AddHostedService<CosmosSchemaInitializer>();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapInventoryEndpoints();

app.Run();

public partial class Program;
