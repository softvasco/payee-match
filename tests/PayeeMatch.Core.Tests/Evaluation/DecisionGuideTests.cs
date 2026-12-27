using System.Globalization;
using PayeeMatch.Decisions;

namespace PayeeMatch.Core.Tests.Evaluation;

/// <summary>Runs the tables of docs/decisions.md, so the guide can't say one thing and the code another.</summary>
public class DecisionGuideTests
{
    private const string TrickyCasesHeader = "| Payer typed | On record |";
    private const string ThresholdsHeader = "| Match | Close match |";

    public static TheoryData<string, string, string, string, string> TrickyCases()
    {
        var cases = new TheoryData<string, string, string, string, string>();
        foreach (var row in Rows(TrickyCasesHeader))
        {
            cases.Add(row[0], row[1], row[2], row[3], row[4]);
        }

        return cases;
    }

    public static TheoryData<double, double, int> Thresholds()
    {
        var thresholds = new TheoryData<double, double, int>();
        foreach (var row in Rows(ThresholdsHeader))
        {
            thresholds.Add(Number(row[0]), Number(row[1]), int.Parse(row[2], CultureInfo.InvariantCulture));
        }

        return thresholds;
    }

    [Theory]
    [MemberData(nameof(TrickyCases))]
    public void Every_tricky_case_comes_out_as_the_guide_says(
        string provided, string onRecord, string score, string outcome, string reasons)
    {
        var decision = new DecisionEngine().Decide(provided, onRecord);

        Assert.Equal(score, decision.Score.ToString("0.000", CultureInfo.InvariantCulture));
        Assert.Equal(outcome, decision.Outcome.ToEpcCode());
        Assert.Equal(reasons, string.Join(", ", decision.Reasons));
    }

    [Theory]
    [MemberData(nameof(Thresholds))]
    public void Other_thresholds_change_the_evaluation_set_as_the_guide_says(double match, double closeMatch, int asExpected)
    {
        var engine = new DecisionEngine(new MatchThresholds(match, closeMatch));

        Assert.Equal(asExpected, EvaluationSet.Load().Count(c => engine.Decide(c.Provided, c.OnRecord).Outcome == c.Expected));
    }

    private static List<string[]> Rows(string header)
    {
        var rows = File.ReadLines(Path.Join(AppContext.BaseDirectory, "docs", "decisions.md"))
            .SkipWhile(line => !line.StartsWith(header, StringComparison.Ordinal))
            .Skip(2)
            .TakeWhile(line => line.StartsWith('|'))
            .Select(line => line.Trim('|').Split('|', StringSplitOptions.TrimEntries))
            .ToList();

        return rows.Count > 0 ? rows : throw new InvalidOperationException($"No table in the guide starts with \"{header}\".");
    }

    private static double Number(string cell) => double.Parse(cell, CultureInfo.InvariantCulture);
}
