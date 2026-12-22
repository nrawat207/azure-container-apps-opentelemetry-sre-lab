using System.Net.Http.Json;

namespace SreLab.OrderApi.Clients;

public interface IPaymentClient
{
    Task ChargeAsync(string orderId, long amountCents, CancellationToken cancellationToken);
}

public sealed class PaymentClient(HttpClient httpClient) : IPaymentClient
{
    public async Task ChargeAsync(string orderId, long amountCents, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "/payments",
            new { orderId, amountCents },
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
