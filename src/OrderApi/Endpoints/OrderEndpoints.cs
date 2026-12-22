using Microsoft.AspNetCore.Http.HttpResults;
using SreLab.OrderApi.Domain;
using SreLab.OrderApi.Services;

namespace SreLab.OrderApi.Endpoints;

public static class OrderEndpoints
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/orders");

        orders.MapPost("", async Task<IResult> (
            OrderRequest request,
            HttpRequest httpRequest,
            OrderService service,
            CancellationToken cancellationToken) =>
        {
            var key = httpRequest.Headers[IdempotencyKeyHeader].ToString();
            try
            {
                var result = await service.CreateAsync(request, key, cancellationToken);
                return result.Outcome switch
                {
                    CreateOrderOutcome.Accepted => Results.Accepted($"/orders/{result.Order!.Id}", result.Order),
                    CreateOrderOutcome.Existing => Results.Ok(result.Order),
                    CreateOrderOutcome.Invalid => Results.ValidationProblem(
                        new Dictionary<string, string[]> { ["request"] = result.Errors!.ToArray() }),
                    CreateOrderOutcome.KeyReuseMismatch => Results.Problem(
                        title: "Idempotency-Key was already used with a different payload.",
                        statusCode: StatusCodes.Status422UnprocessableEntity),
                    CreateOrderOutcome.OutOfStock => Results.Problem(
                        title: "One or more items are out of stock.",
                        statusCode: StatusCodes.Status409Conflict),
                    _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError),
                };
            }
            catch (DependencyUnavailableException)
            {
                return Results.Problem(
                    title: "A downstream dependency is unavailable. Retry with the same Idempotency-Key.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        })
        .WithName("CreateOrder");

        orders.MapGet("/{id}", async Task<Results<Ok<Order>, NotFound>> (
            string id,
            OrderService service,
            CancellationToken cancellationToken) =>
        {
            var order = await service.GetAsync(id, cancellationToken);
            return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
        })
        .WithName("GetOrder");

        return app;
    }
}
