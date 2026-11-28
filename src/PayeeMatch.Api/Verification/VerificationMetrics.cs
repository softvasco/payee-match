using System.Diagnostics.Metrics;

namespace PayeeMatch.Api.Verification;

/// <summary>Counts answered verifications by outcome and times the matching itself.</summary>
public sealed class VerificationMetrics
{
    public const string MeterName = "PayeeMatch";
    public const string VerificationsName = "payee_match.verifications";
    public const string MatchDurationName = "payee_match.match.duration";

    private readonly Counter<long> _verifications;
    private readonly Histogram<double> _matchDuration;

    public VerificationMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);

        var meter = meterFactory.Create(MeterName);
        _verifications = meter.CreateCounter<long>(
            VerificationsName, unit: "{verification}", description: "Verifications answered, by check and outcome code.");

        // the http server duration already covers the whole request; this is the part the matcher owns
        _matchDuration = meter.CreateHistogram<double>(
            MatchDurationName, unit: "s", description: "Time spent deciding the outcome once the account is found.");
    }

    public void Answered(string check, string outcome) =>
        _verifications.Add(1, new KeyValuePair<string, object?>("check", check), new KeyValuePair<string, object?>("outcome", outcome));

    public void Matched(string check, TimeSpan elapsed) =>
        _matchDuration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("check", check));
}
