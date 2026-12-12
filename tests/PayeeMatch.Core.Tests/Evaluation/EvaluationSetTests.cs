using System.Globalization;
using System.Text;
using PayeeMatch.Decisions;

namespace PayeeMatch.Core.Tests.Evaluation;

public sealed record EvaluationCase(string Language, string Category, string Provided, string OnRecord, MatchOutcome Expected);

public class EvaluationSetTests
{
    private const string ReportPathVariable = "PAYEEMATCH_EVALUATION_REPORT";

    private static readonly MatchOutcome[] Outcomes = [MatchOutcome.Match, MatchOutcome.CloseMatch, MatchOutcome.NoMatch];

    private readonly DecisionEngine _engine = new();

    // a match for someone else sends the money with no warning, so that one error is not allowed at all
    [Fact]
    public void No_name_of_someone_else_is_ever_a_match()
    {
        var wrongMatches = Run().Where(r => r.Case.Expected == MatchOutcome.NoMatch && r.Actual == MatchOutcome.Match);

        Assert.Empty(wrongMatches.Select(r => $"{r.Case.Provided} / {r.Case.OnRecord}"));
    }

    [Fact]
    public void Every_language_and_outcome_is_in_the_set()
    {
        var cases = Load();

        Assert.Equal(["de", "es", "fr", "nl", "other", "pt"], cases.Select(c => c.Language).Distinct().Order(StringComparer.Ordinal));
        Assert.All(Outcomes, outcome => Assert.Contains(cases, c => c.Expected == outcome));
    }

    [Fact]
    public void The_report_lists_precision_and_recall_per_outcome()
    {
        var report = Report(Run());

        TestContext.Current.TestOutputHelper?.WriteLine(report);

        // docs/evaluation.md is regenerated from here, so its numbers are always the ones this test saw
        if (Environment.GetEnvironmentVariable(ReportPathVariable) is { Length: > 0 } path)
        {
            File.WriteAllText(path, report);
        }

        Assert.All(Outcomes, outcome => Assert.Contains($"| {outcome} |", report, StringComparison.Ordinal));
    }

    private List<(EvaluationCase Case, MatchOutcome Actual)> Run() =>
        [.. Load().Select(c => (c, _engine.Decide(c.Provided, c.OnRecord).Outcome))];

    private static List<EvaluationCase> Load()
    {
        var path = Path.Join(AppContext.BaseDirectory, "Evaluation", "evaluation-set.csv");
        return [.. File.ReadLines(path, Encoding.UTF8)
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(';'))
            .Select(f => new EvaluationCase(f[0], f[1], f[2], f[3], Enum.Parse<MatchOutcome>(f[4])))];
    }

    private static string Report(List<(EvaluationCase Case, MatchOutcome Actual)> results)
    {
        var report = new StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"{results.Count} cases, {results.Count(r => r.Actual == r.Case.Expected)} as expected.");
        report.AppendLine();
        report.AppendLine("| Outcome | Expected | Answered | Correct | Precision | Recall |");
        report.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var outcome in Outcomes)
        {
            var expected = results.Count(r => r.Case.Expected == outcome);
            var answered = results.Count(r => r.Actual == outcome);
            var correct = results.Count(r => r.Case.Expected == outcome && r.Actual == outcome);
            report.AppendLine(CultureInfo.InvariantCulture,
                $"| {outcome} | {expected} | {answered} | {correct} | {Ratio(correct, answered)} | {Ratio(correct, expected)} |");
        }

        report.AppendLine();
        report.AppendLine("| Language | Category | Provided | On record | Expected | Answered |");
        report.AppendLine("|---|---|---|---|---|---|");
        foreach (var (c, actual) in results.Where(r => r.Actual != r.Case.Expected))
        {
            report.AppendLine(CultureInfo.InvariantCulture,
                $"| {c.Language} | {c.Category} | {c.Provided} | {c.OnRecord} | {c.Expected} | {actual} |");
        }

        return report.ToString();
    }

    private static string Ratio(int part, int whole) =>
        whole == 0 ? "n/a" : ((double)part / whole).ToString("0.00", CultureInfo.InvariantCulture);
}
