# Milestone 1 step 6B: can all labels on a line be right at once?

**Status: design for review. Not implemented.** The expected results of the reference cases are written down with proofs
that tests check. Nothing produces them yet.

## Why local comparisons are not enough

| Case | Local comparisons | In fact |
| --- | --- | --- |
| 51 | Two Warnings, each compatible with rounding | Not both possible, except with inconsistent midpoint rounding |
| 56, 64a | Two or three Warnings | Impossible. A direct comparison would be High, but is not listed |
| 59a | **Everything agrees**, full coverage | Impossible. A part of the line is longer than the whole |

**Case 59 is a false pass in the approved design.** P0–P2 shows 100.00 and P1–P2 shows 110.00, on both sides. Both pairs
agree, every label is compared, and there are 2 closed loops and 2 independent comparisons. The loop count finds nothing,
because loops express *equality*. What is violated is an *inequality*: the points are in order, so P0–P1 cannot have a
length of −10.00.

It is one of a family. No label needs to contain another, and the labels need not even share a point:

| Case | Labels (each on both sides) | Impossible because |
| --- | --- | --- |
| 59a | 0–2 100.00, 1–2 110.00 | A part is longer than the whole |
| 59b | 0–2 50.00, 1–3 50.00, 0–3 120.00 | Two parts cover the whole, but are too short for it |
| 59c | 0–1 60.00, 2–3 60.00, 0–3 100.00 | Two separate parts are longer than the whole |
| 59d | 0–3 50.00, 1–2 60.00 | As 59a, but the two groups are not connected |

## The principle

> **Some labels need more room than others allow.** Take two sets of labels. If every stretch of the line is covered by the
> second set at least as often as by the first, the first true total cannot be longer than the second. If the displayed
> totals say it is, by more than rounding can explain, the labels cannot all be right.

The limit is the same as for a comparison: half the last displayed place, added up over all labels in both sets.

This one rule covers everything: ordinary comparisons (both sets cover the same), subtraction (case 58: 0–3 and 1–2 need
250.02, while 0–2 and 1–3 allow 245.02), and point order (case 59). It is also how a conflict can be explained to a user.

**It is complete.** If no such pair of sets exists, positions exist for which every label is right. This is the standard
theorem on *difference constraints*: a system has a solution exactly when its graph has no closed walk with a negative
total. Such a walk goes along the "allows" labels in one direction and the "needs" labels in the other. Steps where only the
point order is used are the stretches that the second set covers more often.

## Constraints

The unknowns are the true positions of the points. Stations give their order, and nothing else.

| Evidence | Constraint |
| --- | --- |
| A label showing *v*, with last place *u* | The distance is between *v* − *u*/2 and *v* + *u*/2 |
| Neighboring points at different stations | The distance is more than 0. **How small it is does not matter**, so a tiny step may round away (cases 60a to 60c) |
| Points at exactly the same station | The distance is 0 |

**Case 60 shows why comparing displayed values is not enough.** In 60a the whole and a part both show 60.00. In 60c the parts
add up to 100.01 and the whole shows 100.00. Every label is right. Whether two points are *suspiciously close* is a
separate note, and plays no part in this check.

### Midpoints, without small tolerances

An interval end either belongs to the interval (≤) or does not (<). Each bound is stored as an exact decimal plus that
one fact. Adding bounds adds the decimals, and the result is strict if any part is strict. A loop is a conflict if its total
is below zero, or **exactly zero with at least one strict bound**. No epsilon is needed, and nothing is rounded.

The check runs with different interval ends:

| Ends of every label's interval | Has a solution | Result |
| --- | --- | --- |
| Both excluded | Yes | **Possible**, whatever the midpoint rule |
| Both included | Yes, but not when excluded | **Midpoint dependent** |
| Both included | No | **Impossible** with any midpoint rule |
| Check not possible | | **Not determined**, with the reason |

For a midpoint-dependent line one more run tells which rules help. With half to even, both ends are included for a label
whose last digit is even, and excluded if it is odd.

- **A rule that always rounds midpoints in one direction never helps.** Every conflict without spare room uses the upper end of
  one label and the lower end of another. Such a rule always excludes one of the two. So half-up, half-away and half-down
  all make a line at the limit impossible.
- Half to even helps only if every label in the conflict ends in an even digit: cases 40b and 63a, but not 51.
- Otherwise only labels with *different* rules can explain it.
- If point order is needed as well, even the limit is impossible: case 63b. The whole must be longer than the part, by
  however little.

**Not determined** is used when no usable label is left, or when a label's style is known to use rounding that is not
supported yet. For rounding up, down or truncation, only the interval ends would change. If two labels describe the same
length, both intervals apply, so the finest precision needs no special rule here.

## Which labels take part

| Label | Used |
| --- | --- |
| Established, measured | Yes. "Measured" may be marked or inferred. If any was inferred, the finding says so |
| Assumed extent | Only in a **second run**, after the established labels have their own answer |
| Same extent, different values, different precision (225.0 and 225.01) | Both. This is not a choice: both intervals apply |
| High contradiction (60.01 and 60.02) | Neither. It is already reported as High and would make the whole line look impossible. The result says that they were left out |
| (P) only, unknown extent, unusable | No. They already limit coverage |
| Different units | Each unit is checked on its own |

**Assumed labels (case 61).** If the established labels are possible and adding assumed ones makes the line impossible, the
established answer stays "possible". A separate finding with **low confidence** says that the assumption does not fit.

**Groups without a shared point** are *not* independent here, because point order can relate them (59d). Everything on the
line is checked together.

## Findings

Each finding holds:

- the two sets of labels, the totals, the difference and the limit
- the stretch they cover, and whether point order was needed
- the assumptions: rounding to the nearest place, and for midpoint-dependent lines which rules would make it possible
- confidence, and any local findings with the same labels

| Result | Severity |
| --- | --- |
| Impossible | High |
| Midpoint dependent | Warning |
| Only with assumed labels | Low confidence. Severity depends on [an open question](milestone-1-proposal.md#15-decisions) |

A conflict never says which label is wrong.

**Several conflicts (case 62).** After a conflict is found, its labels are set aside and the check runs again, until the rest is
possible. The conflicts reported then share no label, and any conflict that shares no label with them would have been
found. A conflict that does share one may appear only after a correction, and the report says so.

**No repetition.** If a conflict uses the same labels as a High comparison, it is attached to that finding instead of being
listed again. Among conflicts, fewer labels and then a fixed order are preferred.

## How it relates to local comparisons

**Proved:** if any allowed comparison between established labels is not explained by rounding, whether listed or not, the line
is impossible, because its two routes are the two sets of the principle. The exception is a line where a contradiction was
set aside, and that line already has a High finding. So with this step the *line* gets the same severity, whichever
equivalent comparisons are listed (cases 49, 56 and 64).

**It does not replace the comparisons.** "Possible" does not mean "agrees". A 0.01 difference that only subtraction can show
would be possible, and would not be reported. Coverage therefore still counts relationships that need subtraction as
unchecked. This step uses subtraction only to prevent a false pass.

## Effect on "agrees without reservation"

It must also require the answer **possible**. `LineAssessment` cannot express this yet, and on its own would let cases 59a to
59d and 63b pass. A test lists exactly those five.

**Proposed change, for step 6B:** a required constructor argument `consistency` with the values *not checked*, *possible*,
*midpoint dependent*, *impossible* and *not determined*. Only *possible* allows a pass, so forgetting the check can never
produce one. Nothing uses the class yet, and no node may be built on it before this change.

## Cost

With *P* points and *D* labels, one Bellman–Ford run takes about *P* × (*D* + *P*) steps. A normal line needs one run. A line
with problems needs up to three, plus one or two for each conflict, and at most *D* / 2 conflicts. For 1,000 lots that is
about two million steps per run. Memory is small. Not measured.

## Acceptance

1. Every answer comes with its own proof: positions that work, or two sets of labels. A separate checker confirms it with
   plain addition. The tests of the reference data already contain that checker.
2. All reference cases give the expected answer.
3. On every small line, a slow method in the test project gives the same answer by listing all closed loops, including
   point order.
4. Order, direction and side swapping change nothing.
5. Deliberate faults are caught: leaving out point order, treating strict ends as included, using assumed labels in the first
   run, and stopping after the first conflict.

## Limits

**Still not detected:**

- Labels that are consistent with each other but do not match the drawing. That needs geometry (Milestone 3).
- A label without anything that restricts it.
- Problems between lines, such as lots that do not close, or parallel lines with impossible lengths.

**Also:**

- Point order comes from coordinates. For points closer than the accuracy of the drawing, it may be wrong. A conflict that
  depends on their order should mention that they are close.
- Everything assumes rounding to the nearest place, which is not verified for Civil 3D.
