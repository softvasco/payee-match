using System.Text;
using PayeeMatch.Decisions;

namespace PayeeMatch.Core.Tests.Evaluation;

public sealed record EvaluationCase(string Language, string Category, string Provided, string OnRecord, MatchOutcome Expected);

internal static class EvaluationSet
{
    public static List<EvaluationCase> Load()
    {
        var path = Path.Join(AppContext.BaseDirectory, "Evaluation", "evaluation-set.csv");
        return [.. File.ReadLines(path, Encoding.UTF8)
            .Skip(1)
            .Where(line => line.Length > 0)
            .Select(line => line.Split(';'))
            .Select(f => new EvaluationCase(f[0], f[1], f[2], f[3], Enum.Parse<MatchOutcome>(f[4])))];
    }
}
