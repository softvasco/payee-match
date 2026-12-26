using BenchmarkDotNet.Attributes;
using PayeeMatch.Names;
using PayeeMatch.Similarity;

namespace PayeeMatch.Benchmarks;

/// <summary>The steps of one decision, each on its own.</summary>
[MemoryDiagnoser]
public class NameBenchmarks
{
    private const string Typed = "Dr. João M. Fernándes da Silva";
    private const string OnRecord = "Joao Manuel Fernandes da Silva";

    private readonly NormalisedName _typed = NameNormaliser.Normalise(Typed);
    private readonly NormalisedName _onRecord = NameNormaliser.Normalise(OnRecord);

    [Benchmark]
    public NormalisedName Normalise() => NameNormaliser.Normalise(Typed);

    [Benchmark]
    public PartyName StripNoiseWords() => NoiseWords.Strip(_typed);

    [Benchmark]
    public double JaroWinklerOnOneWord() => JaroWinkler.Similarity("fernandes", "fernandez");

    [Benchmark]
    public double DamerauLevenshteinOnOneWord() => DamerauLevenshtein.Similarity("fernandes", "fernandez");

    [Benchmark]
    public TokenMatch MatchTokens() => TokenMatcher.Match(_typed, _onRecord);
}
