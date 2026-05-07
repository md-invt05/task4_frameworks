using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using task4_frameworks.Models;
using task4_frameworks.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddSingleton<IProcessStore, InMemoryProcessStore>();
builder.Services.AddSingleton<AppMetricsService>();
builder.Services.AddSingleton<DegradationService>();
builder.Services.AddSingleton<BookingStateMachineService>();

builder.Services
    .AddHealthChecks()
    .AddCheck("liveness", () => HealthCheckResult.Healthy("Application is running"), tags: ["live"])
    .AddCheck<ReadinessHealthCheck>("readiness", tags: ["ready"]);

var app = builder.Build();

app.MapGet("/", () => Results.Redirect("/health/live"));

app.MapPost("/api/process/{processKey}/events",
    (string processKey, BookingEventRequest request, BookingStateMachineService stateMachine) =>
    {
        if (string.IsNullOrWhiteSpace(processKey))
        {
            return Results.BadRequest(new { error = "processKey is required" });
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Results.BadRequest(new { error = "idempotencyKey is required" });
        }

        if (string.IsNullOrWhiteSpace(request.CorrelationId))
        {
            return Results.BadRequest(new { error = "correlationId is required" });
        }

        var result = stateMachine.ProcessEvent(processKey, request);
        return result.IsError ? Results.Conflict(result) : Results.Ok(result);
    });

app.MapGet("/api/process/{processKey}", (string processKey, IProcessStore store) =>
{
    var process = store.TryGet(processKey);

    return process is null
        ? Results.NotFound(new { error = "Process was not found" })
        : Results.Ok(BookingProcessResponse.FromProcess(process));
});

app.MapPost("/api/degradation/critical", (DegradationService degradation) =>
{
    degradation.MarkCritical();
    return Results.Ok(new { readiness = "unhealthy" });
});

app.MapDelete("/api/degradation/critical", (DegradationService degradation) =>
{
    degradation.ClearCritical();
    return Results.Ok(new { readiness = "healthy" });
});

app.MapGet("/metrics", (AppMetricsService metrics) => Results.Ok(metrics.GetSnapshot()));

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.Run();

public partial class Program;
