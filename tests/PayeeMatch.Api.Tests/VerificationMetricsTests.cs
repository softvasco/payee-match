using System.Diagnostics.Metrics;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using PayeeMatch.Accounts;
using PayeeMatch.Api.Verification;

namespace PayeeMatch.Api.Tests;

public sealed class VerificationMetricsTests : IDisposable
{
    private const string PersonIban = "DE89370400440532013000";
    private const string UnknownIban = "BE68539007547034";

    private readonly WebApplicationFactory<Program> _baseFactory = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly MetricCollector<long> _verifications;
    private readonly MetricCollector<double> _matchDuration;

    public VerificationMetricsTests()
    {
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IAccountDirectory>(new InMemoryAccountDirectory([new AccountRecord(PersonIban, ["Joao Manuel Silva"])]))));
        _client = _factory.CreateClient();

        var meters = _factory.Services.GetRequiredService<IMeterFactory>();
        _verifications = new MetricCollector<long>(meters, VerificationMetrics.MeterName, VerificationMetrics.VerificationsName);
        _matchDuration = new MetricCollector<double>(meters, VerificationMetrics.MeterName, VerificationMetrics.MatchDurationName);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_name_check_is_counted_with_its_outcome_and_timed()
    {
        using var response = await VerifyAsync(new JsonObject { ["name"] = "Joao Manuel Silva" }, PersonIban);

        var counted = Assert.Single(_verifications.GetMeasurementSnapshot());
        Assert.Equal(1, counted.Value);
        Assert.Equal("name", counted.Tags["check"]);
        Assert.Equal("MTCH", counted.Tags["outcome"]);

        var timed = Assert.Single(_matchDuration.GetMeasurementSnapshot());
        Assert.Equal("name", timed.Tags["check"]);
        Assert.True(timed.Value >= 0);
    }

    [Fact]
    public async Task A_code_check_for_an_account_we_dont_hold_is_counted_as_noap()
    {
        var lei = new JsonObject { ["organisationId"] = new JsonObject { ["lei"] = "5493001KJTIIGC8Y1R12" } };

        using var response = await VerifyAsync(new JsonObject { ["identification"] = lei }, UnknownIban);

        var counted = Assert.Single(_verifications.GetMeasurementSnapshot());
        Assert.Equal("code", counted.Tags["check"]);
        Assert.Equal("NOAP", counted.Tags["outcome"]);
    }

    [Fact]
    public async Task A_rejected_request_is_not_counted_as_a_verification()
    {
        using var response = await VerifyAsync(new JsonObject { ["name"] = "Joao Manuel Silva" }, "DE00 not an iban");

        Assert.Empty(_verifications.GetMeasurementSnapshot());
        Assert.Empty(_matchDuration.GetMeasurementSnapshot());
    }

    public void Dispose()
    {
        _verifications.Dispose();
        _matchDuration.Dispose();
        _client.Dispose();
        _factory.Dispose();
        _baseFactory.Dispose();
    }

    private async Task<HttpResponseMessage> VerifyAsync(JsonObject party, string iban)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(PayeeVerificationEndpoint.Route, UriKind.Relative))
        {
            Content = JsonContent.Create(new JsonObject { ["party"] = party, ["partyAccount"] = new JsonObject { ["iban"] = iban } }),
        };
        request.Headers.Add(PayeeVerificationEndpoint.RequestIdHeader, "4f0b8c2e-6f1d-4a57-9f3e-1c2d3e4f5a6b");
        return await _client.SendAsync(request, Token);
    }
}
