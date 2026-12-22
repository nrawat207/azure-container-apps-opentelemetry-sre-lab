using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using SreLab.GatewayApi.Clients;
using SreLab.GatewayApi.Endpoints;
using SreLab.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

const int MaxRequestBodyBytes = 16 * 1024;
var permitLimit = builder.Configuration.GetValue("RateLimit:PermitLimit", 100);
var orderServiceUrl = builder.Configuration["Services:OrderUrl"]
    ?? throw new InvalidOperationException("Services:OrderUrl is required.");

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaxRequestBodyBytes);

builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddFixedWindowLimiter(GatewayEndpoints.OrdersRateLimitPolicy, window =>
    {
        window.PermitLimit = permitLimit;
        window.Window = TimeSpan.FromMinutes(1);
        window.QueueLimit = 0;
    });
});

builder.Services.AddHttpClient<OrderClient>(client => client.BaseAddress = new Uri(orderServiceUrl))
    .AddStandardResilienceHandler();

var app = builder.Build();
app.UseRateLimiter();
app.MapDefaultEndpoints();
app.MapGatewayEndpoints();

app.Run();

public partial class Program;
