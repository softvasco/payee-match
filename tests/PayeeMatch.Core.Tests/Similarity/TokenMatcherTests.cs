using PayeeMatch.Names;
using PayeeMatch.Similarity;

namespace PayeeMatch.Core.Tests.Similarity;

public class TokenMatcherTests
{
    private const int Precision = 3;

    [Fact]
    public void The_same_name_scores_one()
    {
        Assert.Equal(1, Match("Joao Manuel Silva", "Joao Manuel Silva").Score);
    }

    [Fact]
    public void Word_order_does_not_matter()
    {
        var match = Match("Silva Joao Manuel", "Joao Manuel Silva");

        Assert.Equal(1, match.Score);
        Assert.All(match.Pairs, p => Assert.Equal(TokenPairKind.Exact, p.Kind));
    }

    [Fact]
    public void Initials_pair_with_the_words_they_stand_for()
    {
        var match = Match("J. M. Silva", "Joao Manuel Silva");

        Assert.Equal(
            [("j", "joao", TokenPairKind.Initial), ("m", "manuel", TokenPairKind.Initial)],
            match.Pairs.Where(p => p.Kind == TokenPairKind.Initial).Select(p => (p.Left, p.Right, p.Kind)).OrderBy(p => p.Left));
        Assert.Equal((1 + 0.8 + 0.8) / 3, match.Score, Precision);
    }

    [Fact]
    public void A_missing_middle_name_lowers_the_score_but_does_not_fail_it()
    {
        var match = Match("Joao Silva", "Joao Manuel Silva");

        Assert.Equal(["manuel"], match.UnpairedRight);
        Assert.Equal(2 / 2.3, match.Score, Precision);
    }

    [Fact]
    public void Several_missing_middle_names_cost_no_more_than_one()
    {
        var match = Match("Maria Santos", "Maria Joao Ferreira Santos");

        Assert.Equal(["joao", "ferreira"], match.UnpairedRight);
        Assert.Equal(2 / 2.3, match.Score, Precision);
    }

    [Fact]
    public void A_missing_surname_is_still_no_better_than_a_missing_middle_name()
    {
        Assert.True(Match("Maria", "Maria Joao Ferreira Santos").Score < Match("Maria Santos", "Maria Joao Ferreira Santos").Score);
    }

    [Fact]
    public void A_different_first_name_counts_as_a_contradiction()
    {
        var match = Match("Maria Silva", "Joao Silva");

        Assert.Equal(["maria"], match.UnpairedLeft);
        Assert.Equal(["joao"], match.UnpairedRight);
        Assert.Equal(0.5, match.Score, Precision);
    }

    [Fact]
    public void A_typo_in_a_word_still_pairs_it()
    {
        var pair = Assert.Single(Match("Perreira", "Pereira").Pairs);

        Assert.Equal(TokenPairKind.Similar, pair.Kind);
        Assert.True(pair.Score is > 0.85 and < 1);
    }

    [Fact]
    public void Close_but_different_surnames_do_not_pair()
    {
        Assert.Empty(Match("Silva", "Sousa").Pairs);
    }

    [Fact]
    public void Initials_alone_score_zero()
    {
        var match = Match("J. M. S.", "Joao Manuel Silva");

        Assert.False(match.HasFullWordPair);
        Assert.Equal(0, match.Score);
    }

    [Fact]
    public void A_full_word_beats_an_initial_for_the_same_partner()
    {
        var match = Match("J. Joao Silva", "Joao Silva");

        Assert.Contains(match.Pairs, p => p is { Left: "joao", Right: "joao", Kind: TokenPairKind.Exact });
        Assert.Equal(["j"], match.UnpairedLeft);
    }

    [Fact]
    public void An_empty_name_scores_zero()
    {
        Assert.Equal(0, Match("", "Joao Silva").Score);
    }

    [Fact]
    public void A_question_mark_stands_for_one_letter_of_the_other_word()
    {
        var match = Match("Jo?o Silva", "Joao Silva");

        Assert.Contains(match.Pairs, p => p is { Left: "jo?o", Right: "joao", Kind: TokenPairKind.Placeholder });
        Assert.Equal((0.95 + 1) / 2, match.Score, Precision);
    }

    [Fact]
    public void Each_unknown_letter_costs_a_little()
    {
        var pair = Assert.Single(Match("?n?", "Ana").Pairs);

        Assert.Equal(TokenPairKind.Placeholder, pair.Kind);
        Assert.Equal(0.9, pair.Score, Precision);
    }

    [Fact]
    public void An_unknown_letter_in_a_long_word_costs_no_more_than_a_missing_one()
    {
        var pair = Assert.Single(Match("Silvi?", "Silvia").Pairs);

        Assert.Equal(TokenPairKind.Placeholder, pair.Kind);
        Assert.Equal(JaroWinkler.Similarity("silvi", "silvia"), pair.Score, Precision);
    }

    [Fact]
    public void Known_letters_still_have_to_agree()
    {
        var match = Match("Jo?e", "Joao");

        Assert.DoesNotContain(match.Pairs, p => p.Kind == TokenPairKind.Placeholder);
    }

    [Fact]
    public void Words_of_different_lengths_fall_back_to_spelling_similarity()
    {
        var pair = Assert.Single(Match("Stra?e", "Strasse").Pairs);

        Assert.Equal(TokenPairKind.Similar, pair.Kind);
    }

    [Theory]
    [InlineData("Juergen Mueller", "Jürgen Müller")]
    [InlineData("Jürgen Müller", "Juergen Mueller")]
    [InlineData("Schoeller", "Schöller")]
    public void An_umlaut_written_out_pairs_as_the_same_letter(string left, string right)
    {
        var match = Match(left, right);

        Assert.Equal(1, match.Score);
        Assert.Contains(match.Pairs, p => p.Kind == TokenPairKind.SpelledOut);
    }

    [Fact]
    public void A_plain_e_after_a_vowel_is_not_an_umlaut()
    {
        Assert.DoesNotContain(Match("Michael", "Michał").Pairs, p => p.Kind == TokenPairKind.SpelledOut);
        Assert.DoesNotContain(Match("Rafael", "Rafal").Pairs, p => p.Kind == TokenPairKind.SpelledOut);
    }

    [Fact]
    public void The_same_word_stays_an_exact_pair()
    {
        Assert.Equal(TokenPairKind.Exact, Assert.Single(Match("Mueller", "Mueller").Pairs).Kind);
    }

    [Theory]
    [InlineData("Dyk", "Dijk")]
    [InlineData("Dijkstra", "Dykstra")]
    [InlineData("Bijl", "Byl")]
    public void Dutch_ij_and_y_pair_as_a_variant(string left, string right)
    {
        var pair = Assert.Single(Match(left, right).Pairs);

        Assert.Equal(TokenPairKind.Variant, pair.Kind);
        Assert.Equal(0.8, pair.Score, Precision);
    }

    private static TokenMatch Match(string left, string right) =>
        TokenMatcher.Match(NameNormaliser.Normalise(left), NameNormaliser.Normalise(right));
}
