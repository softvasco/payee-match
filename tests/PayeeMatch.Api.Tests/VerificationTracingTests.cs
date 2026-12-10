using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using PayeeMatch.Accounts;
using PayeeMatch.Api.Verification;

namespace PayeeMatch.Api.Tests;

public sealed class VerificationTracingTests : IDisposable
{
    private const string PersonName = "Joao Manuel Silva";
    private const string PersonIban = "DE89370400440532013000";
    private const string UnknownIban = "BE68539007547034";

    private readonly List<Activity> _spans = [];
    private readonly WebApplicationFactory<Program> _baseFactory = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public VerificationTracingTests()
    {
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IAccountDirectory>(new InMemoryAccountDirectory([new AccountRecord(PersonIban, [PersonName])]));
            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(_spans));
        }));
        _client = _factory.CreateClient();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_name_check_span_carries_the_outcome_score_and_reasons()
    {
        var requestId = Guid.NewGuid().ToString();

        using var response = await VerifyAsync(new JsonObject { ["name"] = "Joao Silva" }, PersonIban, requestId);

        var span = Assert.Single(MatchSpans(requestId));
        Assert.Equal("name", span.GetTagItem(VerificationTracing.CheckTag));
        Assert.Equal("CMTC", span.GetTagItem(VerificationTracing.OutcomeTag));
        Assert.IsType<double>(span.GetTagItem(VerificationTracing.ScoreTag));
        Assert.NotEmpty(Assert.IsType<string[]>(span.GetTagItem(VerificationTracing.ReasonsTag)));
    }

    [Fact]
    public async Task No_span_carries_the_payee_name_or_the_iban()
    {
        var requestId = Guid.NewGuid().ToString();

        using var response = await VerifyAsync(new JsonObject { ["name"] = PersonName }, PersonIban, requestId);

        var traceId = Assert.Single(MatchSpans(requestId)).TraceId;
        var values = Snapshot()
            .Where(span => span.TraceId == traceId)
            .SelectMany(span => span.TagObjects)
            .Select(tag => tag.Value is string[] many ? string.Join(' ', many) : tag.Value?.ToString() ?? string.Empty)
            .ToList();
        Assert.NotEmpty(values);
        Assert.DoesNotContain(values, value => value.Contains("Silva", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(values, value => value.Contains(PersonIban, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task An_account_we_dont_hold_has_an_outcome_but_no_score()
    {
        var requestId = Guid.NewGuid().ToString();
        var lei = new JsonObject { ["organisationId"] = new JsonObject { ["lei"] = "5493001KJTIIGC8Y1R12" } };

        using var response = await VerifyAsync(new JsonObject { ["identification"] = lei }, UnknownIban, requestId);

        var span = Assert.Single(MatchSpans(requestId));
        Assert.Equal("code", span.GetTagItem(VerificationTracing.CheckTag));
        Assert.Equal("NOAP", span.GetTagItem(VerificationTracing.OutcomeTag));
        Assert.Null(span.GetTagItem(VerificationTracing.ScoreTag));
    }

    [Fact]
    public async Task A_rejected_request_has_no_match_span()
    {
        var requestId = Guid.NewGuid().ToString();

        using var response = await VerifyAsync(new JsonObject { ["name"] = PersonName }, "DE00 not an iban", requestId);

        Assert.Empty(MatchSpans(requestId));
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _baseFactory.Dispose();
    }

    // listeners are process-wide, so other test classes' spans land here too
    private List<Activity> MatchSpans(string requestId) =>
        Snapshot()
            .Where(span => span.OperationName == VerificationTracing.MatchActivityName)
            .Where(span => Equals(span.GetTagItem(VerificationTracing.RequestIdTag), requestId))
            .ToList();

    private List<Activity> Snapshot()
    {
        lock (_spans)
        {
            return [.. _spans];
        }
    }

    private async Task<HttpResponseMessage> VerifyAsync(JsonObject party, string iban, string requestId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(PayeeVerificationEndpoint.Route, UriKind.Relative))
        {
            Content = JsonContent.Create(new JsonObject { ["party"] = party, ["partyAccount"] = new JsonObject { ["iban"] = iban } }),
        };
        request.Headers.Add(PayeeVerificationEndpoint.RequestIdHeader, requestId);
        return await _client.SendAsync(request, Token);
    }
}
