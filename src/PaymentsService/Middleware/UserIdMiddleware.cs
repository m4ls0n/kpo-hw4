namespace PaymentsService.Middleware;

/// <summary>
/// класс UserIdMiddleware
/// </summary>
public sealed class UserIdMiddleware
{
    public const string HeaderName = "X-User-Id";
    public const string ItemKey = "UserId";

    private readonly RequestDelegate _next;

    public UserIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        string? userId = null;

        if (context.Request.Headers.TryGetValue(HeaderName, out var hv))
        {
            userId = hv.FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(userId) && context.Request.Query.TryGetValue("user_id", out var qv))
        {
            userId = qv.FirstOrDefault();
        }
            
        if (!string.IsNullOrWhiteSpace(userId))
        {
            context.Items[ItemKey] = userId.Trim();
        }
            
        await _next(context);
    }

    public static string GetUserId(HttpContext ctx)
    {
        if (ctx.Items.TryGetValue(ItemKey, out var val) && val is string s && !string.IsNullOrWhiteSpace(s))
        {
            return s;
        }
            
        throw new InvalidOperationException($"User id is required. Provide it via header {HeaderName} (recommended) or query ?user_id=...");
    }
}