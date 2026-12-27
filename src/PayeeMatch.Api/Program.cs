using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using PayeeMatch.Accounts;
using PayeeMatch.Api.Verification;
using PayeeMatch.Decisions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new DecisionEngine(MatchingSetup.ReadThresholds(builder.Configuration)));
builder.Services.AddSingleton<VerificationMetrics>();

var telemetry = builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource(VerificationTracing.SourceName)
        .AddAspNetCoreInstrumentation(options => options.Filter = context => !context.Request.Path.StartsWithSegments("/health")))
    .WithMetrics(metrics => metrics
        .AddMeter(VerificationMetrics.MeterName)
        .AddAspNetCoreInstrumentation());

// without a collector there is nowhere to send them, and the exporter would only log failures
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    telemetry.UseOtlpExporter();
}

// a bank registers its own directory; without one every check answers NOAP
builder.Services.TryAddSingleton<IAccountDirectory>(new InMemoryAccountDirectory([]));

var app = builder.Build();

// a body that isn't JSON fails before the endpoint runs; this gives it a ProblemDetails body too
app.UseStatusCodePages();

app.MapHealthChecks("/health");
app.MapPayeeVerification();

app.Run();
