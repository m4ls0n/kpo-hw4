using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrdersService.Api;
using OrdersService.Background;
using OrdersService.Data;
using OrdersService.Messaging.RabbitMq;
using OrdersService.Middleware;
using OrdersService.Realtime;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSignalR();
builder.Services.AddSingleton<IOrderStatusNotifier, OrderStatusNotifier>();

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<RabbitMqOptions>>().Value);
builder.Services.AddSingleton<IRabbitMqConnection, RabbitMqConnection>();
builder.Services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();

builder.Services.AddDbContext<OrdersDbContext>(opt =>
{
    var cs = builder.Configuration.GetConnectionString("OrdersDb");
    opt.UseNpgsql(cs);
});

builder.Services.AddHostedService<OutboxDispatcher>();
builder.Services.AddHostedService<PaymentEventsConsumer>();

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
    c.RouteTemplate = "orders/swagger/{documentName}/swagger.json";
});
app.UseSwaggerUI(c =>
{
    c.RoutePrefix = "orders/swagger";
    c.SwaggerEndpoint("/orders/swagger/v1/swagger.json", "OrdersService v1");
});

app.UseUserId();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Health");

app.MapOrdersEndpoints();

app.MapHub<OrderStatusHub>("/orders/ws");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
    db.Database.EnsureCreated();
}

app.Run();