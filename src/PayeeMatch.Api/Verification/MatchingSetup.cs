using PayeeMatch.Decisions;

namespace PayeeMatch.Api.Verification;

internal static class MatchingSetup
{
    public const string MatchThresholdSetting = "Matching:MatchThreshold";
    public const string CloseMatchThresholdSetting = "Matching:CloseMatchThreshold";

    // read while starting, so a threshold that makes no sense stops the service instead of the first check
    public static MatchThresholds ReadThresholds(IConfiguration configuration) => new(
        configuration.GetValue(MatchThresholdSetting, MatchThresholds.DefaultMatch),
        configuration.GetValue(CloseMatchThresholdSetting, MatchThresholds.DefaultCloseMatch));
}
