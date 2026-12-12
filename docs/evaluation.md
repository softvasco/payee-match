# Evaluation

`tests/PayeeMatch.Core.Tests/Evaluation/evaluation-set.csv` holds 53 synthetic pairs of names: what a payer typed and what the bank has on record, in Portuguese, Spanish, German, Dutch and French, plus a few transliterations and other alphabets' letters. Each pair has the answer I'd expect a bank to give. None of them are real people or companies.

The expected answers follow the decisions already in the code (a different word order is a match, a legal form left out is a match) and, where the code leaves it to the bank, take the cautious side: a typo in a person's name is a close match, so the payer gets to look.

## Results

Default thresholds (0.95 for a match, 0.8 for a close match), 2026-12-12:

53 cases, 45 as expected.

| Outcome | Expected | Answered | Correct | Precision | Recall |
|---|---:|---:|---:|---:|---:|
| Match | 25 | 29 | 24 | 0.83 | 0.96 |
| CloseMatch | 18 | 12 | 11 | 0.92 | 0.61 |
| NoMatch | 10 | 12 | 10 | 0.83 | 1.00 |

| Language | Category | Provided | On record | Expected | Answered |
|---|---|---|---|---|---|
| pt | middle-names-missing | Maria Santos | Maria João Ferreira Santos | CloseMatch | NoMatch |
| pt | typo | Joao Slva | João Silva | CloseMatch | Match |
| es | typo | Carmen Garcai Lopez | Carmen García López | CloseMatch | Match |
| de | umlaut-spelled-out | Juergen Mueller | Jürgen Müller | Match | CloseMatch |
| de | typo | Anna Schmitt | Anna Schmidt | CloseMatch | Match |
| nl | ij-y | Pieter van Dyk | Pieter van Dijk | CloseMatch | NoMatch |
| fr | typo | Elodie Martn | Élodie Martin | CloseMatch | Match |
| other | transliteration | Dmitri Ivanov | Dmitry Ivanov | CloseMatch | Match |

To regenerate this from the test:

```bash
PAYEEMATCH_EVALUATION_REPORT=report.md dotnet test --project tests/PayeeMatch.Core.Tests -- --filter-class "*EvaluationSetTests"
```

## What it says

- No name of someone else came back as a match. That is the one error a payer can't catch, because nothing is shown to them, and `No_name_of_someone_else_is_ever_a_match` fails the build if it ever happens.
- Typos in a person's name come back as a match: one wrong letter in a long enough name still scores over 0.95. The reason code `SpellingDiffers` is there either way. A bank that wants the payer to confirm those raises the match threshold, as `A_bank_that_wants_typos_confirmed_raises_the_match_threshold` shows; this set takes that view, so four of the eight misses are this.
- Three misses are gaps in the normaliser and the scoring, each with an issue:
  - `Juergen Mueller` against `Jürgen Müller` is only a close match, because the umlaut is dropped instead of spelled out ([#59](https://github.com/softvasco/payee-match/issues/59)).
  - `Pieter van Dyk` against `Pieter van Dijk` is no match ([#60](https://github.com/softvasco/payee-match/issues/60)).
  - Two missing middle names give no match ([#61](https://github.com/softvasco/payee-match/issues/61)).
- `Dmitri` against `Dmitry` is a match for the same reason as the typos.

53 cases is small. The point is a fixed set to compare changes against, not a score to quote. A pair goes in when a real kind of name turns up that isn't covered yet, and the expected answer doesn't change to make a test pass.
