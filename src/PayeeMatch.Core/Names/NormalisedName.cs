namespace PayeeMatch.Names;

/// <summary>A name reduced to lower-case tokens with no accents or punctuation, ready to compare.</summary>
public sealed record NormalisedName
{
    internal NormalisedName(string original, IReadOnlyList<string> tokens, IReadOnlyList<string> spelledOutTokens)
    {
        Original = original;
        Tokens = tokens;
        SpelledOutTokens = spelledOutTokens;
        Value = string.Join(' ', tokens);
    }

    public string Original { get; }

    public string Value { get; }

    public IReadOnlyList<string> Tokens { get; }

    /// <summary>The same tokens with ä, ö and ü written as ae, oe and ue, the way a German types them without the key.</summary>
    public IReadOnlyList<string> SpelledOutTokens { get; }

    public bool IsEmpty => Tokens.Count == 0;

    public bool Equals(NormalisedName? other) => other is not null && Value == other.Value;

    public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);

    public override string ToString() => Value;
}
