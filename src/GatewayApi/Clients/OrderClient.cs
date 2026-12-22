using System.Text;

namespace SreLab.GatewayApi.Clients;

/// <summary>Forwards requests to OrderApi. Relays the raw JSON so validation stays in OrderApi.</summary>
public sealed class OrderClient(HttpClient httpClient)
{
    public Task<HttpResponseMessage> CreateOrderAsync(string idempotencyKey, string json, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/orders")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return httpClient.SendAsync(request, cancellationToken);
    }

    public Task<HttpResponseMessage> GetOrderAsync(string id, CancellationToken cancellationToken) =>
        httpClient.GetAsync($"/orders/{Uri.EscapeDataString(id)}", cancellationToken);
}
