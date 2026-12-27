# 4. A spelling difference is never a match

Date: 2026-12-27

## Status

Accepted

## Context

The score is an average over the words, and Jaro-Winkler is kind to words that start the same way. So one letter costs very little: "Maria Silva" against "Mario Silva" scored 0.960 and came back as MTCH with the default thresholds, and "Marta Ferreira Silva" against "Maria Ferreira Silva" scored 0.969. Those are two people. On a match the payer sees nothing and the money goes, so it's the one mistake nobody catches.

Companies already had a rule for this: a typo in a name with a legal form was capped at a close match.

Options:

1. Raise the default match threshold. 0.97 catches both names above, but the longer the name the less one letter weighs, so a five-word name still gets through. It also turns "Jo?o Silva" (0.975) into a close match, against ADR 3.
2. A list of given names, so "Maria" and "Mario" count as different words. More accurate, but the list is never complete, and a rare name would quietly get the old behaviour.
3. Use the company rule for everyone: a word paired by similarity can't be part of a match.

## Decision

Option 3. If the reasons include `SpellingDiffers`, the best outcome is a close match. The payer then sees the name on record and decides, which is what CMTC is for.

The score is left alone. The company rule used to lower it to the close match threshold, but with two holders one letter apart that made a tie, and the first on record won even when the other was closer.

## Consequences

- A payer with a real typo gets a question where they used to get a match. Five of the 53 pairs in the evaluation set changed, all from match to the close match the set expected.
- The match threshold no longer decides anything about typos. It still does for unknown letters and for an initial or a missing word in a long name.
- A bank can't switch this off with the thresholds. I'd want to see a good reason before adding a setting for it.
- "Maria" against "Mario" is still a close match, so the payer learns the holder's name. A list of given names would make it no match; it can come later without changing this rule.
