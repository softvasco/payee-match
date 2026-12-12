using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace PayeeMatch.Names;

/// <summary>Strips everything that shouldn't decide a match: case, accents, punctuation and spacing.</summary>
public static class NameNormaliser
{
    public const char UnknownLetter = '?';

    // letters that NFKD leaves alone because they aren't an accent on a base letter
    private static readonly FrozenDictionary<char, string> Folds = new Dictionary<char, string>
    {
        ['ß'] = "ss", ['æ'] = "ae", ['œ'] = "oe", ['ø'] = "o", ['ł'] = "l",
        ['đ'] = "d", ['ð'] = "d", ['þ'] = "th", ['ı'] = "i", ['ŀ'] = "l",
    }.ToFrozenDictionary();

    private const char Diaeresis = '\u0308';

    public static NormalisedName Normalise(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var tokens = new List<string>();
        var spelledOutTokens = new List<string>();
        var current = new StringBuilder();
        var spelledOut = new StringBuilder();

        // question marks seen before any letter of the word; they only count once a letter follows
        var leadingUnknowns = 0;

        foreach (var c in name.Normalize(NormalizationForm.FormKD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                // German writes ü as ue without the key, so keep that spelling next to the plain one
                if (c == Diaeresis && spelledOut.Length > 0 && spelledOut[^1] is 'a' or 'o' or 'u')
                {
                    spelledOut.Append('e');
                }

                continue;
            }

            var lower = char.ToLowerInvariant(c);
            if (Folds.TryGetValue(lower, out var folded))
            {
                AppendLetters(current, spelledOut, ref leadingUnknowns, folded);
            }
            else if (char.IsLetterOrDigit(lower))
            {
                AppendLetters(current, spelledOut, ref leadingUnknowns, lower.ToString());
            }
            else if (lower == UnknownLetter)
            {
                // some PSPs send ? for letters outside the SEPA set, so "Jo?o" is still one word (ADR 0003)
                if (current.Length > 0)
                {
                    current.Append(UnknownLetter);
                    spelledOut.Append(UnknownLetter);
                }
                else
                {
                    leadingUnknowns++;
                }
            }
            else if (IsJoiner(lower))
            {
                // O'Neill and D'Almeida are one word, not two
                continue;
            }
            else
            {
                leadingUnknowns = 0;
                Flush(current, tokens);
                Flush(spelledOut, spelledOutTokens);
            }
        }

        Flush(current, tokens);
        Flush(spelledOut, spelledOutTokens);
        return new NormalisedName(name, tokens, spelledOutTokens);
    }

    private static void AppendLetters(StringBuilder current, StringBuilder spelledOut, ref int leadingUnknowns, string letters)
    {
        current.Append(UnknownLetter, leadingUnknowns).Append(letters);
        spelledOut.Append(UnknownLetter, leadingUnknowns).Append(letters);
        leadingUnknowns = 0;
    }

    private static bool IsJoiner(char c) => c is '\'' or '\u2019' or '\u02bc' or '`';

    private static void Flush(StringBuilder current, List<string> tokens)
    {
        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
            current.Clear();
        }
    }
}
