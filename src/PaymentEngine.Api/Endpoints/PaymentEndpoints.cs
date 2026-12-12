using MediatR;
using Microsoft.EntityFrameworkCore;
using PaymentEngine.Application.Payments.Commands.ExecutePayment;
using PaymentEngine.Application.Payments.Queries.GetAccounts;
using PaymentEngine.Core.Domain.Exceptions;

namespace PaymentEngine.Api.Endpoints;

public static class PaymentEndpoints
{
    public static WebApplication MapPaymentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api");

        group.MapPost("/payments", async (ExecutePaymentCommand command, ISender sender, CancellationToken ct) =>
        {
            try
            {
                var result = await sender.Send(command, ct);
                return Results.Ok(result);
            }
            catch (InsufficientFundsException ex)
            {
                return Results.UnprocessableEntity(new { error = ex.Message });
            }
            catch (DomainException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Account was modified concurrently. Please retry." });
            }
        });

        group.MapGet("/accounts", async (ISender sender, CancellationToken ct) =>
        {
            var accounts = await sender.Send(new GetAccountsQuery(), ct);
            return Results.Ok(accounts);
        });

        return app;
    }
}