namespace PaymentsService.Middleware;

/// <summary>
/// расширения для регистрации UserIdMiddleware в пайплайне
/// </summary>
public static class UserIdMiddlewareExtensions
{
    public static IApplicationBuilder UseUserId(this IApplicationBuilder app) => app.UseMiddleware<UserIdMiddleware>();
}