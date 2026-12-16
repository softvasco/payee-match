using PayeeMatch.Names;

namespace PayeeMatch.Similarity;

/// <summary>How a token of one name was paired with a token of the other.</summary>
public enum TokenPairKind
{
    Exact,
    Similar,
    Initial,

    /// <summary>Same length and the same letters, apart from ? standing in for letters the scheme couldn't carry.</summary>
    Placeholder,

    /// <summary>One side writes a letter out the way people type it without the key, such as ue for ü.</summary>
    SpelledOut,

    /// <summary>Two spellings of the same sound that are both in use as names, such as ij and y in Dutch.</summary>
    Variant,
}

public sealed record TokenPair(string Left, string Right, TokenPairKind Kind, double Score);

/// <summary>Two names compared word by word, with the pairs behind the score.</summary>
public sealed record TokenMatch(
    double Score,
    IReadOnlyList<TokenPair> Pairs,
    IReadOnlyList<string> UnpairedLeft,
    IReadOnlyList<string> UnpairedRight)
{
    public bool HasFullWordPair => Pairs.Any(p => p.Kind != TokenPairKind.Initial);
}

/// <summary>Compares names token by token, in any word order and with initials.</summary>
public static class TokenMatcher
{
    // below this two words are different names, not a typo
    private const double SimilarTokenThreshold = 0.85;

    private const double InitialScore = 0.8;

    // Dijk and Dyk are both real family names, so the payer should still get to look
    private const double VariantScore = 0.8;

    private const double UnknownLetterPenalty = 0.05;

    // a middle name only one side has costs less than a word that contradicts the other side
    private const double MissingTokenWeight = 0.3;

    public static TokenMatch Match(NormalisedName left, NormalisedName right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var pairs = new List<TokenPair>();
        var usedLeft = new bool[left.Tokens.Count];
        var usedRight = new bool[right.Tokens.Count];

        // greedy is enough for a handful of tokens, and it lets a full word win over an initial
        var candidates =
            from i in Enumerable.Range(0, left.Tokens.Count)
            from j in Enumerable.Range(0, right.Tokens.Count)
            let pair = SpelledOutPair(left, i, right, j) ?? Pair(left.Tokens[i], right.Tokens[j])
            where pair is not null
            orderby pair.Score descending, pair.Kind
            select (i, j, pair);

        foreach (var (i, j, pair) in candidates)
        {
            if (usedLeft[i] || usedRight[j])
            {
                continue;
            }

            usedLeft[i] = usedRight[j] = true;
            pairs.Add(pair);
        }

        var unpairedLeft = left.Tokens.Where((_, i) => !usedLeft[i]).ToList();
        var unpairedRight = right.Tokens.Where((_, j) => !usedRight[j]).ToList();

        return new TokenMatch(Score(pairs, unpairedLeft.Count, unpairedRight.Count), pairs, unpairedLeft, unpairedRight);
    }

    private static TokenPair? Pair(string left, string right)
    {
        if (left == right)
        {
            return new TokenPair(left, right, TokenPairKind.Exact, 1);
        }

        if (IsInitialOf(left, right) || IsInitialOf(right, left))
        {
            return new TokenPair(left, right, TokenPairKind.Initial, InitialScore);
        }

        if (IsPlaceholderPair(left, right, out var unknowns))
        {
            return new TokenPair(left, right, TokenPairKind.Placeholder, PlaceholderScore(left, right, unknowns));
        }

        if (DutchY(left) == DutchY(right))
        {
            return new TokenPair(left, right, TokenPairKind.Variant, VariantScore);
        }

        var similarity = JaroWinkler.Similarity(left, right);
        return similarity >= SimilarTokenThreshold && left.Length > 1 && right.Length > 1
            ? new TokenPair(left, right, TokenPairKind.Similar, similarity)
            : null;
    }

    // only the side that had the umlaut is spelled out, so Michael never pairs with Michał
    private static TokenPair? SpelledOutPair(NormalisedName left, int i, NormalisedName right, int j) =>
        left.Tokens[i] != right.Tokens[j]
        && (left.Tokens[i] == right.SpelledOutTokens[j] || left.SpelledOutTokens[i] == right.Tokens[j])
            ? new TokenPair(left.Tokens[i], right.Tokens[j], TokenPairKind.SpelledOut, 1)
            : null;

    private static bool IsPlaceholderPair(string left, string right, out int unknowns)
    {
        unknowns = 0;
        if (left.Length != right.Length)
        {
            return false;
        }

        for (var i = 0; i < left.Length; i++)
        {
            if (left[i] == NameNormaliser.UnknownLetter || right[i] == NameNormaliser.UnknownLetter)
            {
                unknowns++;
            }
            else if (left[i] != right[i])
            {
                return false;
            }
        }

        return unknowns > 0;
    }

    // a ? at the end of a long word shouldn't cost more than a dropped letter would
    private static double PlaceholderScore(string left, string right, int unknowns)
    {
        var dropped = JaroWinkler.Similarity(WithoutUnknowns(left), WithoutUnknowns(right));
        return Math.Max(1 - (UnknownLetterPenalty * unknowns), dropped);
    }

    private static string WithoutUnknowns(string token) => token.Replace(NameNormaliser.UnknownLetter.ToString(), string.Empty, StringComparison.Ordinal);

    private static string DutchY(string token) => token.Replace("ij", "y", StringComparison.Ordinal);

    private static bool IsInitialOf(string initial, string word) =>
        initial.Length == 1 && word.Length > 1 && word[0] == initial[0];

    private static double Score(List<TokenPair> pairs, int unpairedLeft, int unpairedRight)
    {
        // initials alone ("j m s" against "joao manuel silva") say too little about who it is
        if (!pairs.Any(p => p.Kind != TokenPairKind.Initial))
        {
            return 0;
        }

        var contradicting = Math.Min(unpairedLeft, unpairedRight);
        // a payer types first and last name, so how many middle names the record has says little
        var missing = Math.Min(Math.Abs(unpairedLeft - unpairedRight), 1);
        var weight = pairs.Count + contradicting + (MissingTokenWeight * missing);
        return pairs.Sum(p => p.Score) / weight;
    }
}
