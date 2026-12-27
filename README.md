# PayeeMatch

[![ci](https://github.com/softvasco/payee-match/actions/workflows/ci.yml/badge.svg)](https://github.com/softvasco/payee-match/actions/workflows/ci.yml)
[![license](https://img.shields.io/github/license/softvasco/payee-match)](LICENSE)

Verification of Payee name matching for .NET, following the EPC VOP scheme. You give it the name the payer typed and the account holder names behind an IBAN. It answers match, close match or no match, and tells you why.

Work in progress. The matching core, the EPC endpoint with its validation errors, an evaluation set, benchmarks and [a guide to how it decides](docs/decisions.md) are in. The NuGet package is next.

## Why

Since 9 October 2025 the EU Instant Payments Regulation requires every payment provider to check the payee name against the IBAN before a credit transfer. The EPC scheme defines the API between banks, but for the matching itself it only gives guidelines. Every bank ended up building or buying its own matcher, and I couldn't find an open one.

The interesting part is the name matching. "Joao M. Silva" and "João Manuel da Silva" should be a close match. "Silva Lda" against "Silva, Unipessoal Lda" probably too. "Silva Construções SA" against "Silva Consultores SA" should not, though today it still is one. And a bank has to be able to explain each of those answers to an auditor.

## How a check flows

```mermaid
sequenceDiagram
    participant Payer
    participant Requesting as Payer's bank
    participant Responding as Payee's bank (PayeeMatch)
    participant Directory as Account directory

    Payer->>Requesting: IBAN + payee name
    Requesting->>Responding: POST /vop/v1/payee-verifications
    Responding->>Directory: holders for IBAN
    Directory-->>Responding: account holder names
    Responding->>Responding: normalise, score, decide
    Responding-->>Requesting: MTCH | CMTC + matchedName | NMTC | NOAP
    Requesting-->>Payer: show result before the payment is authorised
```

## Outcomes

| Code | Meaning | Returned name |
|---|---|---|
| MTCH | Match | no |
| CMTC | Close match | yes, the holder's name, so the payer can check |
| NMTC | No match | no |
| NOAP | Check not possible | no |

## What works so far

The core library normalises names (accents, case, punctuation, titles and legal forms), scores strings with Jaro-Winkler and Damerau-Levenshtein, and compares names word by word. The token matcher pairs words in any order, lets an initial stand for a word, and charges less for a middle name only one side has than for a word that contradicts the other side:

| Payer typed | Account holder | Token score |
|---|---|---|
| J. M. Silva | Joao Manuel Silva | 0.867 |
| Joao Silva | Joao Manuel Silva | 0.870 |
| Maria Silva | Joao Silva | 0.500 |
| J. M. S. | Joao Manuel Silva | 0 (initials alone never match) |

`DecisionEngine` turns that into an outcome. A score of 0.95 or more is MTCH, 0.80 or more is CMTC, anything lower is NMTC, and each decision lists the reason codes that applied:

| Payer typed | Account holder | Outcome | Reasons |
|---|---|---|---|
| DR. JOÃO SILVA | Joao Silva | MTCH | SameNameAfterNormalisation |
| Silva Joao | Joao Silva | MTCH | WordOrderDiffers |
| J. M. Silva | Joao Manuel Silva | CMTC | InitialUsed |
| Joao Silva | Joao Manuel Silva | CMTC | WordsMissing |
| Joao Santos | Joao Silva | NMTC | WordsDiffer |
| J. M. S. | Joao Manuel Silva | NMTC | NoWordInCommon |

Some PSPs send `?` for any letter outside the SEPA character set, so "João" arrives as "Jo?o". A `?` inside a word stands for one letter of the other name instead of splitting the word, and the decision says so ([ADR 0003](docs/adr/0003-question-mark-as-an-unknown-letter.md)):

| Payer typed | Account holder | Outcome | Reasons |
|---|---|---|---|
| Jo?o Silva | João Silva | MTCH | UnknownLetter |

The thresholds are the bank's call, not mine. A bank that wants every unknown letter confirmed by the payer sets the match threshold to 1, and "Jo?o Silva" becomes CMTC:

```csharp
var engine = new DecisionEngine(new MatchThresholds(match: 1, closeMatch: 0.8));
var decision = engine.Decide("Jo?o Silva", "João Silva");
// CloseMatch, [UnknownLetter], decision.Outcome.ToEpcCode() == "CMTC"
```

The API reads them from `Matching:MatchThreshold` and `Matching:CloseMatchThreshold`, and won't start with a pair that makes no sense. [docs/decisions.md](docs/decisions.md) goes through how a score is built, what moving each threshold does, and the tricky names.

A legal form left out still matches, since payers often drop it. Two different ones are another matter: "Acme Lda" and "Acme SA" are usually two companies, so the best they get is CMTC with `LegalFormDiffers`. A word spelled differently is never MTCH either, whatever the score: "Maria Silva" and "Mario Silva" are one letter apart and two people, so the payer should see the name ([ADR 0004](docs/adr/0004-a-spelling-difference-is-never-a-match.md)).

A joint account has more than one holder, and the payer usually types just one of them. The engine checks the name against each holder and answers with the closest, along with that holder's name, which is what a CMTC response shows the payer. On a tie the first holder on record wins:

```csharp
var result = engine.Decide("Maria Costa", ["Maria Santos", "Maria Fernanda Costa"]);
// result.Holder == "Maria Fernanda Costa", CloseMatch, [WordsMissing]
```

A company can be identified by its LEI instead of its name. `Lei` checks the ISO 17442 check digits (MOD 97-10, the same sum as an IBAN), and `IdentificationCheck` compares the code sent with the one on record for the account. A code is the holder's or it isn't, so there is no CMTC here: the same LEI is MTCH, another one is NMTC, and an account with no LEI on record is NOAP:

```csharp
var decision = IdentificationCheck.Decide(Lei.Parse("5493001KJTIIGC8Y1R12"), onRecord: null);
// NotApplicable, [IdentifierNotOnRecord], decision.Outcome.ToEpcCode() == "NOAP"
```

The names and LEI on record come from `IAccountDirectory`, the one port a bank has to plug its own systems into. It looks an IBAN up in electronic form (no spaces, upper case), returns the holders in the order on record, since that order breaks ties, and returns null for an IBAN the bank doesn't hold, which the endpoint will answer with NOAP. `InMemoryAccountDirectory` is for tests and demos. `PayeeMatch.PostgreSql` reads two tables, `accounts` and `account_holders`, whose DDL is in `PostgreSqlAccountDirectory.Schema`; an account row with no holders reads as no account, because there is no name to check against. Both run the same contract tests, the PostgreSQL one against a real server through Testcontainers.

`PayeeMatch.Api` answers the responding side of the EPC call, `POST /vop/v1/payee-verifications`, with the request and response bodies of the EPC VOP API specification (EPC103-24 v1.1.1):

```http
POST /vop/v1/payee-verifications
X-Request-ID: 123e4567-e89b-12d3-a456-426614174000
X-Request-Timestamp: 2026-11-19T20:15:30.1Z

{ "party": { "name": "Maria Costa" },
  "partyAccount": { "iban": "NL91ABNA0417164300" },
  "partyAgent": { "financialInstitutionId": { "bicfi": "ABNANL2AXXX" } },
  "requestingAgent": { "financialInstitutionId": { "bicfi": "EFGHPTPLXXX" } } }

200 OK
X-Request-ID: 123e4567-e89b-12d3-a456-426614174000
X-Response-Timestamp: 2026-11-19T20:15:30.412Z

{ "partyNameMatch": "CMTC", "matchedName": "Maria Fernanda Costa" }
```

A name gets `partyNameMatch`, an LEI gets `partyIdMatch`, and `matchedName` only comes back on a close match, so a payer can't learn the holder's name by sending a wrong one. The request id goes back as sent. The spec wants timestamps with no trailing zeros in the milliseconds (`.46Z`, not `.460Z`), which is what the `FFF` format specifier does. A malformed request gets a 400 with a ProblemDetails body that names the field: a missing or non-UUID request id, an IBAN or BIC that fails its format or check digits, a name and an LEI together, or an organisation id other than an LEI. An IBAN that is well formed but not held here is still a 200 with NOAP. The spec's own error codes aren't mapped yet.

### How well it matches

A synthetic set of 55 name pairs in five languages checks the decisions end to end, and all 55 get the answer I'd expect. I wrote both the rules and the set, so read that as a regression check and not as a hit rate on real payments. [docs/evaluation.md](docs/evaluation.md) has the numbers and what the set changed along the way.

### How fast it is

A decision takes 1 to 4 us for ordinary names and about 80 us for the longest ones the scheme allows. A whole request takes about 60 us in process, before any network or account lookup. [docs/performance.md](docs/performance.md) has the tables.

### Telemetry

Every answered check gets a `payee_match.match` span with the check (`name` or `code`), the request id, the outcome, and for a held account the score and reason codes. That is enough to explain an answer to a payer who complains, and it never holds the name or the IBAN ([ADR-0002](docs/adr/0002-no-names-in-logs.md)); a test reads every tag of the trace to keep it that way. The `PayeeMatch` meter counts `payee_match.verifications` by check and outcome and times the matching in `payee_match.match.duration`, next to the ASP.NET Core request metrics. Set `OTEL_EXPORTER_OTLP_ENDPOINT` and traces, metrics and logs go out over OTLP; without it nothing is exported.

The EPC rulebook gives a responder seconds; I hold it to a p99 under 50 ms. `LatencyBudgetTests` sends 2000 mixed requests (exact, close and wrong names, joint accounts, LEIs, unknown accounts) after a warm-up and reads `http.server.request.duration`, the same histogram a dashboard would draw the p99 from. On my machine it is about 0.2 ms at p50 and 0.3 ms at p99 in process, so the budget is mostly there for the network and the account lookup a real bank adds. The test runs alone, since other tests sharing the CPU would only measure themselves.

## Plan

- Name normaliser: diacritics, case, punctuation, titles and legal forms per country.
- Similarity: Jaro-Winkler and Damerau-Levenshtein, plus token rules for word order, initials and missing middle names.
- Decision engine with configurable thresholds and a reason code on every outcome.
- Different rules for people and companies, joint accounts, and LEI checks for the identification code flow.
- ASP.NET Core responder for the EPC endpoint, with validation and ProblemDetails errors, traces, metrics and a p99 latency check (in).
- A public synthetic evaluation set with precision and recall, and benchmarks (in).

## Build

```bash
dotnet build
dotnet test
```

Needs the .NET 10 SDK, and Docker for the PostgreSQL tests.

## License

MIT
