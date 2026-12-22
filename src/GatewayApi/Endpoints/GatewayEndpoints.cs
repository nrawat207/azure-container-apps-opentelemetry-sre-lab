namespace SreLab.GatewayApi.Endpoints;

public static class GatewayEndpoints
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string OrdersRateLimitPolicy = "orders";

    private const int MaxIdempotencyKeyLength = 128;

    public static IEndpointRouteBuilder MapGatewayEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/orders").RequireRateLimiting(OrdersRateLimitPolicy);
        orders.MapPost("", CreateOrderAsync).WithName("GatewayCreateOrder");
        orders.MapGet("/{id}", GetOrderAsync).WithName("GatewayGetOrder");
        return app;
    }

    private static async Task<IResult> CreateOrderAsync(
        HttpContext context,
        Clients.OrderClient orderClient,
        CancellationToken cancellationToken)
    {
        var key = context.Request.Headers[IdempotencyKeyHeader].ToString();
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxIdempotencyKeyLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [IdempotencyKeyHeader] = [$"{IdempotencyKeyHeader} header is required (max {MaxIdempotencyKeyLength} characters)."],
            });
        }

        if (!context.Request.HasJsonContentType())
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        using var reader = new StreamReader(context.Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        try
        {
            using var upstream = await orderClient.CreateOrderAsync(key, body, cancellationToken);
            return await ForwardAsync(upstream, context, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return OrderServiceUnavailable();
        }
    }

    private static async Task<IResult> GetOrderAsync(
        string id,
        HttpContext context,
        Clients.OrderClient orderClient,
        CancellationToken cancellationToken)
    {
        try
        {
            using var upstream = await orderClient.GetOrderAsync(id, cancellationToken);
            return await ForwardAsync(upstream, context, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return OrderServiceUnavailable();
        }
    }

    private static async Task<IResult> ForwardAsync(HttpResponseMessage upstream, HttpContext context, CancellationToken cancellationToken)
    {
        var content = await upstream.Content.ReadAsStringAsync(cancellationToken);
        if (upstream.Headers.Location is { } location)
        {
            context.Response.Headers.Location = location.ToString();
        }

        var contentType = upstream.Content.Headers.ContentType?.MediaType ?? "application/json";
        return Results.Content(content, contentType, statusCode: (int)upstream.StatusCode);
    }

    private static IResult OrderServiceUnavailable() =>
        Results.Problem(title: "Order service is unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
