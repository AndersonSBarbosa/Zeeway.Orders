using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zeeway.Pedidos.Api;
using Zeeway.Pedidos.Api.Logging;
using Zeeway.Pedidos.Api.Middleware;
using Zeeway.Pedidos.Api.Models;
using Zeeway.Pedidos.Application;
using Zeeway.Pedidos.Application.Abstractions.Payments;
using Zeeway.Pedidos.Application.Abstractions.Persistence;
using Zeeway.Pedidos.Application.Abstractions.Security;
using Zeeway.Pedidos.Application.Interface;
using Zeeway.Pedidos.Infrastructure;
using Zeeway.Pedidos.Infrastructure.db;
using Zeeway.Pedidos.Infrastructure.Model;
using Zeeway.Pedidos.Infrastructure.Repository;
using Zeeway.Pedidos.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddProvider(
    new TextFileLoggerProvider(Path.Combine(AppContext.BaseDirectory, "logs")));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.OperationFilter<IdempotencyKeyHeaderOperationFilter>();
    options.OperationFilter<WebhookOperationFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IPedidoService, PedidoService>();
builder.Services.AddScoped<IPagamentoWebhookService, PagamentoWebhookService>();
builder.Services.AddScoped<IPedidoRepository, PedidoRepository>();
builder.Services.AddScoped<IPagamentoWebhookRepository, PagamentoWebhookRepository>();
builder.Services.AddSingleton<IWebhookSignatureValidator>(
    new WebhookSignatureValidator(builder.Configuration["PaymentGateway:WebhookSecret"]));

var connectionString = builder.Configuration.GetConnectionString("Orders");

builder.Services.AddDbContext<PedidosDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgresql");

var gatewayBaseUrl = builder.Configuration["PaymentGateway:BaseUrl"] ?? "http://localhost:8081";
var gatewayHttp = builder.Services.AddHttpClient<IPagamentoGatewayClient, PagamentoGatewayClient>(client =>
{
    client.BaseAddress = new Uri(gatewayBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});
gatewayHttp.AddStandardResilienceHandler();

if (builder.Configuration.GetValue<bool>("PaymentGateway:UseFakeGateway"))
{
    builder.Services.AddTransient<PagamentoGatewayMockHandler>();
    gatewayHttp.ConfigurePrimaryHttpMessageHandler(() => new PagamentoGatewayMockHandler());
}

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        if (feature?.Error is { } error)
        {
            app.Logger.LogError(
                error,
                "Erro nao tratado ao processar {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }

        var status = feature?.Error switch
        {
            DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
            HttpRequestException or TimeoutException => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status500InternalServerError
        };
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = status == StatusCodes.Status500InternalServerError ? "Erro inesperado do servidor" : "A solicitacao nao pode ser concluida",
            Detail = status == StatusCodes.Status500InternalServerError
                ? "Ocorreu um erro inesperado."
                : feature?.Error.Message
        });
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PedidosDbContext>();
    if (db.Database.IsRelational())
        await db.Database.MigrateAsync();
}

app.Run();

public partial class Program;
