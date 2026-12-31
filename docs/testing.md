# Testing

How the QA Core is tested, what the tests show today, and what is planned. Commands are in
[CLAUDE.md](../CLAUDE.md#build-and-test). All test data is synthetic.

## What exists today

| Tests | Show | Do not show |
| --- | --- | --- |
| `Diagnostics.Geometry.Tests` | The existing geometry and diagnostic logic works | Anything about Civil 3D, which only live checks can |
| `QA.Core.Tests/Models` | The models keep values exactly, reject malformed input, keep drawing defects, and refuse misleading results | That anything produces correct results |
| `QA.Core.Tests/ReferenceCases` | The expected results are complete and written without mistakes | That production gives these results |
| `QA.Core.Tests/Reference` | A slow, exhaustive implementation gives these results, and agrees with a second method on every small layout | Anything about production |
| `QA.Core.Tests/Arithmetic` | The **production** arithmetic gives these results for comparisons that are supplied to it | That production finds the right comparisons |
| `QA.Core.Tests/Discovery` | **Production** finds the comparisons on a line and evaluates them: nothing false, nothing lost in any stretch | **That it can judge a line. It cannot yet**, so nothing here means "pass" |

No test is skipped. `HandCaseDiscoveryTests` took the place of the one that was, until production could find comparisons.

Many reference tests run once per case, so the number of tests is much larger than the number of rules they check.

## Reference cases

[The document](milestone-1-reference-cases.md) explains the cases. The four files
`ReferenceCases/Cases*.cs` hold the same cases as data. If one changes, change the other. A test checks only that both have the same case numbers.

**Expected results are worked out by hand and written down.** No code calculates them. The data tests check what was
written:

- Totals, differences and limits match the labels that the case names. This catches typing errors. It does not look for
  comparisons that the case forgot, except for labels with the same extent.
- Every label is compared, unresolved, or listed as unchecked.
- The result models accept each expected result, and derive the same confidence and the same "agrees without reservation".
- Expected results of [step 6B](milestone-1-consistency-design.md) come with a proof, checked by plain addition: positions for
  which every label is right, or two sets of labels that do not fit. Every case that passes must have one.
- Exactly five cases (59a to 59d and 63b) would pass wrongly in the current result model. The test must be changed when
  step 6B closes that gap.

**Adding a case:** work out the result on paper first. Name every label, both totals, the limit and the reason. Add it to
the document, then to the data. Never copy an expected result from the output of an engine.

**Comparisons marked `OrEquivalent`** can be replaced by others that say the same. A test of an engine must check that the
information is the same in that stretch, not that the routes are identical.

## Exhaustive reference implementation

`Reference/` holds a second, slow and simple implementation of the written rules. It lists **every** allowed comparison on a
small line, instead of choosing some. It is the standard for production, never ships, and may share only the input models with
it. Both the [arithmetic](#production-arithmetic) and the [comparison finder](#comparison-finder) are compared with it.

| File | Contents |
| --- | --- |
| `ReferenceEngine.cs` | Every route by plain recursion, every pair of routes, the rules, and exact arithmetic |
| `ReferenceEngine.Coverage.cs` | Coverage, reasons for what was not checked, suggested review locations |
| `RowSpan.cs` | Counts independent comparisons, in whole numbers |
| `ReportChecker.cs` | Checks a short list of comparisons against the complete one, in every stretch, and once more for the established ones alone |
| `HandCaseCheck.cs` | Compares the result with a hand-worked case |
| `SecondMethod.cs` | Finds the number of comparisons and their rank without listing any route |

**Every comparison gets one of four answers**

| Answer | Meaning |
| --- | --- |
| Evaluated | Compared, with exact totals, limit and severity |
| Unresolved | Needs a choice between different values |
| Already known | Needs such a choice too, but the result follows from evaluated comparisons in the same stretch |
| Ineligible | Mixed, with an assumed extent |

Relationships that need subtraction are *unsupported*. They are counted through closed loops and reported for the whole line.

**Why counting is enough.** A comparison is a row with +1 for each label on the left and −1 for each on the right. Its
difference is that row times the displayed values. If one row is a combination of others, so is its difference, whatever the
values are. If a short list contains only rows of the complete list and has the same rank, nothing is lost. The count uses
whole numbers of any size, so there is no rounding and no tolerance. Labels with the same extent are linked by their own
rows, so it does not matter which one stands for them.

Rank says nothing about severity, confidence, coverage or usefulness. See
[the design](milestone-1-proposal.md#what-rank-does-and-does-not-show).

### How it was checked

| Evidence | Lines | Shows |
| --- | --- | --- |
| Hand-worked cases | 101 | All agree: comparisons, totals, limits, severity, confidence, unresolved, unchecked, coverage, suggested review |
| Five points, every layout | 59,049 (590,490 stretches) | The second method finds the same number of comparisons, and the same rank in every stretch |
| Four points, every layout, with equal and with contradicting sides | 2 × 4,096 (24,576 stretches each) | The same |
| Random, fixed seeds | 5,000 | The same, with the situations below |
| Values on every five-point layout | 5 × 59,049 | Exact labels agree. Rounded ones never exceed the limit. Differences equal the errors put in |
| Changes that must not matter | 9 kinds, on 5,101 lines each | Order, direction, side names, position, unused points, repeated records, other groups |
| Deliberate mistakes | 16 in rules, 7 in reporting | Each caught by the case chosen for it beforehand. 9 of the 16 are about choosing comparisons, and the second method catches those too |

**Restrictions of the generated lines**

- *Five points:* 10 possible extents, each with no label, one on A or one on B: 3¹⁰. *Four points:* 6 extents, each with
  none, A, B or both: 4⁶. All extents are established and all sides known.
- They cover every **layout** under these restrictions. They do **not** cover every combination of values.
- *Random:* 6 to 8 points and 4 to 14 labels, in one unit. This is a sample.
- The layout is generated first. Values come from true positions and errors, from a separate series of random numbers.

**Situations in the random lines.** A test requires at least 100 lines of each:

| Situation | Lines | Situation | Lines |
| --- | --- | --- | --- |
| Several labels on one side and extent | 3,267 | Mixed comparison | 1,716 |
| Contradiction on one side | 873 | Mixed, but not allowed | 1,574 |
| Contradiction between sides | 1,075 | Unresolved | 933 |
| Different precision in one comparison | 3,448 | Exactly at the limit | 453 |
| Unknown side | 2,245 | Same value on different extents | 788 |
| Assumed extent | 2,576 | Needs subtraction | 155 |

### What the work found

- **A mistake in the reference implementation.** Cases 10, 15 and 54 came out as partial coverage. It called every comparison
  with a disputed value unresolved, even if its result was already known. The hand-worked results were right and did not change.
- **The first design fails on 192 of the 59,049 layouts**, 2 of them with labels on side A only. Every one reduces to the six
  extents of case 41: 0–2, 0–3, 1–2, 1–3, 2–4 and 3–4. So case 41 is the only kind of counterexample with five points under
  these restrictions, and there is none with four.
- **Three points the design left open:** several assumed labels on one side and extent, a group with a contradiction and an
  even larger difference, and coverage of a line with two units. The answers are now approved.

### What it does not show

- **Tests are evidence, not proof.** Longer lines are only sampled.
- **Whether all labels can be right at once** (step 6B) is not checked. Cases 59a to 59d and 63b pass everything here. The
  property is called `PassesLocalChecks` for that reason.
- **The second method** shares the written rules and `RowSpan` with the first. It cannot find a rule that both
  misunderstand. Only the hand-worked cases can. It does not look at arithmetic or severity.
- The hand-worked cases and the reference implementation were written by the same author. An independent review of the
  cases is therefore still valuable.
- Two units on one line are covered only by cases 25 and 67.
- Grouping into issues and identities belong to step 6 and are not covered.

### When a generated line fails

The test prints the seed or layout number, the original line, and the smallest version that still fails, in the notation of the
reference cases. Then:

1. Work out the smallest line **by hand**.
2. Decide what is wrong: the design, the implementation, or an expected result.
3. Add the line as a reference case, or to `AdversarialLineTests` if only the finder was wrong. See it fail, and only then fix
   it. **Never change an expected result to match an implementation.**

## Production arithmetic

`ComparisonArithmetic` is the first production code that calculates. In every test, the comparison is **supplied**: by a
hand-worked case, or by the reference implementation. The two share no code for totals, limits, outcomes or severity.

| Evidence | Amount | Shows |
| --- | --- | --- |
| Hand-worked cases | 101 | Every listed comparison: difference, sign, limit, outcome, severity, confidence, deciding pair, disputed labels |
| Every comparison on the generated lines above, plus the random ones with two units | 1,775,544 evaluated, 30,663 unresolved, 13,681 refused | The same answer as the reference implementation. Reversing the routes changes only the sign |
| Labels with the same extent on those lines | 29,356 groups | The severity of the most serious pair |
| Every group of 2, 3 or 4 out of 18 labels, in every order | 111,132 groups | Exactly the result of comparing every pair, by a third calculation in whole numbers |
| Random groups of 5 to 29 labels | 2,000, each in two orders | The same |
| Limits | 9 precisions, both directions | The outcome changes exactly one last place below, at and above the limit |
| Extremes | 5,000 lots of 999,999,999.99999999 on each side | A difference of 0.00000001 is found |
| Deliberate mistakes in the production source | 38, one at a time | Each is caught |

**One difference in wording, none in results.** If a comparison needs a choice between values, the arithmetic says *unresolved*.
The reference implementation sometimes says *already known*, because other comparisons on the line give the answer. One
comparison alone cannot show that. The comparison finder can, and leaves such comparisons out.

**What it cannot solve.** In cases 51, 59a to 59d, 63a and 63b, *no* allowed comparison is High, although the labels cannot all be
right without help from midpoints. In cases 56, 62 and 64a one is, but it is not among those listed. Tests show both. Only
step 6B resolves them.

| Labels on one extent | Pairs | Time |
| --- | --- | --- |
| 10,000 | 49,995,000, not compared one by one | Under 0.1 s |
| 100,000 | 4,999,950,000, not compared one by one | 0.6 s |

## Comparison finder

Here nothing is supplied: `ComparisonFinder` gets a line, chooses the comparisons and has them evaluated. The complete list of the
reference implementation is the standard. For **every stretch** of every line:

| Check | How |
| --- | --- |
| Nothing false | Every listed comparison is in the complete list, with the same numbers and severity |
| Nothing lost | The listed comparisons have the same rank as the complete list. Also for side A alone, side B alone, and established labels alone |
| No hidden difference | If any allowed comparison differs, a listed one *in the same stretch* differs |
| Nothing unresolved left out | The rank is also the same with the unresolved ones included |
| The rest is named | Labels not compared, and the reasons, are the same as those of the reference |

| Evidence | Lines | Stretches | Listed, of all allowed |
| --- | --- | --- | --- |
| Five points, every layout, with each of 5 sets of values | 5 × 59,049 | 5 × 590,490 | 166,556 of 333,072, each time |
| Four points, every layout, sides agree | 4,096 | 24,576 | 13,052 of 37,120 |
| The same, sides contradict each other | 4,096 | 24,576 | 13,362 of 20,684 |
| Random, one unit and two units | 2 × 5,000 | 2 × 106,060 | 17,351 of 41,360, and 10,802 of 18,059 |
| Crowded: 4 to 6 points, many disputes, assumptions and unknown sides | 20,000 | 206,141 | 77,175 of 214,317 |
| Hand-worked cases | 101 | | Exactly the comparisons written down, except where the document allows another choice |

Another 200,000 random and 300,000 crowded lines were checked once, after the last change to the finder.

**What must not change.** On each hand-worked and random line:

| Change | Must stay the same |
| --- | --- |
| Assumed labels removed, or more of them added | Every established comparison, completely: routes, evidence, numbers, severity, confidence, order |
| Every extent gets another length | Which comparisons are chosen, and which are unresolved. So no route is chosen because it agrees |
| Order, records supplied twice, direction of the line or of a label, (M) marks | The complete result |
| Names of the sources | The complete result, but of equal labels another may be named |
| Side A called B | Direct comparisons. Also each side alone and side against side, unless the sides show different values for one extent |
| Points renamed, so the search starts at the other end | It is complete again. Another equally good choice may be listed |
| More labels that agree with their neighbor | Every chain, evaluated or unresolved |
| Labels in another unit | The complete result of the first unit |

**One wrong label.** On every five-point layout, each label in turn was made 0.01 longer. Of 393,660 errors, 349,456 show in a
comparison that contains the label. The other 44,204 are in labels reported as not compared. None goes unnoticed.

**Lines made to mislead** are in `AdversarialLineTests`, each with a result worked out by hand: errors that cancel, several overalls, a
contradiction elsewhere on the line, assumed labels that would make an error look right, gaps of 0.001, equal numbers at many places,
and 2⁴⁰ routes.

**Limits.** For 150 lines, the search was stopped at every possible place. It always says that it is incomplete, lists only correct
comparisons, and never lists an assumed one while an established one is missing.

### What the work found

- **A defect in the finder** that could hide a difference. See [below](#the-defect-in-the-finder).
- **Two gaps in the tests, found by deliberate mistakes.** Nothing checked that a route uses no more assumed or disputed labels than
  necessary.
- **The checker was too weak.** It did not notice if an established comparison was replaced by an assumed one that says the same. It
  now checks the established ones separately.

### The defect in the finder

One random line in about 170,000 showed it (seed 174432), in an extra run after all planned tests had passed.

| | |
| --- | --- |
| **What went wrong** | A comparison that was possible was not made. In the line found, that hid a difference, and the labels were called unresolved |
| **When** | A side had a disputed length, the answer for that length was known anyway, and an assumed label gave the side a second route |
| **Cause** | The finder noted for each stretch that two sides were *settled* as soon as an answer was known. But the answer was about a route through the disputed length. It said nothing about the other route |
| **Correction** | Only a comparison without a disputed length settles a stretch. The [proof](milestone-1-proposal.md#5-proof) now states that condition |
| **Established labels** | Never affected: they are searched before assumed ones |

**Permanent tests:** the two lines below, 20,000 crowded lines in every full run, and two deliberate mistakes that bring the defect back.
After the correction, 500,000 more generated lines showed nothing.

**Two lines to become reference cases 69 and 70, waiting for the user to check them by hand.** They are in `AdversarialLineTests`. All extents
are established unless marked *assumed*. Coverage and the other results for the line are not worked out yet.

*Candidate 69.* Points at 0, 37, 93, 181. `A 0–2 93.40`, `A 2–3 87.39`, `U 0–3 180.79`, `B 0–3 180.79`, `B 0–3 180.80`,
`B 0–1 37.01` (assumed), `B 1–3 143.88`.

| Expected | Totals | Difference / limit | Severity |
| --- | --- | --- | --- |
| The three labels on 0–3 | 180.79, 180.79 and 180.80 | 0.01 / 0.01 | High, contradiction |
| A 0–2, 2–3 against U 0–3 | 180.79 and 180.79 | 0 / 0.015 | None |
| A 0–2, 2–3 against B 0–1, 1–3 | 180.79 and 180.89 | 0.10 / 0.02 | Warning, relies on an assumed extent |

Before the correction, the last row was missing, and B 0–1, 1–3 against B 0–3 was called unresolved.

*Candidate 70*, for a label of unknown side. Points at 0, 50, 80, 100, 140. `A 0–1 50.00`, `A 0–1 50.01`, `A 1–4 90.00`, `A 2–4 60.00`,
`A 3–4 40.00`, `B 0–1 50.00`, `B 1–2 30.00`, `U 0–2 80.00`, `U 0–4 140.00`, `A 0–3 100.10` (assumed).

| Expected | Totals | Difference / limit | Severity |
| --- | --- | --- | --- |
| The three labels on 0–1 | 50.00, 50.00 and 50.01 | 0.01 / 0.01 | High, contradiction |
| B 0–1, 1–2 against U 0–2 | 80.00 and 80.00 | 0 / 0.015 | None |
| B 1–2, A 2–4 against A 1–4, mixed | 90.00 and 90.00 | 0 / 0.015 | None |
| U 0–2, A 2–4 against U 0–4, mixed | 140.00 and 140.00 | 0 / 0.015 | None |
| A 0–3, 3–4 against U 0–4 | 140.10 and 140.00 | 0.10 / 0.015 | Warning, relies on an assumed extent |

A 0–1, 1–4 against U 0–4 is not listed, although A 0–1 is disputed: its result follows from the first four rows.

### What it does not show

- Longer lines than 8 points are checked for the number of comparisons and for single errors, not against a complete list.
- **Whether the severity of the whole line is right.** A comparison that is not listed can be High although the listed ones are Warnings
  (case 56). Step 6B [has to resolve that](milestone-1-consistency-design.md#required-no-hidden-high).
- Which labels are protected. The finder is not told, and compares all of them.
- Anything about reading drawings. Whether the extents given to the finder are right is Milestone 2.

## Deliberate mistakes in production

`tests/Test-ProductionFaults.ps1` copies the production source into an ignored folder, changes one rule at a time, and runs the tests
against the result. It first shows that unchanged code passes. Run it after changing the arithmetic or the finder.

| Area | Mistakes | Result |
| --- | --- | --- |
| Arithmetic | 38 | Each is caught |
| Discovery | 41 | Each is caught by the test chosen for it beforehand |

**On the first run, 3 of the 40 discovery mistakes were not caught.** Two showed the gaps in the tests named above. The third makes
the finder leave out an unresolved comparison that follows from *other unresolved* ones. That loses nothing, so it is not a mistake,
and it was removed. Two were added: the defect that production had, for a side and for a label of unknown side.

Several discovery mistakes are caught only with assumed labels. With established ones, the mixed step finds what the search between
sides would miss.

## Time

Measured on 2026-12-31 on a computer with 14 logical processors.

| Part | Time |
| --- | --- |
| All QA Core tests | 4.7 minutes |
| Without `Category=Exhaustive` | A few seconds |
| Deliberate mistakes: arithmetic, discovery | About 25 minutes each |

The reference implementation refuses lines with more than 256 routes between two points, instead of cutting them short.

**The finder,** measured alone. "First" is the first of three runs on that line, and "best" the fastest. Memory is what one run allocates
in total, not what it keeps.

| Line | Labels | Comparisons | First, ms | Best, ms | Memory, MB |
| --- | --- | --- | --- | --- | --- |
| 10,000 lots and an overall | 10,001 | 1 | 98 | 98 | 67 |
| Opposing rows that meet 1,000 times | 5,000 | 1,000 | 53 | 53 | 41 |
| 1,000 lots in groups of 10, 100 and 1,000 | 1,111 | 111 | 8 | 7 | 8 |
| 3,000 lots, with a total from the start at each | 5,999 | 2,999 | 81 | 81 | 62 |
| 1,000 lots, with a total to the end at each | 1,999 | 999 | 204 | 193 | 182 |
| Every extent of 60 points, on both sides | 3,540 | 5,192 | 101 | 91 | 83 |
| The same, every 10th label disputed | 3,894 | 5,202, 364 unresolved | 637 | 475 | 412 |
| Every extent of 120 points, on one side | 7,140 | 7,021 | 223 | 203 | 179 |
| 1,000 places with two ways around | 4,000 | 1,000 | 34 | 30 | 31 |
| 100,000 labels on one extent | 100,000 | 1 | 549 | 512 | 200 |
| 30 starts and 30 ends that do not lead to each other | 120 | 900 | 15 | 12 | 14 |
| 400 starts and 400 ends | 1,600 | 100,000, stopped | 1,703 | 1,415 | 1,181 |

- An ordinary drawing with 2,000 lines of 11 labels takes about 0.2 s.
- The very first call adds about 0.07 s for loading and compiling.
- Work grows with the number of comparisons found. The number of routes does not matter: the 1,000 places have 2¹⁰⁰⁰.
- **Slowest for its size:** totals that all end at one point, and every extent labeled. Neither grows faster than the square of the
  number of labels in these measurements.
- The last line reaches the limit of 100,000 comparisons, and says so.

## Checking the data tests themselves

On 2026-12-30, eight mistakes were put into the case data one at a time: a wrong total, a wrong limit, a wrong outcome, a
route from the wrong start, a label not accounted for, a second label without its own key, an assumed extent claimed as
a pass, and a forgotten pair on one extent. Each was caught.
