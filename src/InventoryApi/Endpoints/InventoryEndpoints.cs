using SreLab.InventoryApi.Domain;
using SreLab.InventoryApi.Storage;
using SreLab.ServiceDefaults.Chaos;

namespace SreLab.InventoryApi.Endpoints;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/reservations", ReserveAsync);
        app.MapPut("/stock/{sku}", SetStockAsync);
        return app;
    }

    private static async Task<IResult> ReserveAsync(
        ReservationRequest request,
        IStockRepository stock,
        ChaosInjector chaos,
        CancellationToken cancellationToken)
    {
        var errors = InventoryRules.ValidateReservation(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        await chaos.ApplyLatencyAsync(cancellationToken);

        var outcome = await stock.ReserveAsync(request.OrderId, request.Items, cancellationToken);
        return outcome switch
        {
            ReserveOutcome.Reserved => Results.Json(new { request.OrderId }, statusCode: StatusCodes.Status201Created),
            ReserveOutcome.AlreadyReserved => Results.Ok(new { request.OrderId }),
            _ => Results.Problem(title: "Insufficient stock", statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<IResult> SetStockAsync(
        string sku,
        StockUpdate update,
        IStockRepository stock,
        CancellationToken cancellationToken)
    {
        var errors = InventoryRules.ValidateStock(sku, update);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        await stock.SetAvailableAsync(sku, update.Available, cancellationToken);
        return Results.NoContent();
    }
}
