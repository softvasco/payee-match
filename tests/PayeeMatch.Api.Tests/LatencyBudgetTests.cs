using System.Diagnostics.Metrics;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using PayeeMatch.Accounts;
using PayeeMatch.Api.Verification;
using PayeeMatch.Identification;

namespace PayeeMatch.Api.Tests;

[CollectionDefinition(DisableParallelization = true)]
public sealed class RunsAlone;

// other test classes running at the same time would only measure the CPU they steal
[Collection(nameof(RunsAlone))]
public sealed class LatencyBudgetTests : IDisposable
{
    private const double BudgetSeconds = 0.050;
    private const int WarmUpRequests = 200;
    private const int MeasuredRequests = 2_000;

    private static readonly TimeSpan MeasurementWait = TimeSpan.FromSeconds(5);

    private const string PersonIban = "DE89370400440532013000";
    private const string JointIban = "NL91ABNA0417164300";
    private const string CompanyIban = "GB82WEST12345698765432";
    private const string UnknownIban = "BE68539007547034";
    private const string CompanyLei = "5493001KJTIIGC8Y1R12";

    // a mix of what a responder sees: exact, close, wrong, joint, company names, LEIs and unknown accounts
    private static readonly JsonObject[] Requests =
    [
        Request(Name("Joao Manuel Silva"), PersonIban),
        Request(Name("J. M. Silva"), PersonIban),
        Request(Name("Joao Slva"), PersonIban),
        Request(Name("Pedro Almeida"), PersonIban),
        Request(Name("Maria Fernanda Costa"), JointIban),
        Request(Name("Santos Maria"), JointIban),
        Request(Name("Padaria Central"), CompanyIban),
        Request(Name("Padaria Central Limitada"), CompanyIban),
        Request(Lei(CompanyLei), CompanyIban),
        Request(Lei("HWUPKR0MPOU8FGXBT394"), CompanyIban),
        Request(Name("Joao Manuel Silva"), UnknownIban),
    ];

    private readonly WebApplicationFactory<Program> _baseFactory = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public LatencyBudgetTests(ITestOutputHelper output)
    {
        _output = output;
        var directory = new InMemoryAccountDirectory(
        [
            new AccountRecord(PersonIban, ["Joao Manuel Silva"]),
            new AccountRecord(JointIban, ["Maria Santos", "Maria Fernanda Costa"]),
            new AccountRecord(CompanyIban, ["Padaria Central Lda"], PayeeMatch.Identification.Lei.Parse(CompanyLei)),
        ]);
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IAccountDirectory>(directory)));
        _client = _factory.CreateClient();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_p99_of_a_verification_stays_under_50_ms()
    {
        for (var i = 0; i < WarmUpRequests; i++)
        {
            await VerifyAsync(Requests[i % Requests.Length]);
        }

        // the same histogram an OTLP backend would compute the p99 from, read from this host's meters only
        using var durations = new MetricCollector<double>(
            _factory.Services.GetRequiredService<IMeterFactory>(), "Microsoft.AspNetCore.Hosting", "http.server.request.duration");

        for (var i = 0; i < MeasuredRequests; i++)
        {
            await VerifyAsync(Requests[i % Requests.Length]);
        }

        // the server records the duration after the client already has the response
        await durations.WaitForMeasurementsAsync(MeasuredRequests, MeasurementWait);

        var seconds = durations.GetMeasurementSnapshot()
            .Where(measurement => Equals(measurement.Tags["http.route"], PayeeVerificationEndpoint.Route))
            .Select(measurement => measurement.Value)
            .Order()
            .ToArray();

        Assert.Equal(MeasuredRequests, seconds.Length);
        var p50 = Percentile(seconds, 0.50);
        var p99 = Percentile(seconds, 0.99);
        _output.WriteLine($"p50 {p50 * 1000:F2} ms, p99 {p99 * 1000:F2} ms, max {seconds[^1] * 1000:F2} ms over {seconds.Length} requests");
        Assert.True(p99 < BudgetSeconds, $"p99 was {p99 * 1000:F2} ms, budget {BudgetSeconds * 1000} ms");
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _baseFactory.Dispose();
    }

    // nearest rank, the way most dashboards report it
    private static double Percentile(double[] sorted, double rank) =>
        sorted[Math.Max(0, (int)Math.Ceiling(rank * sorted.Length) - 1)];

    private async Task VerifyAsync(JsonObject body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(PayeeVerificationEndpoint.Route, UriKind.Relative))
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add(PayeeVerificationEndpoint.RequestIdHeader, Guid.NewGuid().ToString());
        using var response = await _client.SendAsync(request, Token);
        response.EnsureSuccessStatusCode();
    }

    private static JsonObject Name(string name) => new() { ["name"] = name };

    private static JsonObject Lei(string lei) =>
        new() { ["identification"] = new JsonObject { ["organisationId"] = new JsonObject { ["lei"] = lei } } };

    private static JsonObject Request(JsonObject party, string iban) => new()
    {
        ["party"] = party,
        ["partyAccount"] = new JsonObject { ["iban"] = iban },
        ["partyAgent"] = new JsonObject { ["financialInstitutionId"] = new JsonObject { ["bicfi"] = "ABCDDEFFXXX" } },
        ["requestingAgent"] = new JsonObject { ["financialInstitutionId"] = new JsonObject { ["bicfi"] = "EFGHPTPLXXX" } },
    };
}
