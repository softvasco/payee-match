using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PayeeMatch.Decisions;

namespace PayeeMatch.Api.Tests;

public class MatchingThresholdsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void Without_settings_the_defaults_apply()
    {
        Assert.Equal(new MatchThresholds(), factory.Services.GetRequiredService<DecisionEngine>().Thresholds);
    }

    [Fact]
    public void The_matching_section_sets_both_thresholds()
    {
        using var api = With("1", "0.9");

        var engine = api.Services.GetRequiredService<DecisionEngine>();

        Assert.Equal(new MatchThresholds(1, 0.9), engine.Thresholds);
        Assert.Equal(MatchOutcome.NoMatch, engine.Decide("J. M. Silva", "Joao Manuel Silva").Outcome);
    }

    [Theory]
    [InlineData("0.8", "0.9")]
    [InlineData("1.2", "0.8")]
    [InlineData("0.95", "0")]
    [InlineData("0,95", "0.8")]
    public void Thresholds_that_make_no_sense_stop_the_service_from_starting(string match, string closeMatch)
    {
        using var api = With(match, closeMatch);

        Assert.ThrowsAny<Exception>(() => api.Services);
    }

    private WebApplicationFactory<Program> With(string match, string closeMatch) =>
        factory.WithWebHostBuilder(builder => builder
            .UseSetting("Matching:MatchThreshold", match)
            .UseSetting("Matching:CloseMatchThreshold", closeMatch));
}
