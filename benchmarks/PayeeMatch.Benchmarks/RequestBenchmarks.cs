using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BenchmarkDotNet.Attributes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PayeeMatch.Accounts;
using PayeeMatch.Api.Verification;

namespace PayeeMatch.Benchmarks;

/// <summary>One verification through the whole ASP.NET Core pipeline, without a network or a database.</summary>
// in process, so the test host still finds the API's own assembly and settings next to this one
[InProcess]
[MemoryDiagnoser]
public class RequestBenchmarks
{
    private const string HeldIban = "DE89370400440532013000";
    private const string UnknownIban = "BE68539007547034";

    private WebApplicationFactory<PayeeVerificationRequest> _root = null!;
    private WebApplicationFactory<PayeeVerificationRequest> _factory = null!;
    private HttpClient _client = null!;

    [GlobalSetup]
    public void Start()
    {
        var directory = new InMemoryAccountDirectory([new AccountRecord(HeldIban, ["João Manuel da Silva"])]);
        _root = new WebApplicationFactory<PayeeVerificationRequest>();
        _factory = _root.WithWebHostBuilder(builder => builder
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureTestServices(services => services.AddSingleton<IAccountDirectory>(directory)));
        _client = _factory.CreateClient();
    }

    [GlobalCleanup]
    public void Stop()
    {
        _client.Dispose();
        _factory.Dispose();
        _root.Dispose();
    }

    [Benchmark]
    public Task<string> CloseMatch() => VerifyAsync(HeldIban, "CMTC");

    [Benchmark]
    public Task<string> UnknownAccount() => VerifyAsync(UnknownIban, "NOAP");

    private async Task<string> VerifyAsync(string iban, string expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(PayeeVerificationEndpoint.Route, UriKind.Relative))
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["party"] = new JsonObject { ["name"] = "Joao Silva" },
                ["partyAccount"] = new JsonObject { ["iban"] = iban },
                ["partyAgent"] = Agent("ABCDDEFFXXX"),
                ["requestingAgent"] = Agent("EFGHPTPLXXX"),
            }),
        };
        request.Headers.Add(PayeeVerificationEndpoint.RequestIdHeader, "123e4567-e89b-12d3-a456-426614174000");
        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        // a 400 is fast too, and would make a nice wrong number
        return body.Contains(expected, StringComparison.Ordinal) ? body : throw new InvalidOperationException(body);
    }

    private static JsonObject Agent(string bic) => new() { ["financialInstitutionId"] = new JsonObject { ["bicfi"] = bic } };
}
