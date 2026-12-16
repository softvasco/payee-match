# Evaluation

`tests/PayeeMatch.Core.Tests/Evaluation/evaluation-set.csv` holds 53 synthetic pairs of names: what a payer typed and what the bank has on record, in Portuguese, Spanish, German, Dutch and French, plus a few transliterations and other alphabets' letters. Each pair has the answer I'd expect a bank to give. None of them are real people or companies.

The expected answers follow the decisions already in the code (a different word order is a match, a legal form left out is a match) and, where the code leaves it to the bank, take the cautious side: a typo in a person's name is a close match, so the payer gets to look.

## Results

Default thresholds (0.95 for a match, 0.8 for a close match), 2026-12-16, after the fixes for #59, #60 and #61:

53 cases, 48 as expected.

| Outcome | Expected | Answered | Correct | Precision | Recall |
|---|---:|---:|---:|---:|---:|
| Match | 25 | 30 | 25 | 0.83 | 1.00 |
| CloseMatch | 18 | 13 | 13 | 1.00 | 0.72 |
| NoMatch | 10 | 10 | 10 | 1.00 | 1.00 |

| Language | Category | Provided | On record | Expected | Answered |
|---|---|---|---|---|---|
| pt | typo | Joao Slva | João Silva | CloseMatch | Match |
| es | typo | Carmen Garcai Lopez | Carmen García López | CloseMatch | Match |
| de | typo | Anna Schmitt | Anna Schmidt | CloseMatch | Match |
| fr | typo | Elodie Martn | Élodie Martin | CloseMatch | Match |
| other | transliteration | Dmitri Ivanov | Dmitry Ivanov | CloseMatch | Match |

To regenerate this from the test:

```bash
PAYEEMATCH_EVALUATION_REPORT=report.md dotnet test --project tests/PayeeMatch.Core.Tests -- --filter-class "*EvaluationSetTests"
```

## What it says

- No name of someone else came back as a match. That is the one error a payer can't catch, because nothing is shown to them, and `No_name_of_someone_else_is_ever_a_match` fails the build if it ever happens.
- Typos in a person's name come back as a match: one wrong letter in a long enough name still scores over 0.95. The reason code `SpellingDiffers` is there either way. A bank that wants the payer to confirm those raises the match threshold, as `A_bank_that_wants_typos_confirmed_raises_the_match_threshold` shows; this set takes that view, so four of the five misses are this.
- The first run had three gaps in the normaliser and the scoring, all fixed now:
  - `Juergen Mueller` against `Jürgen Müller` was only a close match, because the umlaut was dropped instead of spelled out. The normaliser now keeps a spelled-out form of each word next to the plain one, and a word only pairs with it when the other side really had the umlaut, so `Michael` still doesn't pair with `Michał` ([#59](https://github.com/softvasco/payee-match/issues/59)).
  - `Pieter van Dyk` against `Pieter van Dijk` was no match. ij and y now pair as a variant scored 0.8, which makes it a close match: both are real family names, so I'd rather the payer looks ([#60](https://github.com/softvasco/payee-match/issues/60)).
  - `Maria Santos` against `Maria João Ferreira Santos` was no match: every missing word added to the divisor, so two middle names pushed the score under 0.8. Missing words now cost the same whether one or several are missing, which makes it a close match. A first name alone is still no match ([#61](https://github.com/softvasco/payee-match/issues/61)).
- `Dmitri` against `Dmitry` is a match for the same reason as the typos.

53 cases is small. The point is a fixed set to compare changes against, not a score to quote. A pair goes in when a real kind of name turns up that isn't covered yet, and the expected answer doesn't change to make a test pass.
