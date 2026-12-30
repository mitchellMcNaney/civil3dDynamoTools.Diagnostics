# Milestone 1 proposal: dimension arithmetic engine

**Status: proposal. Not approved, not started.**

## Scope

Given the dimensions along one straight line, find every meaningful comparison, do the arithmetic exactly,
and report differences and gaps. No Autodesk references, no drawing access, no Dynamo node, no packaging.

Reading label text and deciding what each label measures belong to Milestone 2. This engine receives those
answers, and can be told that an answer is unknown.

## Projects

| Project | Contents |
| --- | --- |
| `src/CivilDynamoTools.QA.Core` (`net10.0`) | Models, comparison finder, arithmetic, findings |
| `tests/CivilDynamoTools.QA.Core.Tests` | Reference cases and property tests |

Existing projects do not change. The tests use the package versions already in the local cache, so nothing
is downloaded.

## Models

| Model | Holds |
| --- | --- |
| `DisplayedValue` | The exact decimal, the number of decimals shown, the original text, where it came from (typed or evaluated text) and its marker (none, M or P) |
| `LinePoint` | An identity and a station. The station is only for ordering, never for arithmetic |
| `Anchor` | Where the label is attached. Kept as evidence and never used as an extent |
| `Extent` | Either known, with two points and how that was established, or unknown, with a reason |
| `Dimension` | Label handle, component and position in the text; the value used and any (P) context; anchor; extent; side; protected or not |
| `DimensionedLine` | Points in order, dimensions, and annotations that could not be used |
| `Comparison` | Two lists of dimensions covering the same extent |
| `LineResult` | Comparisons, findings and coverage |

A length measured from geometry has no way into `DisplayedValue`. Points that are very close together stay
separate, so suspicious short segments survive.

## Finding comparisons

Trying every possible route produces many meaningless combinations. Three rules replace that:

1. **Whole and parts.** Compare a dimension with the largest dimensions inside it that together cover it
   exactly. An overall is compared with its subtotals, and each subtotal with its lots.
2. **Opposite sides.** Compare the two rows of dimensions over the smallest extents where both start and end.
   This works without an overall dimension, and when the two sides are divided differently.
3. **Same extent.** Compare dimensions that cover exactly the same extent with each other. Both are kept.

A comparison found by two rules is reported once. Direction is normalized by station first, so a reversed
segment gives the same result.

If the parts leave a gap, the comparison is **not evaluated**. The missing value is never calculated.

## Arithmetic and severity

- Sums use `decimal` on the values as displayed. Any difference other than zero is a finding.
- Each value can be off by up to half its last displayed place. A difference is **consistent with rounding** if
  it is strictly less than the total of those halves over both lists. It is then a Warning, otherwise High.
- "Strictly less" is deliberate: with one consistent rounding rule, the total itself can never be reached.
- Consistent with rounding does not mean caused by rounding.

A line is never reported as passing when a comparison could not be evaluated, or when there was nothing to
compare it with.

## Reference cases

Worked out by hand. "Limit" is the rounding limit.

| # | Case | Expected |
| --- | --- | --- |
| 1 | 50.00 + 60.01 + 75.00 + 40.00 against 225.01 | 225.01. Agrees |
| 2 | 33.33 + 33.33 + 33.33 against 100.00 | 99.99. Off by 0.01, limit 0.02. Warning |
| 3 | 50.00 + 60.01 + 75.01 + 40.00 against 225.01 | 225.02. Off by 0.01, limit 0.025. Warning |
| 4 | 50.00 + 60.01 + 75.01 + 45.00 against 225.01 | 230.02. Off by 5.01. High |
| 5 | 50.00 + 61.00 + 75.00 + 40.00 against 225.01 | 226.00. Off by 0.99. High |
| 6 | 50.00 + (none) + 75.00 + 40.00 against 225.01 | Not evaluated, gap named |
| 7 | Subtotals 110.01 and 115.00, with the lots of case 1 and overall 225.01 | Three comparisons, all agree |
| 8 | One side 50.01 + 60.00, other side 50.00 + 60.01 | Both total 110.01, but each lot disagrees by 0.01 |
| 9 | One side 50.00 + 60.01, other side 40.00 + 70.02, no overall | 110.01 and 110.02. Off by 0.01, limit 0.02. Warning |
| 10 | Case 4 with points and dimensions reversed | Same as case 4 |
| 11 | 100.00 (M) with 100.02 (P), against 100.00 | Uses 100.00. Agrees. (P) kept as context |
| 12 | A lot of 0.01 between two others | Kept and included in the sum |
| 13 | One row of lots and nothing else | Nothing to compare. Not a pass |
| 14 | A label with an unknown extent | Not used, listed with its reason |

Property tests: changing any one value by 0.01 in an agreeing comparison always gives a finding. Reversing the
line or shuffling the input never changes the result.

**What arithmetic cannot find:** case 3 contains a wrong typed value, but looks like rounding. In case 13, a wrong
value has nothing to disagree with. The accuracy check in Milestone 3 covers both.

## Steps

1. Projects, `DisplayedValue` and exact arithmetic
2. Line model and input validation
3. Comparison finder, one rule at a time
4. Findings, severity and coverage
5. Reference cases, property tests and a short testing guide

## Acceptance criteria

- All reference cases give the expected result, and the property tests pass.
- Gaps, unknown extents and single rows are never reported as passing.
- No Autodesk references, and no `double` in displayed-value arithmetic.
- The existing 203 tests pass and there are no new warnings.

## Decisions needed

1. **Filling a gap from the other side.** If one side dimensions some lots and the other side dimensions the
   rest, may they be combined? *Recommended: yes, marked as mixed.*
2. **Two different values for the same extent.** *Recommended: High at any size, because only one can be right.*
3. **Values marked only (P).** *Recommended: do not mix them with measured or unmarked values. List them as not
   compared.*
4. **Different precision,** such as 225.0 against 225.01. *Recommended: report as a Warning that names the
   precision.*
5. **Reading values from label text.** *Recommended: Milestone 2, together with extraction.*
