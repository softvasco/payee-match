using BenchmarkDotNet.Attributes;
using PayeeMatch.Decisions;

namespace PayeeMatch.Benchmarks;

/// <summary>A whole decision, from two raw names to an outcome with its reasons.</summary>
[MemoryDiagnoser]
public class DecisionBenchmarks
{
    // 140 characters is what a payment message has room for; short words make the most pairs to compare
    private static readonly string LongTyped = string.Join(' ', Enumerable.Range(0, 35).Select(i => $"a{(char)('a' + (i % 26))}{i % 10}"));
    private static readonly string LongOnRecord = string.Join(' ', Enumerable.Range(0, 35).Select(i => $"b{(char)('a' + (i % 26))}{i % 10}"));

    private readonly DecisionEngine _engine = new();

    [Benchmark(Baseline = true)]
    public PayeeDecision SameName() => _engine.Decide("João Silva", "Joao Silva");

    [Benchmark]
    public PayeeDecision MissingMiddleName() => _engine.Decide("Joao Silva", "João Manuel da Silva");

    [Benchmark]
    public PayeeDecision SomeoneElse() => _engine.Decide("Pedro Almeida", "João Manuel da Silva");

    [Benchmark]
    public HolderDecision JointAccount() => _engine.Decide("Maria Costa", ["João Manuel da Silva", "Maria Fernanda Costa"]);

    [Benchmark]
    public PayeeDecision LongestNames() => _engine.Decide(LongTyped, LongOnRecord);
}
