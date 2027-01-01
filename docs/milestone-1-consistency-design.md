# Milestone 1 step 6B: can all labels on a line be right at once?

**Status: revision 2. Approved in principle, not implemented.** Revision 2 answers the review: strict bounds are now
[counted](#strict-bounds-have-to-be-counted), and the sections on contradictions, several conflicts, rounding styles and
[what the answer means](#what-the-answer-means) are new or corrected. The expected results of the reference cases are
written down with proofs that tests check. Nothing produces them yet.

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

## Required: no hidden High

**A line must never look less serious than it is because of which comparisons are listed.** The finder lists enough comparisons to
show every difference, but not every comparison. One that is not listed can be High although all listed ones are Warnings. In case 56,
three steps differ by 0.01 each, and the four lots differ from 40.03 by 0.03, above the limit of 0.025. Only the three Warnings are listed.

- This is a known limit of step 5, not a defect in it. Keeping comparisons that follow from others makes it rarer and does not solve it.
- Step 6B has to resolve it for the line as a whole. [Why it can](#how-it-relates-to-local-comparisons): if any allowed comparison
  between established labels is not explained by rounding, listed or not, the line is impossible, and that is High.
- **Until then,** no result may say or suggest that a line with only Warnings has nothing more serious. Step 6 has to say that this was
  not checked.

## To decide with step 6B: rounding next to a High finding

Step 6 names a suggested review location only if one correction makes **every** comparison of an issue agree. A harmless rounding
difference can therefore suppress a useful suggestion:

| Labels | |
| --- | --- |
| Lots 50.00, 60.01, 75.01, 40.00 on A | Add up to 225.02 |
| Overall on A | 225.01 |
| Overall on B | 225.11 |

The two overalls contradict each other by 0.10, which is High. The lots differ from A's overall by 0.01 / 0.025, a Warning. Both comparisons
use A's overall. Changing B's overall to 225.01 would settle the High one, but not the Warning, so **nothing is suggested**, although a
drafter would look at B's overall first. Rounding is the most common cause of differences, so this may be common on real plats.

**Decided for step 6:** it stays that way. A rule with a tolerance would depend on which comparisons are listed.

**To decide here:** step 6B could suggest a label if the rest of the line is possible without it. That depends on no list, and tolerates
rounding. In the example it suggests B's overall, and not A's: without that, the lots add up to at most 225.04 and B's overall at least
225.105. In case 54 it would suggest both overalls, where the accepted result names only B's. So it is a change of an accepted result,
and needs its own decision.

## What the answer means

> **Could all displayed dimensions be right at the same time**, if each is its own length rounded to the nearest place and the
> points are in this order?

That is the only question this step answers.

| It does not show | Because |
| --- | --- |
| That the dimensions match the drawing | Wrong labels can fit each other. That needs geometry (Milestone 3) |
| Which label is wrong | A conflict involves a set of labels, and correcting any one of several can resolve it |
| That a correction is appropriate | That is a decision for a reviewer, with protection rules (Milestone 6) |
| That the labels agree | "Possible" allows small differences, which are still reported as differences |

"Impossible" is just as limited: it holds under the stated rounding and point order. If a label style rounds differently, or
a point is in the wrong order, the labels may still be right. Findings say so.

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
one fact. A loop is a conflict if its total is below zero, or **exactly zero with at least one strict bound**. No epsilon is
needed, and nothing is rounded.

### Strict bounds have to be counted

Revision 1 said that a sum of bounds "is strict if any part is strict". That is true for one finished loop, but **wrong as the
state of a Bellman–Ford search**, which finds loops by noticing that distances keep improving. Take *x* < *y* and *y* ≤ *x*:

| Round | Strict: yes or no | Strict steps counted |
| --- | --- | --- |
| Start | *x* 0, *y* 0 | *x* 0, *y* 0 |
| 1 | *x* 0 strict, *y* 0 strict | *x* 0 with 1, *y* 0 with 1 |
| 2 | *x* 0 strict: no change. **Stops and reports a solution** | *x* 0 with 2, *y* 0 with 2 |
| 3 | | *x* 0 with 3: still improving, so there is a **conflict** |

Once every distance is strict, going around again changes nothing. It makes no difference whether the distances start that
way or become so. Negative totals are still found, so only lines exactly at a limit would be missed, such as 63b.

**The correction:** a distance is a pair: an exact decimal and the *number* of strict steps. Compare the decimals first. If they
are equal, more strict steps is less. Adding adds both parts.

**Why this is exact.** It is the same as subtracting a quantity from every strict bound that is smaller than every positive
number, but never giving it a value. Such pairs can be added, and their order survives adding the same pair to both sides.
Bellman–Ford needs nothing else. So with *P* points, distances still improve after *P* rounds exactly when some loop has a
total below (0, 0). That means below zero, or zero with at least one strict step, which is the definition of a conflict.
The counts stay small: one more per step at most.

**Positions as proof.** The result gives each point a decimal minus a number of strict steps. To turn that into plain
decimals, a small step size is chosen *afterwards*, from the room that this solution leaves. The positions are then checked by
plain addition. So that size can never influence the answer.

**Checked with a throwaway experiment** (2026-12-31, not in the repository): 200,000 random systems of 2 to 5 unknowns, against
a list of all simple loops. 67,509 had a conflict.

| Method | Conflicts missed | False conflicts |
| --- | --- | --- |
| Strict: yes or no | 13,283 | 0 |
| The same, all distances strict from the start | 13,307 | |
| Strict steps counted | **0** | **0** |

**An alternative for the tests:** ignore strictness in the search. If there is no negative loop, keep only the bounds that the
distances meet exactly. There is a conflict exactly when a strict one of them lies on a loop of such bounds. This finds the
same thing in a different way, so it suits an independent check.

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
supported yet. If two labels describe the same length, both intervals apply, so the finest precision needs no special rule
here.

### Other rounding styles

Revision 1 said that only the interval ends would change. That was misleading: **the bounds themselves move**, not only whether
they are included. For a label showing *v* with last place *u*:

| Style | True length | Width |
| --- | --- | --- |
| Nearest | From *v* − *u*/2 to *v* + *u*/2. Midpoint rule decides the ends | *u* |
| Up | More than *v* − *u*, up to and including *v* | *u* |
| Down, or truncated (the same for lengths) | From *v*, up to but not including *v* + *u* | *u* |

The method stays the same, because each label still gives a lower and an upper bound. But "half the last place per label" no
longer holds as a limit, neither here nor for single comparisons. If a style is known to round this way, neither may be used
unchanged. **Which rule Civil 3D uses has not been verified**, for midpoints or for styles.

## Which labels take part

| Label | Used |
| --- | --- |
| Established, measured | Yes. "Measured" may be marked or inferred. If any was inferred, the finding says so |
| Assumed extent | Only in a **second run**, after the established labels have their own answer |
| Same extent, different values, different precision (225.0 and 225.01) | Both. This is not a choice: both intervals apply |
| High contradiction (60.01 and 60.02) | Both in the **first** run, which gives the answer for the line. Neither in later runs. See [below](#contradictions) |
| (P) only, unknown extent, unusable | No. They already limit coverage |
| Different units | Each unit is checked on its own |

**Assumed labels (case 61).** If the established labels are possible and adding assumed ones makes the line impossible, the
established answer stays "possible". A separate finding with **low confidence** says that the assumption does not fit.

### Contradictions

The first run uses **every** established label. With a contradiction its answer is never "possible": the two intervals share
one point at most. That answer is kept as the result for the line, so **a line with a contradiction can never pass**, whatever
is left out later. The High finding prevents a pass as well.

It also says nothing new, so a second run looks for *other* problems, with the contradicting labels left out:

| Situation | Found |
| --- | --- |
| A conflict that uses none of the labels left out | Yes |
| A conflict that uses one of them | **No.** It is hidden until the contradiction is corrected |
| No conflict in the second run | Only means that the *remaining* labels fit |

The result lists the labels left out and says: "Conflicts that involve these labels were not examined." The answer of the
second run is never shown without that.

**Proposed addition: hide less.** Instead of leaving the length out, give it one interval that spans all its contradicting
values. For 60.01 and 60.02 that is 60.005 to 60.025. If the line is still impossible, it is impossible *whichever* of the values
is right, and that can be reported without choosing one. In case 42 neither value fits the overall of 230.00: leaving both out
hides that, and the spanning interval finds it. It assumes that at least one of the values is right, and the finding says
so. Conflicts that appear with only one of the values stay hidden.

### Groups without a shared point

They are *not* independent here, because point order can relate them (59d). Everything on the line is checked together.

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
| Only with assumed labels | Warning, with low confidence, [as for comparisons](milestone-1-proposal.md#assumed-extents). The size of the conflict is kept |

A conflict never says which label is wrong.

**Several conflicts (case 62).** After a conflict is found, its labels are set aside and the check runs again, until the rest is
possible.

- **The answer of the first run is never replaced.** Later runs work on fewer labels. Their "possible" describes only what was
  left, and is recorded separately with the labels that were set aside.
- The conflicts found share no label. Nothing is left that shares no label with *them*.
- They are **not all conflicts, and not the largest possible number.** Suppose the conflicts are {a, b}, {a, c} and {b, d}. If
  {a, b} is found first, nothing is left and one is reported, although {a, c} and {b, d} share no label. Which ones are found
  depends on the order, which is fixed.
- The report says: "Correcting these may reveal others." It never says how many problems there are.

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
with problems needs up to three, one or two more without its contradictions, plus one or two for each conflict, and at most
*D* / 2 conflicts. For 1,000 lots that is about two million steps per run. Memory is small. Not measured.

## Acceptance

1. Every answer comes with its own proof: positions that work, or two sets of labels. A separate checker confirms it with
   plain addition. The tests of the reference data already contain that checker.
2. All reference cases give the expected answer.
   On every generated line without a contradiction, if the complete reference list has a High comparison between established labels, the
   line is *impossible*, whether or not that comparison is listed.
3. On every small line, a slow method in the test project gives the same answer by listing all closed loops, including
   point order.
4. Order, direction and side swapping change nothing.
5. Tests of the search itself, written independently: a loop with total zero and one strict bound, the same with several strict
   bounds, a loop with total zero and none (**no** conflict), each also with distances that start strict, and random small
   systems against a list of all loops.
6. A line with a contradiction, or with labels set aside, never passes, and names the labels that were left out.
7. Deliberate faults are caught: leaving out point order, treating strict ends as included, recording strictness as yes or no,
   using assumed labels in the first run, replacing the first answer by a later one, and stopping after the first conflict.

## Limits

**Still not detected:**

- Labels that are consistent with each other but do not match the drawing. That needs geometry (Milestone 3).
- Conflicts that involve labels left out because of a contradiction or an earlier conflict, until those are corrected.
- A label without anything that restricts it.
- Problems between lines, such as lots that do not close, or parallel lines with impossible lengths.

**Also:**

- Point order comes from coordinates. For points closer than the accuracy of the drawing, it may be wrong. A conflict that
  depends on their order should mention that they are close.
- Everything assumes rounding to the nearest place, which is not verified for Civil 3D.
