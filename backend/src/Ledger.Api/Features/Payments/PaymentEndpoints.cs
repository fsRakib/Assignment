using Microsoft.AspNetCore.Mvc;

namespace Ledger.Api.Features.Payments;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/students/{studentId:guid}/payments", TakePayment);
        app.MapPost("/payments/{paymentId:guid}/reversal", Reverse);
    }

    private static async Task<IResult> TakePayment(
        Guid studentId, TakePaymentRequest req, PaymentService service,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var (receipt, created) = await service.TakePaymentAsync(studentId, req, idempotencyKey, ct);
        // A replay of an already-processed request returns the original receipt with 200.
        return created ? Results.Created($"/students/{studentId}", receipt) : Results.Ok(receipt);
    }

    private static async Task<IResult> Reverse(Guid paymentId, ReverseRequest req, PaymentService service, CancellationToken ct) =>
        Results.Created($"/payments/{paymentId}/reversal", await service.ReverseAsync(paymentId, req, ct));
}
