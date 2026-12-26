# Performance

A payee check happens while someone waits to confirm a payment, and the rulebook gives the bank seconds to answer. The matching shouldn't be a visible part of that. These numbers say how big it is.

## One request

A `POST /vop/v1/payee-verifications` through the whole ASP.NET Core pipeline, in process, with the accounts in memory. No network and no database, and the time includes building the request and reading the answer on the client side.

| Request | Mean | Allocated |
|---|---:|---:|
| Close match on a held account | 61.8 us (sd 1.0) | 28.4 KB |
| Account not held here | 35.9 us (sd 2.1) | 21.7 KB |

A real bank adds its own account lookup, which will be most of the time.

## One decision

From two raw names to an outcome with its reasons.

| Names | Mean | Allocated |
|---|---:|---:|
| Same name, one with an accent | 0.65 us (sd 0.02) | 2.8 KB |
| Middle name missing | 1.70 us (sd 0.07) | 6.1 KB |
| Someone else | 1.86 us (sd 0.16) | 5.8 KB |
| Joint account, two holders | 3.57 us (sd 0.24) | 11.7 KB |
| 35 short words on each side | 77 us (sd 10) | 166 KB |

Every word of one name is compared with every word of the other, so the time grows with the product of the two counts. The last row is about the worst that fits in the 140 characters the scheme allows for a name. The endpoint rejects anything longer.

## The steps

For "Dr. João M. Fernándes da Silva" against "Joao Manuel Fernandes da Silva":

| Step | Mean | Allocated |
|---|---:|---:|
| Normalise one name | 428 ns (sd 23) | 1,712 B |
| Strip titles and legal forms | 243 ns (sd 4) | 832 B |
| Match the words | 1,955 ns (sd 19) | 5,680 B |
| Jaro-Winkler, one pair of words | 28 ns (sd 0.3) | 0 |
| Damerau-Levenshtein, one pair of words | 516 ns (sd 13) | 912 B |

Matching the words is the largest step. These two names make 30 pairs of words, so Jaro-Winkler can be at most about 0.8 us of it, and I haven't profiled the rest. At under 2 us it isn't worth making the code harder to read.

## Running them

```bash
dotnet run -c Release --project benchmarks/PayeeMatch.Benchmarks -- --filter '*'
```

Measured on 2026-12-26, AMD Ryzen 7 7840HS, Windows 11, .NET 10.0.16, BenchmarkDotNet defaults.
