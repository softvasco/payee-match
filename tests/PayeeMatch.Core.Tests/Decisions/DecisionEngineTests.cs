using PayeeMatch.Decisions;

namespace PayeeMatch.Core.Tests.Decisions;

public class DecisionEngineTests
{
    private readonly DecisionEngine _engine = new();

    [Fact]
    public void Case_accents_and_titles_alone_still_make_a_match()
    {
        var decision = _engine.Decide("DR. JOÃO SILVA", "Joao Silva");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.SameNameAfterNormalisation], decision.Reasons);
    }

    [Fact]
    public void The_same_words_in_another_order_are_a_match()
    {
        var decision = _engine.Decide("Silva Joao", "Joao Silva");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.WordOrderDiffers], decision.Reasons);
    }

    [Fact]
    public void Initials_for_the_given_names_are_a_close_match()
    {
        var decision = _engine.Decide("J. M. Silva", "Joao Manuel Silva");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.InitialUsed], decision.Reasons);
    }

    [Fact]
    public void A_missing_middle_name_is_a_close_match()
    {
        var decision = _engine.Decide("Joao Silva", "Joao Manuel Silva");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.WordsMissing], decision.Reasons);
    }

    [Fact]
    public void Two_missing_middle_names_are_still_a_close_match()
    {
        var decision = _engine.Decide("Maria Santos", "Maria João Ferreira Santos");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.WordsMissing], decision.Reasons);
    }

    [Fact]
    public void A_first_name_alone_is_no_match()
    {
        Assert.Equal(MatchOutcome.NoMatch, _engine.Decide("Maria", "Maria João Ferreira Santos").Outcome);
    }

    [Fact]
    public void A_different_surname_is_no_match()
    {
        var decision = _engine.Decide("Joao Santos", "Joao Silva");

        Assert.Equal(MatchOutcome.NoMatch, decision.Outcome);
        Assert.Equal([ReasonCode.WordsDiffer], decision.Reasons);
    }

    [Fact]
    public void Initials_with_no_full_word_in_common_are_no_match()
    {
        var decision = _engine.Decide("J. M. S.", "Joao Manuel Silva");

        Assert.Equal(MatchOutcome.NoMatch, decision.Outcome);
        Assert.Equal(0, decision.Score);
        Assert.Equal([ReasonCode.NoWordInCommon], decision.Reasons);
    }

    [Fact]
    public void A_different_legal_form_is_at_best_a_close_match()
    {
        var decision = _engine.Decide("Padaria Central Lda", "Padaria Central, S.A.");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.SameNameAfterNormalisation, ReasonCode.LegalFormDiffers], decision.Reasons);
    }

    [Fact]
    public void A_legal_form_left_out_still_makes_a_match()
    {
        var decision = _engine.Decide("Padaria Central", "Padaria Central Lda");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.SameNameAfterNormalisation], decision.Reasons);
    }

    [Fact]
    public void Two_spellings_of_the_same_legal_form_are_a_match()
    {
        Assert.Equal(MatchOutcome.Match, _engine.Decide("Padaria Central Limitada", "PADARIA CENTRAL, LDA.").Outcome);
    }

    [Fact]
    public void A_different_legal_form_never_lifts_a_weak_name_to_a_close_match()
    {
        var decision = _engine.Decide("Padaria Norte Lda", "Padaria Central SA");

        Assert.Equal(MatchOutcome.NoMatch, decision.Outcome);
        Assert.Contains(ReasonCode.LegalFormDiffers, decision.Reasons);
    }

    [Theory]
    [InlineData("", "Joao Silva")]
    [InlineData("Joao Silva", "  ")]
    [InlineData("...", "Joao Silva")]
    public void An_empty_name_is_no_match(string provided, string onRecord)
    {
        var decision = _engine.Decide(provided, onRecord);

        Assert.Equal(MatchOutcome.NoMatch, decision.Outcome);
        Assert.Equal([ReasonCode.NameEmpty], decision.Reasons);
    }

    [Theory]
    [InlineData("Joao Silvva", "Joao Silva")]
    [InlineData("Maria Silva", "Mario Silva")]
    [InlineData("Marta Ferreira Silva", "Maria Ferreira Silva")]
    public void One_letter_apart_is_at_best_a_close_match(string provided, string onRecord)
    {
        var decision = _engine.Decide(provided, onRecord);

        Assert.True(decision.Score >= _engine.Thresholds.Match);
        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.SpellingDiffers], decision.Reasons);
    }

    [Fact]
    public void A_typo_still_finds_the_right_holder_of_a_joint_account()
    {
        var result = _engine.Decide("Maria Silvva", ["Mario Silva", "Maria Silva"]);

        Assert.Equal("Maria Silva", result.Holder);
        Assert.Equal(MatchOutcome.CloseMatch, result.Decision.Outcome);
    }

    [Fact]
    public void A_typo_in_a_company_name_is_at_best_a_close_match()
    {
        var decision = _engine.Decide("Padaria Centrall Lda", "Padaria Central Lda");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.SpellingDiffers], decision.Reasons);
    }

    [Fact]
    public void A_legal_form_on_one_side_is_enough_to_treat_the_name_as_a_company()
    {
        Assert.Equal(MatchOutcome.CloseMatch, _engine.Decide("Padaria Centrall", "Padaria Central Lda").Outcome);
    }

    [Fact]
    public void A_company_name_in_another_word_order_is_still_a_match()
    {
        Assert.Equal(MatchOutcome.Match, _engine.Decide("Central Padaria Lda", "Padaria Central Lda").Outcome);
    }

    [Fact]
    public void A_bank_that_wants_unknown_letters_confirmed_raises_the_match_threshold()
    {
        var strict = new DecisionEngine(new MatchThresholds(match: 1, closeMatch: 0.8));

        Assert.Equal(MatchOutcome.CloseMatch, strict.Decide("Jo?o Silva", "João Silva").Outcome);
        Assert.Equal(MatchOutcome.Match, strict.Decide("Silva Joao", "Joao Silva").Outcome);
    }

    [Fact]
    public void Any_holder_of_a_joint_account_can_be_named()
    {
        var result = _engine.Decide("Maria Costa", ["Joao Silva", "Maria Costa"]);

        Assert.Equal("Maria Costa", result.Holder);
        Assert.Equal(MatchOutcome.Match, result.Decision.Outcome);
    }

    [Fact]
    public void A_joint_account_answers_with_the_closest_holder()
    {
        var result = _engine.Decide("Maria Costa", ["Maria Santos", "Maria Fernanda Costa"]);

        Assert.Equal("Maria Fernanda Costa", result.Holder);
        Assert.Equal(MatchOutcome.CloseMatch, result.Decision.Outcome);
        Assert.Equal([ReasonCode.WordsMissing], result.Decision.Reasons);
    }

    [Fact]
    public void A_name_that_fits_no_holder_is_no_match()
    {
        var result = _engine.Decide("Pedro Alves", ["Joao Silva", "Maria Costa"]);

        Assert.Equal(MatchOutcome.NoMatch, result.Decision.Outcome);
    }

    [Fact]
    public void On_a_tie_the_first_holder_on_record_wins()
    {
        var result = _engine.Decide("Silva", ["Joao Silva", "Ana Silva"]);

        Assert.Equal("Joao Silva", result.Holder);
    }

    [Fact]
    public void An_account_needs_at_least_one_holder() =>
        Assert.Throws<ArgumentException>(() => _engine.Decide("Joao Silva", Array.Empty<string>()));

    [Theory]
    [InlineData(0.9, 0.9)]
    [InlineData(0.8, 0.9)]
    [InlineData(1.1, 0.8)]
    [InlineData(0.9, 0)]
    public void Thresholds_must_be_ordered_and_between_zero_and_one(double match, double closeMatch) =>
        Assert.ThrowsAny<ArgumentException>(() => new MatchThresholds(match, closeMatch));

    [Theory]
    [InlineData(MatchOutcome.Match, "MTCH")]
    [InlineData(MatchOutcome.CloseMatch, "CMTC")]
    [InlineData(MatchOutcome.NoMatch, "NMTC")]
    public void Outcomes_map_to_the_epc_codes(MatchOutcome outcome, string code) =>
        Assert.Equal(code, outcome.ToEpcCode());

    [Fact]
    public void A_letter_the_scheme_could_not_carry_still_makes_a_match()
    {
        var decision = _engine.Decide("Jo?o Silva", "João Silva");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.UnknownLetter], decision.Reasons);
    }

    [Fact]
    public void Several_unknown_letters_in_long_words_still_make_a_match()
    {
        var decision = _engine.Decide("Jo?o Concei??o", "João Conceição");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.UnknownLetter], decision.Reasons);
    }

    [Fact]
    public void An_unknown_letter_in_a_company_name_is_not_treated_as_a_typo()
    {
        var decision = _engine.Decide("Padaria S?o Jorge Lda", "Padaria São Jorge Lda");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.DoesNotContain(ReasonCode.SpellingDiffers, decision.Reasons);
    }

    [Fact]
    public void An_umlaut_typed_as_ue_is_a_match_and_says_why()
    {
        var decision = _engine.Decide("Juergen Mueller", "Jürgen Müller");

        Assert.Equal(MatchOutcome.Match, decision.Outcome);
        Assert.Equal([ReasonCode.LetterSpelledOut], decision.Reasons);
    }

    // both spellings are real family names, so it's not the same as a spelled-out umlaut
    [Fact]
    public void Dutch_y_for_ij_is_a_close_match()
    {
        var decision = _engine.Decide("Pieter van Dyk", "Pieter van Dijk");

        Assert.Equal(MatchOutcome.CloseMatch, decision.Outcome);
        Assert.Equal([ReasonCode.SpellingDiffers], decision.Reasons);
    }
}
