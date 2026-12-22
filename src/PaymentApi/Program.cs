using SreLab.PaymentApi.Endpoints;
using SreLab.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapPaymentEndpoints();

app.Run();

public partial class Program;
