using System.Diagnostics;
using PayeeMatch.Decisions;

namespace PayeeMatch.Api.Verification;

/// <summary>One span per answered verification, never with a name or IBAN (ADR 0002).</summary>
public static class VerificationTracing
{
    public const string SourceName = "PayeeMatch";
    public const string MatchActivityName = "payee_match.match";
    public const string CheckTag = "payee_match.check";
    public const string RequestIdTag = "payee_match.request_id";
    public const string OutcomeTag = "payee_match.outcome";
    public const string ScoreTag = "payee_match.score";
    public const string ReasonsTag = "payee_match.reasons";

    private static readonly ActivitySource Source = new(SourceName);

    public static Activity? StartMatch(string check, string requestId)
    {
        var activity = Source.StartActivity(MatchActivityName);
        activity?.SetTag(CheckTag, check);
        activity?.SetTag(RequestIdTag, requestId);
        return activity;
    }

    public static void Decided(Activity? activity, string outcome, PayeeDecision? decision)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag(OutcomeTag, outcome);

        // no decision means no account to compare with (NOAP), so there's no score to report
        if (decision is not null)
        {
            activity.SetTag(ScoreTag, decision.Score);
            activity.SetTag(ReasonsTag, decision.Reasons.Select(reason => reason.ToString()).ToArray());
        }
    }
}
