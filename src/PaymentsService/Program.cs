using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentsService.Api;
using PaymentsService.Background;
using PaymentsService.Data;
using PaymentsService.Messaging.RabbitMq;
using PaymentsService.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<RabbitMqOptions>>().Value);
builder.Services.AddSingleton<IRabbitMqConnection, RabbitMqConnection>();
builder.Services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();

builder.Services.AddDbContext<PaymentsDbContext>(opt =>
{
    var cs = builder.Configuration.GetConnectionString("PaymentsDb");
    opt.UseNpgsql(cs);
});

builder.Services.AddHostedService<OutboxDispatcher>();
builder.Services.AddHostedService<PaymentRequestsConsumer>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (InvalidOperationException ex) when (ex.Message.Contains("User id is required", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new { error = "USER_ID_REQUIRED", message = ex.Message });
    }
});
app.UseSwagger(c =>
{
    c.RouteTemplate = "payments/swagger/{documentName}/swagger.json";
});
app.UseSwaggerUI(c =>
{
    c.RoutePrefix = "payments/swagger";
    c.SwaggerEndpoint("/payments/swagger/v1/swagger.json", "PaymentsService v1");
});

app.UseUserId();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Health");

app.MapGroup("/payments").MapAccountsEndpoints();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
    db.Database.EnsureCreated();
}

app.Run();