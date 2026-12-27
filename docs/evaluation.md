# Evaluation

`tests/PayeeMatch.Core.Tests/Evaluation/evaluation-set.csv` holds 55 synthetic pairs of names: what a payer typed and what the bank has on record, in Portuguese, Spanish, German, Dutch and French, plus a few transliterations and other alphabets' letters. Each pair has the answer I'd expect a bank to give. None of them are real people or companies.

The expected answers follow the decisions already in the code (a different word order is a match, a legal form left out is a match) and, where the code leaves it to the bank, take the cautious side: a typo in a person's name is a close match, so the payer gets to look.

## Results

Default thresholds (0.95 for a match, 0.8 for a close match), 2026-12-27:

55 cases, 55 as expected.

| Outcome | Expected | Answered | Correct | Precision | Recall |
|---|---:|---:|---:|---:|---:|
| Match | 25 | 25 | 25 | 1.00 | 1.00 |
| CloseMatch | 20 | 20 | 20 | 1.00 | 1.00 |
| NoMatch | 10 | 10 | 10 | 1.00 | 1.00 |

A full score mostly says the rules and the set were written by the same person. Each fix below came from a pair that failed, so the set can't also tell how the rules do on names it hasn't seen.

To regenerate this from the test:

```bash
PAYEEMATCH_EVALUATION_REPORT=report.md dotnet test --project tests/PayeeMatch.Core.Tests -- --filter-class "*EvaluationSetTests"
```

## What it says

- No name of someone else came back as a match. That is the one error a payer can't catch, because nothing is shown to them, and `No_name_of_someone_else_is_ever_a_match` fails the build if it ever happens.
- A word spelled differently is a close match at best. Until 2026-12-27 a typo in a person's name could still be a match, because one wrong letter in a long enough name scores over 0.95. That was five misses out of 53, and it also let "Maria Silva" through for an account held by "Mário Silva". Both that pair and a longer one are in the set now ([ADR 0004](adr/0004-a-spelling-difference-is-never-a-match.md)).
- The first run had three gaps in the normaliser and the scoring, all fixed now:
  - `Juergen Mueller` against `Jürgen Müller` was only a close match, because the umlaut was dropped instead of spelled out. The normaliser now keeps a spelled-out form of each word next to the plain one, and a word only pairs with it when the other side really had the umlaut, so `Michael` still doesn't pair with `Michał` ([#59](https://github.com/softvasco/payee-match/issues/59)).
  - `Pieter van Dyk` against `Pieter van Dijk` was no match. ij and y now pair as a variant scored 0.8, which makes it a close match: both are real family names, so I'd rather the payer looks ([#60](https://github.com/softvasco/payee-match/issues/60)).
  - `Maria Santos` against `Maria João Ferreira Santos` was no match: every missing word added to the divisor, so two middle names pushed the score under 0.8. Missing words now cost the same whether one or several are missing, which makes it a close match. A first name alone is still no match ([#61](https://github.com/softvasco/payee-match/issues/61)).

55 cases is small. The point is a fixed set to compare changes against, not a score to quote. A pair goes in when a real kind of name turns up that isn't covered yet, and the expected answer doesn't change to make a test pass.
