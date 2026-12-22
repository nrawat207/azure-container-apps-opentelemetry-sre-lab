using System.Security.Cryptography;
using System.Text;
using SreLab.ServiceDefaults.Chaos;

namespace SreLab.PaymentApi.Endpoints;

public sealed record PaymentRequest(string OrderId, long AmountCents);

public static class PaymentEndpoints
{
    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/payments", ChargeAsync);
        return app;
    }

    private static IResult ChargeAsync(PaymentRequest request, ChaosInjector chaos)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId) || request.OrderId.Length > 64)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["orderId"] = ["orderId is required (max 64 characters)."],
            });
        }

        if (request.AmountCents < 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["amountCents"] = ["amountCents must not be negative."],
            });
        }

        if (chaos.ShouldFail())
        {
            return Results.Problem(title: "Payment provider unavailable (chaos)", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        // Deterministic per order, so a retried charge returns the same payment id.
        var paymentId = DerivePaymentId(request.OrderId);
        return Results.Json(
            new { paymentId, request.OrderId, request.AmountCents, status = "captured" },
            statusCode: StatusCodes.Status201Created);
    }

    private static Guid DerivePaymentId(string orderId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"payment:{orderId}"));
        return new Guid(hash.AsSpan(0, 16));
    }
}
