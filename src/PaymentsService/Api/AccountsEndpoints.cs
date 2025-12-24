using Microsoft.EntityFrameworkCore;
using PaymentsService.Data;
using PaymentsService.Data.Entities;
using PaymentsService.Middleware;

namespace PaymentsService.Api;

/// <summary>
/// класс AccountsEndpoints
/// </summary>
public static class AccountsEndpoints
{
    public static IEndpointRouteBuilder MapAccountsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/accounts").WithTags("Payments");

        g.MapPost("/", CreateAccount)
            .WithName("CreateAccount")
            .WithSummary("Создать счет (не более одного на пользователя)")
            .Produces(StatusCodes.Status201Created);

        g.MapPost("/topup", TopUp)
            .WithName("TopUpAccount")
            .WithSummary("Пополнить счет");

        g.MapGet("/balance", GetBalance)
            .WithName("GetBalance")
            .WithSummary("Посмотреть баланс счета");

        return app;
    }

    private static async Task<IResult> CreateAccount(HttpContext ctx, PaymentsDbContext db, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        var account = new Account
        {
            UserId = userId,
            Balance = 0m,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Accounts.Add(account);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { error = "ACCOUNT_ALREADY_EXISTS" });
        }

        return Results.Created($"/accounts/balance", new { userId, balance = account.Balance });
    }

    private static async Task<IResult> TopUp(HttpContext ctx, PaymentsDbContext db, AmountRequest req, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        if (req.Amount <= 0)
            return Results.Problem("Amount must be > 0", statusCode: 400);

        var affected = await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE accounts
SET balance = balance + {req.Amount}
WHERE user_id = {userId};", ct);

        if (affected == 0)
            return Results.NotFound(new { error = "ACCOUNT_NOT_FOUND" });

        var balance = await db.Accounts.Where(a => a.UserId == userId).Select(a => a.Balance).SingleAsync(ct);
        return Results.Ok(new { userId, balance });
    }

    private static async Task<IResult> GetBalance(HttpContext ctx, PaymentsDbContext db, CancellationToken ct)
    {
        var userId = UserIdMiddleware.GetUserId(ctx);

        var balance = await db.Accounts.Where(a => a.UserId == userId).Select(a => (decimal?)a.Balance).SingleOrDefaultAsync(ct);

        if (balance is null)
        {
            return Results.NotFound(new { error = "ACCOUNT_NOT_FOUND" });
        }
            
        return Results.Ok(new { userId, balance });
    }
}