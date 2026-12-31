# Testing

How the QA Core is tested, what the tests show today, and what is planned. Commands are in
[CLAUDE.md](../CLAUDE.md#build-and-test). All test data is synthetic.

## What exists today

| Tests | Show | Do not show |
| --- | --- | --- |
| `Diagnostics.Geometry.Tests` | The existing geometry and diagnostic logic works | Anything about Civil 3D, which only live checks can |
| `QA.Core.Tests/Models` | The models keep values exactly, reject malformed input, keep drawing defects, and refuse misleading results | That anything produces correct results |
| `QA.Core.Tests/ReferenceCases` | The expected results are complete and written without mistakes | That any engine gives these results |
| `QA.Core.Tests/Reference` | A slow, exhaustive implementation gives these results, and agrees with a second method on every small layout | Anything about production |
| `QA.Core.Tests/Arithmetic` | The **production** arithmetic gives these results for comparisons that are supplied to it | **That production finds the right comparisons, or can judge a line. It cannot do either yet** |

One test, `The_engine_gives_the_expected_results`, is skipped on purpose. It keeps visible in every run that
production cannot choose comparisons. Replace it when it can, and never turn it into an empty passing test.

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
small line, instead of choosing some. It is the standard for the future production engine, never ships, and may share only
the input models with it. So far only the [production arithmetic](#production-arithmetic) has been compared with it.

| File | Contents |
| --- | --- |
| `ReferenceEngine.cs` | Every route by plain recursion, every pair of routes, the rules, and exact arithmetic |
| `ReferenceEngine.Coverage.cs` | Coverage, reasons for what was not checked, suggested review locations |
| `RowSpan.cs` | Counts independent comparisons, in whole numbers |
| `ReportChecker.cs` | Checks a short list of comparisons against the complete one. For step 5 |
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
- **The production algorithm has not been run.** Its proof still rests on paper and on the reviewer's one-sided experiment.
- **Whether all labels can be right at once** (step 6B) is not checked. Cases 59a to 59d and 63b pass everything here. The
  property is called `PassesLocalChecks` for that reason.
- **The second method** shares the written rules and `RowSpan` with the first. It cannot find a rule that both
  misunderstand. Only the hand-worked cases can. It does not look at arithmetic or severity.
- The hand-worked cases and the reference implementation were written by the same author. An independent review of the
  cases is therefore still valuable.
- Two units on one line are covered only by cases 25 and 67.
- `ReportChecker` has been tried on complete, reduced and faulty lists, but not on a production result. Grouping, order,
  identities and resource limits belong to production and are not covered.

### When a generated line fails

The test prints the seed or layout number, the original line, and the smallest version that still fails, in the notation of the
reference cases. Then:

1. Work out the smallest line **by hand**.
2. Decide what is wrong: the design, the implementation, or an expected result.
3. Add the line as a reference case, and only then fix it. **Never change an expected result to match an implementation.**

### Time

Measured on 2026-12-31 on a computer with 14 logical processors. The tests run at the same time, so the parts add up to more
than the total.

| Part | Time |
| --- | --- |
| All QA Core tests | 2.3 minutes |
| Without `Category=Exhaustive` | 1 s, plus startup |
| Second method, 59,049 layouts | 6 s |
| Values on every layout | 25 s |
| Coverage, and reports, 67,241 lines each | 16 s and 17 s |
| One line with every extent labeled: 8 points, 9 points | 0.1 s for 1,452 comparisons, 0.5 s for 5,428 |
| 200 labels on one extent | 0.1 s for 19,900 pairs |

Nothing was reduced to save time. The reference implementation refuses lines with more than 256 routes between two points,
instead of cutting them short. It cannot compare 10,000 labels on one extent, which are 49,995,000 pairs. The
[design](milestone-1-proposal.md#12-complexity-and-performance) describes how production can avoid that.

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

**Deliberate mistakes in production.** `tests/Test-ProductionFaults.ps1` copies the production source into an ignored folder,
changes one rule at a time, and runs these tests against the result. It first shows that unchanged code passes. Run it
after changing the arithmetic. It takes about 25 minutes.

**One difference in wording, none in results.** If a comparison needs a choice between values, the arithmetic says *unresolved*.
The reference implementation sometimes says *already known*, because other comparisons on the line give the answer. One
comparison alone cannot show that. It belongs to choosing comparisons, in step 5.

**What it cannot solve.** In cases 51, 59a to 59d, 63a and 63b, *no* allowed comparison is High, although the labels cannot all be
right without help from midpoints. In cases 56, 62 and 64a one is, but it is not among those listed. Tests show both. Only
step 6B resolves them.

| Labels on one extent | Pairs | Time |
| --- | --- | --- |
| 10,000 | 49,995,000, not compared one by one | Under 0.1 s |
| 100,000 | 4,999,950,000, not compared one by one | 0.6 s |

## Planned for choosing comparisons (step 5)

For every stretch of every line above, using `ReportChecker`:

- nothing it lists is false or not allowed
- its list carries the same information as the complete list
- if any allowed comparison fails, a listed one in the same stretch fails

It is not enough that *some* finding exists somewhere on the line. The deliberate mistakes that exist only in production, such
as a wrong start rule, wrong grouping or an order that depends on the input, are tested then.

## Checking the data tests themselves

On 2026-12-30, eight mistakes were put into the case data one at a time: a wrong total, a wrong limit, a wrong outcome, a
route from the wrong start, a label not accounted for, a second label without its own key, an assumed extent claimed as
a pass, and a forgotten pair on one extent. Each was caught.
