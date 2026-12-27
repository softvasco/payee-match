# How a decision is made

What happens between the name a payer typed and the MTCH, CMTC or NMTC that goes back, and what a bank can change. The steps are in `DecisionEngine` and `TokenMatcher`; the reasons behind the approach are in [ADR 1](adr/0001-explainable-rule-based-scoring.md).

## The steps

1. **Normalise both names.** Lower case, no accents, no punctuation. "João" becomes `joao`, and `jürgen` also remembers `juergen`.
2. **Take off titles and legal forms.** Dr, Eng and Sra go. Lda, SA, GmbH and the like are put aside, to be compared at the end.
3. **Pair the words**, best pairs first, in any order. The table below has what each pair is worth.
4. **Average.** The sum of the pairs over the number of pairs, plus 1 for each word that contradicts one on the other side, plus 0.3 if one side has words left over.
5. **Compare with the thresholds.** 0.95 or more is a match, 0.8 or more is a close match.
6. **Apply the caps.** A spelling difference or two different legal forms make it a close match at best.

| Pair | Worth | Example |
|---|---:|---|
| Same word | 1 | silva, silva |
| Umlaut spelled out | 1 | mueller, müller |
| Unknown letter | 1 less 0.05 for each `?`, or more in a long word | jo?o, joao |
| Similar spelling | its Jaro-Winkler score, from 0.85 up | silvva, silva |
| ij and y | 0.8 | dijk, dyk |
| Initial | 0.8 | j, joao |

So "Joao Silva" against "Joao Manuel Silva" is two pairs worth 1 and one word left over: 2 / (2 + 0.3) = 0.870, a close match. "Joao Santos" against "Joao Silva" is one pair and one contradiction: 1 / (1 + 1) = 0.5, no match.

A name made only of initials scores 0 without going through any of this. A joint account runs the steps once per holder and keeps the highest score.

## Tricky cases

Default thresholds. A test reads this table and runs every row, so it can't drift from the code.

| Payer typed | On record | Score | Outcome | Reasons | Why |
|---|---|---:|---|---|---|
| DR. JOÃO SILVA | Joao Silva | 1.000 | MTCH | SameNameAfterNormalisation | Accents, case and titles go before anything is compared. |
| Silva Joao | Joao Silva | 1.000 | MTCH | WordOrderDiffers | Word order never costs anything. |
| Juergen Mueller | Jürgen Müller | 1.000 | MTCH | LetterSpelledOut | ue for ü is how people type it without the key. |
| Jo?o Silva | João Silva | 0.975 | MTCH | UnknownLetter | The payer's bank dropped a letter, the payer didn't. |
| Padaria Central | Padaria Central Lda | 1.000 | MTCH | SameNameAfterNormalisation | Payers leave the legal form out. |
| J. Pedro Costa Silva | Joao Pedro Costa Silva | 0.950 | MTCH | InitialUsed | One initial among four words lands exactly on the match threshold. |
| J. M. Silva | Joao Manuel Silva | 0.867 | CMTC | InitialUsed | Likely, but the payer should look. |
| Maria Santos | Maria João Ferreira Santos | 0.870 | CMTC | WordsMissing | Any number of missing middle names costs the same as one. |
| Joao e Maria Silva | Joao Silva | 0.870 | CMTC | WordsMissing | A couple typed on one line. The extra name counts as one missing word. |
| Joao Silvva | Joao Silva | 0.983 | CMTC | SpellingDiffers | A typo. |
| Maria Silva | Mario Silva | 0.960 | CMTC | SpellingDiffers | Two people, and it scores like a typo. That is why a spelling difference is never a match. |
| Pieter van Dyk | Pieter van Dijk | 0.933 | CMTC | SpellingDiffers | Both are real family names. |
| Padaria Central SA | Padaria Central Lda | 0.800 | CMTC | SameNameAfterNormalisation, LegalFormDiffers | Same name, probably two companies. |
| Silva Construções SA | Silva Consultores SA | 0.962 | CMTC | SpellingDiffers | I'd rather have NMTC here. Construções and Consultores share enough of their start to pair as a typo. |
| Maria | Maria Santos | 0.769 | NMTC | WordsMissing | A first name alone says too little. |
| J. M. S. | Joao Manuel Silva | 0.000 | NMTC | NoWordInCommon | Initials alone never match. |
| Joana Silva | João Silva | 0.500 | NMTC | WordsDiffer | Too many letters apart to be a typo, so it counts as another name. |
| Joao Santos | Joao Silva | 0.500 | NMTC | WordsDiffer | Another surname. |
| Pieter de Jong | Pieter de Vries | 0.667 | NMTC | WordsDiffer | "de" counts as a word in common, which is why this is higher than the one above. |

## Tuning the thresholds

```json
"Matching": {
  "MatchThreshold": 0.95,
  "CloseMatchThreshold": 0.8
}
```

Both have to be above 0 and at most 1, with the match threshold the higher of the two. Anything else stops the API from starting.

The two mistakes aren't equal. A match shows the payer nothing, so a wrong one sends the money. A wrong close match shows the holder's name to someone who may have no business knowing it. A wrong no match only annoys a payer who was right.

**The match threshold** decides how much can be missing before the payer has to look. Typos aren't part of it, they are always a close match.

- At 1, only names that are the same after normalising are a match, in any order. An unknown letter becomes a close match, which punishes the payer for what their bank did.
- At 0.95, the default, one or two `?` still match, and so does one initial in a name of four words or more.
- At 0.9, "M. Santos" matches "Maria Santos", and so would every other M. Santos. I wouldn't go there.

**The close match threshold** decides who gets to see the holder's name.

- At 0.9, a missing middle name is no match: "Carmen García" is refused for "Carmen García López", and many Spanish and Portuguese payers type exactly that.
- At 0.8, the default, first and last name are enough.
- At 0.75, one name of two is enough. Anyone who types "Maria" gets the full name of any Maria whose IBAN they have. Stay above 0.77.

Here is the [evaluation set](evaluation.md) with other thresholds. The same test runs these rows.

| Match | Close match | As expected of 55 | What changes |
|---:|---:|---:|---|
| 0.95 | 0.8 | 55 | |
| 1 | 0.8 | 55 | nothing in the set has a `?` |
| 0.9 | 0.8 | 53 | two names with an initial become a match |
| 0.95 | 0.9 | 52 | three names with a missing word become no match |
| 0.95 | 0.75 | 55 | the set has no first name on its own |

Before changing them, run your own pairs: put them in `evaluation-set.csv` with the answers you want and see which rows move. Real refusals and complaints make better pairs than anything I can invent.
