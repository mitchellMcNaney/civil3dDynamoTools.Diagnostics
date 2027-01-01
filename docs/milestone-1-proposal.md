# Milestone 1 design: dimension arithmetic engine

**Status: revision 6. Approved in principle.** Steps 1 to 5 are accepted. Production finds the
comparisons on a line and has them evaluated. **It judges a line, but cannot pass one yet:** that needs step 6B. See
[section 14](#14-steps-and-acceptance).

The engine takes the displayed dimensions along one straight line, finds every meaningful comparison, does the
arithmetic exactly, and reports differences and gaps. It has no Autodesk or Dynamo references and reads no drawings
or text. Deciding what each label measures is Milestone 2's job, and the engine can be told that the answer is unknown.

The expected results are in [milestone-1-reference-cases.md](milestone-1-reference-cases.md).

**Changed in revision 2:** the comparison algorithm and its proof (sections 3 to 5), what completeness means (section 6),
how findings are grouped (section 7), deterministic severity only (section 8), separate coverage and confidence
(section 9), and an exhaustive reference implementation for testing (section 11).

**Changed in revision 6:** the comparison finder is [described as built](#the-finder-as-implemented), with its differences from the
earlier text. Labels with assumed extents can never change an [established result](#assumed-extents-in-the-search).

**Changed in revision 5:** differences that rely on an [assumed extent](#assumed-extents) are at most a Warning, assumed
extents cannot complete the coverage (section 9), and the [arithmetic](#the-arithmetic-as-implemented) is described as built.

**Changed in revision 4:**

- **A second kind of false pass** (case 59): all labels agree with their counterparts, but do not fit into each other. A new
  step 6B checks whether all labels can be right at once. It has [its own design](milestone-1-consistency-design.md).
- What must stay the same between equivalent results, and what may differ (section 7).
- An independent experiment supports the start rule (section 5).
- Decisions on precision and assumed labels are confirmed (section 15).

**Changed in revision 3:** the five approved decisions are included ([section 15](#15-decisions)). Working through them
also showed three things:

- **Coverage could give a false pass.** Labels can all be compared while a relationship that needs subtraction stays
  unchecked. Full coverage now rules that out (section 9, case 58).
- **Severity can be understated.** Several Warnings can stand in for a direct comparison that would be High (section 8,
  case 56). Step 6B resolves it.
- **Values that differ at different precision** need their own word, *disputed*, because they block larger comparisons
  without being a High contradiction (section 4).

**Checked so far:** the arithmetic of the examples, and the independence of the comparisons in cases 41, 49 and 52, by
separate calculation. Since step 3, the *rules* (which comparisons are allowed, their arithmetic, and coverage) have been
run on all reference cases, and since step 4 the production arithmetic agrees with them. Since step 5, the *algorithm* that
chooses a short list has been compared with the complete list [in every stretch of every generated line](testing.md#comparison-finder).

## 1. Structure and models

| Project | Contents |
| --- | --- |
| `src/CivilDynamoTools.QA.Core` (`net10.0`) | Models, arithmetic, comparison finder, coverage |
| `tests/CivilDynamoTools.QA.Core.Tests` | Reference cases, exhaustive reference implementation, property and stress tests |

Existing projects do not change. Test packages come from the local cache. All models are immutable.

| Model | Holds |
| --- | --- |
| `DisplayedValue` | Exact `decimal`, decimals shown, unit, original text, and its origin (typed or evaluated text). It cannot be created from a `double`, so a measured length cannot get in by accident |
| `LinePoint` | Identity and station. The station is used only to check the order and to notice points that are very close |
| `Extent` | *Established* or *assumed*, with two points and how they were found, or *unknown*, with a reason. It has no direction |
| `Anchor` | The piece of line the label is attached to. Evidence only, never turned into an extent |
| `SourceId` | Drawing, object and component. An object handle alone is not unique across drawings |
| `Dimension` | Source, measured value, (P) value as context, extent, anchor, side (A, B or unknown), and whether "measured" was marked or inferred |
| `DimensionedLine` | Ordered points, dimensions, annotations that could not be used, and repeated or conflicting source records |
| `Comparison` | Two or more routes with the same ends, and either the arithmetic or the reason it is unresolved |
| `LineAssessment` | Coverage, relationships, differences, what limits them, and the reservations. It alone decides "agrees without reservation", and never does so before step 6B |

`LineReview` holds the assessment with the issues and suggested review locations (section 7), what is unresolved, and what agrees.

Three things are never mixed up:

- **Connected:** two dimensions refer to the same point identity.
- **Suspiciously close:** two points are within 0.05 ft ([configurable](milestone-1-step-6-design.md#settings)). This only adds a note. It never merges points,
  removes short segments or affects arithmetic.
- **Equal:** two displayed totals are exactly the same.

## 2. Input checks

**A mistake by the calling code is rejected with an exception. A defect in the drawing is kept and reported.** One bad label
must never cost the review of the whole line, and bad code must never look like a drafting error.

| Rejected: the caller must fix it | Kept as evidence |
| --- | --- |
| Missing required data, undefined categories | A label whose extent is unknown, with the reason |
| Points out of order, or a repeated point identity | Points that are very close, or at the same station |
| An extent or anchor that refers to a point not on the line | Labels with contradicting values |
| An extent with no length | A label with only a (P) value |
| More digits than the stated precision. It is never rounded to fit | Labels in different units on one line |
| Negative, infinite or out-of-range numbers | Text that could not be used, with the reason |
| A source listed both as a dimension and as unusable | A displayed 0.00 |

**Repeated source records** are in between. They come from extraction, not from the drawing, but one of them should not stop
the line:

- The same source with the same content is used once, and noted.
- The same source with different content is set aside. All versions are kept, and none is used, because nothing shows which
  one is right.

Two *different* labels with conflicting values are never treated this way. Both stay in use.

Supported ranges: up to 8 decimals, and lengths and stations up to 1,000,000,000. Totals then stay exact in `decimal`.

## 3. What was wrong with revision 1

*Kept permanently as the reason for the current design.* An independent review supplied a counterexample, now case 41. It is
**valid**: the rule missed the discrepancy, and the completeness proof was **incorrect**.

Revision 1 compared two dimensions ending at a point only from the *last* common start. In case 41:

| At point 4, dimensions 2–4 and 3–4 | Totals | Revision 1 |
| --- | --- | --- |
| From point 1 | 150.00 and 150.00 | Compared. Agrees |
| From point 0 | 200.00 and 200.01 | **Never compared** |

Step 2 of the proof said that each comparison starts "at a point that can be reached from *u*". Nothing in the rule
ensured that. "Last" refers to position along the line, but the proof needed a chain of dimensions from point 0 to
point 1, and there is none. So yes, it confused physical order with reachability.

Points 0 and 1 are both valid starts and neither leads to the other. There can be any number of such starts, and each can
need its own comparison.

I found two more gaps:

- **The proof ignored the rules.** It combined routes freely, although mixed sides, assumed extents and contradictions
  restrict which routes may be used.
- **Two overalls could be hidden from each other.** If both sides have complete lots and their overalls read 225.01 and
  225.02, that contradiction followed from other comparisons and was not listed. It would have appeared only as a
  Warning, not High. Identical extents are now always compared directly (case 54).

**The smallest correction** is to replace "the last common start" with "every common start that does not lead to one
already used". That alone repairs the proof when all routes are allowed. The version below also builds in the rules about
sides, which makes it easier to explain and to test.

## 4. Revised algorithm

A **route** is a chain of dimensions, each starting where the previous one ends. A comparison is two routes with the same
start and end. Values are not looked at until the comparisons have been chosen.

**Which routes may be used**

| Route | Allowed when |
| --- | --- |
| Single side | All dimensions are on side A, or all on side B. Assumed extents are allowed |
| One dimension | Always, including when its side is unknown |
| Mixed | Anything else. Every dimension in **both** routes of the comparison must be established |

A dimension is **disputed** if its own side shows a different value for the same extent, at any precision. In a mixed
comparison it is also disputed if another side does. Using one would mean choosing between values, so steps 2 to 4 leave
disputed dimensions out, and step 5 brings them back. Every High contradiction (section 8) between labels on one side is a
dispute, but a dispute can also be a Warning: 225.0 against 225.01.

**Steps**

1. **Same extent.** Compare all dimensions with the same established extent, on any side, as one group. If some extents are
   assumed, a second comparison covers the pairs that involve them, so they cannot change the first one. From here on, equal values
   on the same extent and side count as one dimension, with the finest precision shown
   ([why](#equal-values-with-different-precision)).
2. **Each side alone.** Apply the start rule below to side A, then to side B. This finds overalls against subtotals and
   subtotals against lots. A side is always checked against its own labels, even if the result also follows from others.
3. **Side against side.** For each stretch that both sides cover from end to end, compare the two, unless both sides
   also meet at a point in between. Then the shorter stretches are compared instead. A dimension of unknown side is
   compared with a side that covers its extent.
4. **Mixed.** Apply the start rule to all established dimensions together. Links from steps 1 to 3 still count, provided
   they use only dimensions that are allowed here. So a mixed comparison appears only where single sides leave something
   unchecked.
5. **Unresolved.** Repeat steps 2 to 4 with the disputed dimensions included. Existing links still count. Anything
   new needs a disputed value, so it is listed as unresolved. What already follows from evaluated comparisons in the
   same stretch is **not** listed: in case 10, the two contradictions give the result of every mixed comparison.

**The start rule**

> At each point, go through the possible starts from nearest to farthest. Take the dimensions ending at the point that
> this start can reach. Two of them are already linked if they were compared from a start that **this start can reach**.
> If separate sets remain, compare one dimension from each set, starting here.

When several routes would do, the fewest dimensions wins, then a fixed order. The line is first turned to run from the end
point with the lower identity, so a reversed line gives the same result.

**Case 41.** At step 3, the stretches 0–4 and 1–4 are both covered from end to end by both sides, with no shared point in
between. Both are compared, and 0–4 gives the 0.01 difference. If all six dimensions are on one side, the start rule gives
the same: at point 4 it compares from start 1, then from start 0, because 0 cannot reach 1.

### The finder as implemented

`ComparisonFinder.Find(line)` in `src/CivilDynamoTools.QA.Core/Discovery` returns a `ComparisonSearch`: the comparisons with their
results, the labels that were not compared, and the relationships that nothing checks, with the reason. It is **not** a result
for the line, and it does not say "pass".

| File | Answers |
| --- | --- |
| `ComparisonFinder` | What is done with the line as a whole: direction, one search per unit, established labels first |
| `UnitSearch` | In which order the steps above run, and what is already known |
| `SelectionRules` | Which chains to compare: the start rule, side against side, a label of unknown side |
| `Network`, `ChainTree` | Which labels meet at a point, and the best chain between two points |
| `ChainLength` | Which labels count as one length, and whether it is disputed |
| `KnownRelations` | Whether one comparison follows from others, exactly |
| `LabelLoops` | Which labels nothing else describes, and how many relationships exist |
| `SearchLimits` | When to stop |

**What decides between chains.** Fewest assumed extents, then fewest disputed ones, then fewest labels, then a fixed order.
Displayed values are read in one place only, to find out whether labels *of the same extent* differ. That decides which
chains need a choice (step 5 above). No other value has any influence, and a test changes all of them to show it.

**Differences from the text above** (accepted)

| Difference | Why |
| --- | --- |
| Whether an unresolved comparison already follows from others is calculated, not taken from the links | The links alone listed comparisons as unresolved although their result was known |
| From each start, the search ends at the first point that every chain passes | Everything beyond it was found from that point. Without this, 1,000 places with two ways around took 25 times as long |
| All parts were tested together, not one after the other | They share the network and the links, so a part alone has no separate result. The checks for each part still ran separately |

**It lists some comparisons that follow from others**, about 5% on the five-point layouts. The start rule compares from a start
whenever *that start* leads to nothing that settles it, although a combination of other starts might. The mixed step also cannot
use links through a length on which the sides differ. Such a comparison is correct and hides nothing. Removing it would need the
exact calculation at every step, and would sometimes remove the only High one. With errors of 0.01, that is so on 334 of the
59,049 five-point layouts. **Decided: they are kept**, because they help a reviewer. They do not make sure that every High one is
listed. That is [step 6B](milestone-1-consistency-design.md#required-no-hidden-high).

#### Assumed extents in the search

The search runs twice: first as if labels with assumed extents did not exist, then with them. The second run only adds. So removing
every assumed label leaves the established comparisons exactly as they were: same routes, evidence, numbers, severity and
confidence. A test checks that on every line.

- **One group for established and assumed labels was tried and rejected.** A comparison has one confidence. An assumed label would
  have lowered an agreement between established ones to low confidence. There are now two comparisons, and the second says that
  it leaves out the established pairs.
- **An established question stays open.** A1 shows 50.00 and 50.02, B2 shows 60.00, and B1–2 shows 110.00, so A1 + B2 against B1–2
  is unresolved. An assumed 50.00 on B1 would give the answer by arithmetic. The comparison is still listed as unresolved,
  because removing the assumption would bring it back. The reference implementation follows the same rule since this step.

## 5. Proof

**Claim.** For any stretch of the line, the difference of every allowed comparison in that stretch can be calculated from
the differences of the listed comparisons *inside the same stretch*.

**Start rule.** Take two routes from *u* to *v*, with last dimensions *e* and *f*. Assume the claim for routes ending
before *v*.

1. After start *u* is handled, *e* and *f* are linked through a series of comparisons. Each begins at *u* or at a point
   *m* that *u* can reach. The rule itself guarantees this now.
2. Put a route from *u* to *m* in front of both halves of each comparison. Its difference does not change.
3. The two routes, and any two neighbors in the series, now differ only in how they get from *u* to the start of the same
   last dimension. Those parts end before *v*, so the assumption covers them.
4. Adding everything up gives the difference between the two routes. Every comparison used lies between *u* and *v*.

**Side against side.** If the two sides share a point between *u* and *v*, split there and treat each part separately.
Otherwise the stretch was compared directly, and any other route on the same side is covered by the start rule. That holds only
if the comparison used no disputed dimension. If it did, knowing its result says nothing about the undisputed routes of that side,
so they still have to be compared. The first version of the finder missed that condition
([the defect](testing.md#the-defect-in-the-finder)).

**Mixed.** The start rule applies again. Links carried over from steps 1 to 3 are comparisons whose differences are
already known, between routes that are also allowed here. Without that condition the proof would fail: a link that relies
on an assumed or disputed dimension could not be extended by a mixed route.

**Unresolved.** The same argument with disputed dimensions included shows that nothing is left out silently.

**What the proof does not cover:** relationships that need subtraction (section 9), and the severity of comparisons that
are not listed (section 8).

**Independent evidence.** A reviewer compared the start rule with a full enumeration on all 1,024 single-side layouts of five
points, in all 10,240 stretches. There was no difference. That supports the start rule on one side. It says nothing about two
sides, mixed chains, disputes, assumed extents, unknown sides, several labels on one extent, longer lines, or severity. Except for
severity, step 5 has [since tested these too](testing.md#comparison-finder), longer lines only as a sample.

## 6. What "complete" means

| Level | Meaning | This design |
| --- | --- | --- |
| A | At least one discrepancy is detected | Guaranteed |
| B | Every independent inconsistency is detected | Guaranteed, as defined below |
| C | Every possible comparison is reported | No. The number of routes grows exponentially |
| D | A reviewer can identify everything that needs action | The goal, defined below |

**B needs a careful definition.** Arithmetic cannot count wrong labels. Two failing comparisons that share a subtotal can
mean one wrong subtotal or two other wrong labels. What can be guaranteed is stronger than counting:

> **Same information.** Any set of corrections that makes every *listed* comparison agree also makes every *allowed*
> comparison agree, and the other way around.

**D adds three requirements:**

1. **Local.** The same holds within every stretch, so a discrepancy always shows in the smallest stretch that contains
   it, and not only as part of a larger one.
2. **Nothing dropped.** Every failing or unresolved comparison that is found is reported. Grouping never removes one.
3. **Every label is accounted for:** compared, unresolved, or unused with a reason.

Listing only the mathematical minimum is not enough. Identical extents are always compared directly, and each side is always
checked against itself, even where the result follows from others. Those are the comparisons a reviewer looks for.

**Which of several equal choices is listed can differ.** In case 49, the overall can be compared with either of two mixed
routes. One differs by 0.09 and the other by nothing, but together with the comparison of the two routes they say the same.
The reference data marks such comparisons, so a test never insists on an arbitrary choice.

### What rank does and does not show

The *rank* of a set of comparisons is the number of independent ones among them (section 11). Equal rank in every stretch
proves "same information", because every listed comparison is also an allowed one. It proves nothing about:

| Not shown by rank | Because | Covered by |
| --- | --- | --- |
| Severity | It depends on how many labels, and which precision, a comparison uses | Step 6B, for the line as a whole |
| Confidence | It depends on the labels chosen | Each comparison derives its own |
| Coverage | A label can be compared while something else stays unchecked | The closed loop count, and step 6B |
| Usefulness | A long way around can say the same as a direct comparison | Identical extents and each side alone are always compared |

## 7. From comparisons to findings

Three separate parts: **find** the comparisons (positions only), **evaluate** them (values only), and **group** the results
for the reader.

Failing comparisons that share a label form one **issue**. **Established comparisons are grouped first, as if assumed labels did not
exist.** Those that rely on an assumed extent form issues of their own, and only refer to established ones with which they share a label.
So a guess never changes an established issue or its suggested review locations ([why](milestone-1-step-6-design.md#issues-and-the-question-from-case-69)).

An issue lists all its comparisons, smallest stretch first. It
also gives **suggested review locations**: each label whose correction alone would make all comparisons in the issue agree
without disturbing any other. For example: "Suggested review location: this dimension participates in two inconsistent
comparisons."

- It is a suspicion, never a confirmed error, and says nothing about how the error came about. Confirming it needs
  geometry (Milestone 3).
- It gives names only, never a corrected value, and is never used to choose a route.
- It follows only from the relationships. A label is never suspected because its number looks unusual.
- All contributing labels stay listed as evidence, whatever the severity.
- There can be none, one or several. In case 4 it is all five labels. It helps most when several comparisons fail.
- It is given only for issues with a High finding. With rounding differences, every label may be right.
- Only established comparisons count, for and against a label.
- On a line with one established issue, the answer does not depend on which comparisons were listed.

**What stays the same whichever equivalent comparisons are listed**

In case 49, one valid list has two failing comparisons, and another has one that fails and one that agrees. In case 64a, one
has two Warnings, and another a Warning and a High. The facts must not depend on that choice:

| Must be the same | Why it is |
| --- | --- |
| Whether each stretch contains a difference, and so the smallest stretches that do | Same information in every stretch |
| Which labels are compared, unresolved or unchecked, and the coverage | Defined by *all* allowed comparisons, not the listed ones |
| Contradictions and other identical extents | Always listed |
| Each side checked against itself | Always listed |
| That a line with a difference never passes | Follows from the first row |
| Whether all labels can be right at once, and so the severity of the line | Step 6B does not use the list at all |

**May differ:** which of the equivalent routes is shown, how many comparisons fail, the difference and severity of each one,
and how they are grouped into issues. A suggested review location is guaranteed to be the same only on a line with one established issue.

The production engine always makes the same choice for the same line: fewest labels, then a fixed order. Tests compare
facts, not routes.

| Situation | Found internally | Shown to the technician |
| --- | --- | --- |
| One wrong subtotal (case 50) | Fails against its lots, and in the overall | One issue, two comparisons, that subtotal named |
| Two unrelated wrong lots (case 9 without its wrong overall) | Each fails in its own subtotal | Two issues |
| Several failures ending at one point (case 49) | Each compared separately | One issue if they share a label |
| Errors that cancel (case 8) | Two subtotals fail, the overall agrees | Two issues, and the agreement is not used against them |
| Contradiction inside a chain (case 42) | Contradiction, and a blocked overall | One High finding, and the overall listed as unresolved because of it |
| Disconnected groups (case 43) | Each evaluated alone | Results for each, and the gap between them |
| Starts that do not lead to each other (case 41) | One comparison per start | Only the failing one is a finding. Both are in the details |

**What arithmetic cannot find:** two errors that cancel in every allowed comparison, a wrong value with nothing to compare
it with, and which label is wrong. Checking against geometry in Milestone 3 addresses these.

## 8. Rounding and severity

For a comparison, with *u* the last displayed place of each value:

```text
limit = half the sum of u over every value on both sides
```

**Assumptions**

1. Both routes have the same true length, from the same geometry, in the same units.
2. Every value is its own true length rounded to the **nearest** last displayed place.
3. Midpoints are all rounded in the same direction.

Each error is then more than −*u*/2 and at most +*u*/2, so the difference is always **strictly less** than the limit. In the
other direction, any smaller difference can be produced by rounding, so for a single comparison the limit is exact.

| Midpoint rule | Can the difference equal the limit? |
| --- | --- |
| Half up, or half away from zero. The same for positive lengths | No |
| Half to even | Yes. Three lots of 33.335 show 33.34 and add up to 100.02. The overall, 100.005, shows 100.00. Limit 0.02 |
| Labels that use different rules | Yes. 60.005 can show as 60.01 on one label and 60.00 on another |

Civil 3D's rule is **not verified**. A difference exactly at the limit is therefore reported as uncertain.

Assumption 2 may fail too. From general knowledge, not checked here, label styles can also round up, round down or
truncate. A value can then be off by almost a whole unit, and this limit does not apply. Milestone 2 should read that
setting.

**Severity, first match wins**

| Situation | Severity |
| --- | --- |
| **Contradiction:** same established extent, unit and precision, different measured values | **High**, even for 0.01 |
| Difference is zero | None. Informational if the same extent is shown with different precision |
| Difference below the limit | Warning: compatible with rounding |
| Difference exactly at the limit | Warning: depends on how midpoints are rounded |
| Difference above the limit, and it relies on an assumed extent | Warning: [see below](#assumed-extents) |
| Difference above the limit | High: not explained by rounding to the nearest place |

- **The first row is an explicit engineering requirement**, not a result of the mathematics. 60.01 against 60.02 is exactly
  at the limit, so the midpoint rule alone would make it a Warning. The first row wins. It does not apply to (P) against
  (M), to different precision or units, or to assumed extents.
- "Compatible with rounding" never means "caused by rounding".
- A group with more than two values shows all of them. Its severity is that of its most serious pair. It is a contradiction
  if *any* pair is one, even if another pair is further off: 60.01, 60.02 and 60.5.

### Assumed extents

A wrong assumption explains a difference at least as well as a wrong label. So a difference that relies on an assumed extent
is **at most a Warning, with low confidence, whatever its size**. The facts stay: 0.01 is "compatible with rounding" and 50.00
is "not explained by rounding", each with its difference and limit. A flag says that the assumption limited the severity.

- An assumed label never lowers a High between established labels, not even in the same group (case 68b).
- Assumed labels on one side and extent are compared with each other. If they differ, a larger comparison that needs one is
  unresolved (case 68d).
- They never take the place of an established label on the same side, take part in mixed comparisons, complete the coverage or
  support an adjustment.

### The arithmetic as implemented

`ComparisonArithmetic.Evaluate(line, routes)` in `src/CivilDynamoTools.QA.Core/Arithmetic` takes routes chosen by something
else, and returns a `Comparison`.

| Answer | When |
| --- | --- |
| `ArithmeticResult` | The comparison was made: signed difference, limit, outcome, severity, and the labels behind them |
| `UnresolvedResult` | It would need a choice between different values, which are all named |
| Exception | The rules forbid it whatever the labels show. A mistake by the calling code |

- **Sign:** first route minus second, so positive means that the first shows more. In a group of more than two labels it is the
  first label of the deciding pair minus the second, in order of source, so the input order does not matter. Swapping two
  routes changes only the sign.
- **Exact:** displayed values are added as decimals. Nothing is rounded, and there is no tolerance. The limit needs one decimal
  more than the values. The supported range is far too small to round or overflow, even with two billion labels.
- **Repeated evidence:** a chain comparison may not contain two labels for the same length on the same side. They would cancel in
  the difference, but both would raise the limit. The caller compares the rest without them.
- **Finest precision:** if other labels on the same side show an equal value, the finest precision counts, whichever was supplied.
  The others are listed in `AlsoShownBy`.
- **Groups:** the pair that decides comes first in `Pairs`, followed by the most serious pair of every other kind:
  contradiction, other established labels, assumed. So one never hides another.

### Equal values with different precision

Two labels on the same side and established extent show 50.0 and 50.00. Both are kept, and the difference in precision is
Informational. In a larger comparison the length is counted once, with the **finest** precision shown.

This discards nothing. Under the assumptions above, 50.0 says that the true length is between 49.95 and 50.05, and 50.00
says that it is between 49.995 and 50.005. If both labels are right, both ranges hold. Because the values are equal, the
finer range always lies inside the coarser one, so the coarser label adds no information. Using the coarser one would
ignore something the drawing does say.

**Limits of this rule**

- It applies to labels on the *same side*. Across sides, each keeps its own label, because "side A agrees with itself" must
  not depend on side B. Step 6B uses all of them together.
- Only established extents count. An assumed label never replaces an established one. If all labels on that side and extent
  are assumed, the same rules apply among them.
- It holds for rounding to the nearest place. If labels can be rounded up, down or truncated, the ranges need not lie inside
  each other, and the overlap of all ranges must be used instead.

It matters in case 55a: a difference of 0.04 is above the limit of 0.015 with 50.00, but would be below 0.06 with 50.0.

This needs *equal* values on *established* extents. 50.0 and 50.01 are disputed, even though a true length could satisfy
both, because the engine would have to decide which number to add (case 55b).

### One comparison at a time is not the whole line

**A comparison that is compatible with rounding does not show that the line is.** In case 51, side A shows 50.00 and 50.00.
Side B shows 24.99, 25.00 and an overall of 100.01.

| | What rounding needs |
| --- | --- |
| Each alone | 24.994 + 25.003 = 49.997 shows 24.99, 25.00 and 50.00. And 50.004 + 50.004 = 100.008 shows 50.00, 50.00 and 100.01. Both work |
| Lots 24.99 and 25.00 | The first 50 ft is **less than** 50.000 (24.995 + 25.005) |
| Overall 100.01, second half 50.00 | The first 50 ft is **more than** 50.000 (100.005 − 50.005) |

Both cannot be true, so under these assumptions at least one label is not its own length rounded to the nearest place. Case 51 is a very tight
example: it would just be possible if some labels rounded midpoints up and others down. Case 56 is impossible by any
midpoint rule.

**The local comparisons report two Warnings and do not notice.** The wording must therefore never suggest more than "this
comparison, by itself, is compatible with rounding".

**Case 56 shows that this also affects severity.** Lots of 10.00 are followed by running totals of 20.01, 30.02 and 40.03,
all on one side. Each step is off by 0.01 and is a Warning. The four lots against 40.03 differ by 0.03, above the limit of
0.025, so that comparison would be High. It follows from the other three, so it is not listed.

**Case 59 is worse: everything agrees, and the line is still impossible.** A part shows a greater length than the whole.

[Step 6B](milestone-1-consistency-design.md) resolves all three. It checks whether all labels of the line can be right at once,
using their rounding intervals and the order of the points.

**Long chains.** The limit grows with the number of values, so it proves less on long lines. Every arithmetic finding
therefore shows the difference, the limit and the number of values, for example "0.05 of a possible 0.065, 13 values".
That is enough for now, because a reviewer can judge how unusual it is.

**Deferred: statistical severity.** Revision 1 proposed a second test, `difference² ≤ 0.75 × sum of (count × u)²`. It is not
used: equal displayed values do not show equal rounding errors (case 44), and real lot lengths are not independent random
numbers. Actual geometry in Milestone 3 is better evidence. Reconsider this only if that proves insufficient.

## 9. Coverage and confidence

These are separate results. No single status covers them all.

**For each comparison**

| Field | Values |
| --- | --- |
| Evaluation | Evaluated, or unresolved with the disputed labels named |
| Arithmetic | Agrees, compatible with rounding, midpoint uncertain, or not explained by rounding. Only if evaluated |
| Confidence | Normal, or low if any extent is assumed |
| Not adjustable because | Assumed extent, contradiction, unresolved, or unknown side |

The last field can only rule an adjustment **out**. An empty list does not mean that adjusting is allowed. Milestone 6
decides that, together with the protection rules.

**For each line**

| Field | Values |
| --- | --- |
| Evaluation coverage | **Full:** every annotation was usable, every dimension was compared, nothing is unresolved, every stretch is dimensioned, no relationship is left that needs subtraction, and all of this holds without the assumed extents. **Partial** otherwise. **None** if nothing was compared |
| Relationships | Established, or includes assumed |
| Differences | Found, none found, or not tested |
| Agrees without reservation | Yes only if coverage is full, all relationships are established, no differences were found, no points are suspiciously close, **and all labels can be right at once** (step 6B) |

Only the last field may be shown as a successful check. A caller cannot get "yes" without all the conditions, and otherwise
gets the reasons.

**The subtraction condition prevents a false pass.** In case 58 both sides show the four labels of case 53, so every label
agrees with its counterpart. But 0–2 plus 1–3 minus 1–2 is 185.01, and 0–3 says 190.01. Without this condition the line
would pass. The test is exact: the number of independent closed loops (labels − points used + connected groups) must equal
the number of independent comparisons.

**An assumed extent cannot complete the coverage.** In case 31 the lots are compared only with an assumed overall, so coverage is
partial. In case 57 the established labels are complete on their own, so an extra assumed label does no harm. It still
prevents "agrees without reservation".

**Not evaluated**

| Situation | Reported as |
| --- | --- |
| Part of a whole has no dimension | The missing stretch, and the whole |
| Parts overlap, or do not meet | The dimensions involved |
| The relationship needs subtraction | Unsupported, with the dimensions involved |
| A mixed comparison would need an assumed extent | The dimensions involved |
| Something is checked only by relying on an assumed extent | The assumed dimensions |
| Conflicting records for one source | The source |
| Unknown extent | Unused, with its reason |
| Only a (P) value | Unused. A coverage limitation, unless a measured value has the same **established** extent (case 72) |
| Different units | Each unit is compared with itself, never converted or combined. Coverage is never full on such a line (case 67) |
| Resource limit reached | Partial coverage, naming the limit |

## 10. Identity and order

- A finding is identified by its kind, line, start and end points, and sources. **Values are left out**, so the same problem
  keeps its identity after an edit.
- Order: severity, line, start, end, kind, then first source. Text is compared by character code, so regional settings
  have no effect.

## 11. Exhaustive reference implementation

It lives permanently in the test project. It is slow and simple on purpose, for lines of up to about 8 points and 14
dimensions. It shares only the input models with the engine, no selection or eligibility code.

**Implemented** in `tests/CivilDynamoTools.QA.Core.Tests/Reference`. What it showed, and its limits, are in
[testing.md](testing.md#exhaustive-reference-implementation).

**How it works:** list every route between every two points by plain recursion. Pair up all routes with the same ends. Keep
the pairs that the written rules allow, and mark those that need a disputed value.

**How a short report is compared with a complete list.** Write each comparison as a row of numbers: +1 for each dimension
on the left, −1 for each on the right. The *rank* of a set of rows is the number of independent ones. If the engine's rows
are among the allowed rows and have the same rank, they carry the same information, however they are presented. This uses
exact integers, and it does not depend on the values.

| Check | How |
| --- | --- |
| Nothing false | Every engine comparison is in the allowed list, with the same totals |
| Nothing lost | For **every stretch**, the engine's rank equals the complete rank |
| Discrepancies are shown where they occur | If any allowed comparison inside a stretch fails, a listed one inside that stretch fails |
| Identical extents | Every pair with the same extent is covered by one group |
| Each side against itself | "Nothing lost" also holds for side A alone and side B alone |
| Disputes | No evaluated comparison with more than one label per route uses a disputed value. With the unresolved ones added, the rank equals that of all pairs, blocked ones included |
| Mixed, assumed and unknown | Follows from "nothing false", because this code applies the rules separately |
| Coverage | A dimension is "compared" exactly when it appears in some allowed, evaluated comparison. "Full" requires that the rank equals the number of closed loops |
| Suggested review locations | On lines with one issue, the same answer from the complete list |
| Understated severity | Lines where an allowed comparison is more severe than every listed one are counted and reported (case 56) |
| Disconnected groups | Checking the line gives the same result as checking each group alone |
| Order and direction | Identical results after shuffling and reversing |

Unnecessary comparisons are counted and reported, not treated as failures.

**Generated lines**

- **Every layout under stated restrictions.** Five points have 10 possible extents. With no dimension, one on A or one on
  B for each, that is 3¹⁰ = 59,049 lines. Case 41 is one of them. Four points have 6 extents. With none, A, B or both for
  each, that is 4⁶ = 4,096. These leave out unknown sides, assumed extents, several labels on one side and extent, and
  longer lines. Passing them all is strong evidence, **not a general proof**. More in [testing.md](testing.md).
- **Random lines** of 6 to 8 points with contradictions, unknown sides and assumed extents. Seeds are fixed, and a failure
  prints its seed.
- **Reduced failures:** remove dimensions, then points, one at a time while the failure remains. Print the smallest line in
  the notation of the reference cases.

**Independent of both:** the hand-calculated reference cases check the reference implementation first, then the engine.
Large lines cannot be checked exhaustively. For those, a second simple check adds up from each start point and confirms
that every dimension it can reach fits, one side at a time.

**Deliberate faults.** These are permanent tests of the reference implementation. Production has
[its own list](testing.md#deliberate-mistakes-in-production):

- use only the last common start (the revision 1 error)
- treat an earlier point as if it always leads to a later one
- stop at the first agreeing route
- remove the gap check
- add duplicates twice
- use (P) when (M) is missing
- choose the first of two contradicting values
- allow assumed extents in mixed comparisons
- treat the limit as compatible without the midpoint note
- report full coverage when a relationship still needs subtraction

## 12. Complexity and performance

*P* is the number of points, *D* the number of dimensions and *C* the number of listed comparisons, all for one line.

| | Worst case |
| --- | --- |
| Time | About *P* × (*D* + *C*), plus *P*³ / 64 for step 3 |
| Memory | About *P*² bits for reachability, plus the listed comparisons |
| Comparisons | At most one per start, end point and extra dimension ending there. In practice far fewer |

Revision 1 could stop at one start per pair. Checking all starts adds up to a factor of *P* on unusual lines and almost
nothing on ordinary ones. Routes are never listed exhaustively.

**"Fewer comparisons than dimensions" is no longer a general claim.** It can be proved if, on each side, the points leading
to any given point form a single chain, and no mixed comparisons are needed. Repeated comparisons of identical extents are
not counted. Rows of adjoining lots with nested subtotals and overalls meet this. Overlapping dimensions may not.

| Stress case | Dimensions | Expected comparisons |
| --- | --- | --- |
| Ordinary: 2,000 lines of 10 lots and an overall | 22,000 | 2,000 |
| Long: 1,000 lots and an overall | 1,001 | 1 |
| Dense: 60 points, every extent on one side | 1,770 | 1,711, with 2⁵⁸ routes from end to end |
| Dense on both sides | 3,540 | 5,192: 1,770 identical extents and 1,711 on each side |
| Starts that do not lead to each other: 30 starts and 30 ends, all through the same two points, on one side | 120 | 900, of which 59 are independent |
| Duplicates: 10,000 labels on one extent | 10,000 | 1 group, found without comparing 49,995,000 pairs |

The fifth case shows the cost of the correction: more comparisons than dimensions. It is artificial. If one label is wrong
there, 30 comparisons fail and form one issue.

**Measured in step 5:** all of these give exactly the expected number, each within two seconds. [The measurements](testing.md#time)
include harder lines. Two shapes were much too slow at first, and the design had not foreseen either: many places with two ways
around, and many totals that *end* at the same point. Both are fixed without changing any result.

**Limits per line:** 100,000 comparisons considered, 10,000,000 labels in their chains, and 20,000 points. No realistic line comes
near them. When one is reached, the search stops, keeps what it found, and says that it is incomplete. Established labels are
searched first, so assumed ones never use up the limit.

**Large groups without comparing every pair.** The limit for two labels depends only on their precisions. So for each
precision, only the smallest and the largest value matter:

- There is a contradiction exactly when some precision has a smallest value below its largest.
- For two precisions, the largest difference is between the smallest value of one and the largest of the other. If that
  pair is within the limit, all are.

With 9 precisions, each established or assumed, there are at most 18 classes, whatever the number of labels. One pass finds the
values, and every label stays listed as evidence. **Implemented in step 4.** It gives the same result as comparing every pair
in [all small groups tested](testing.md#production-arithmetic).

## 13. Other counterexamples considered

| Situation | Result |
| --- | --- |
| Starts that do not lead to each other, on one side, two sides or unknown sides | Fixed. Cases 41a to 41c |
| Groups with no shared points, side by side or overlapping | Evaluated separately. Case 43 |
| Several mixed routes with different totals | Compared with each other first, so none is chosen for convenience. Case 49 |
| A complete side exists, but leaves a dimension on the other side unchecked | A mixed comparison is needed. Case 52, decision 1 |
| Overlapping dimensions that can be checked only by **subtracting**: 0–2 + 1–3 − 1–2 = 0–3 | Deferred, and listed as unsupported. Case 53, decision 4 |
| The same, with every label also shown on the other side | Every label agrees with its counterpart, but coverage stays partial. Case 58 |
| Three small steps in the same direction | Reported, but only as Warnings. Case 56, resolved by step 6B |
| Labels that agree in pairs but do not fit into each other | Everything agrees. Cases 59a to 59d, resolved by step 6B |

## 14. Steps and acceptance

| Step | Work | Accepted when | State |
| --- | --- | --- | --- |
| 1 | Projects, models, input checks | Bad input is rejected with a reason. No Autodesk reference. No way from `double` to a displayed value | Accepted |
| 2 | All reference cases as data | The user has reviewed them. Not reported as passing | Accepted |
| 3 | Exhaustive reference implementation, in the test project | It agrees with the hand-calculated cases. **The user has reviewed it before the engine is written** | Accepted |
| 4 | Arithmetic, rounding, severity | Section 8 results for comparisons entered by hand | Accepted |
| 5 | Comparison finder: same extent, one side, two sides, mixed, unresolved | It passes "nothing false" and "nothing lost" on all generated lines, and finds what the hand-calculated cases list | Accepted |
| 6 | [Coverage, confidence, issues, order](milestone-1-step-6-design.md) | All reference cases pass, except for consistency | Accepted |
| 6B | [Whether all labels can be right at once](milestone-1-consistency-design.md) | Its own acceptance list. Only now can a line pass | Design only |
| 7 | Remaining deliberate faults, stress cases | Each fault is caught. Times are reported | Not authorized |

**Milestone 1 is done when** all of that holds, the existing 199 tests still pass, and there are no new warnings.

## 15. Decisions

**Confirmed by the user**

| # | Decision | Cases |
| --- | --- | --- |
| 1 | Mixed comparisons are also used when one side is complete but another dimension would stay unchecked. Extents must be established, with no gaps, overlaps, repeated labels or choice between disputed values. They are marked as mixed. Single-side comparisons are preferred when they check the same thing. Values never influence the choice | 49, 52 |
| 2 | High issues may name suggested review locations, within the limits in section 7 | 49, 50 |
| 3 | Different values on one side and extent block larger comparisons, at any precision. Other comparisons continue | 16, 20, 55b |
| 3a | Equal values with different precision count once, with the finest precision ([limits](#equal-values-with-different-precision)) | 55a |
| 3b | An assumed label never disputes, replaces or blocks an established one. They are compared with low confidence, and the line cannot pass | 57, 61 |
| 3c | A difference that relies on an assumed extent is at most a Warning, whatever its size. Its size, limit and outcome are kept | 61b, 68 |
| 3d | Assumed extents do not establish full coverage. It is full only if it would also be full without them. Full coverage alone never means a pass | 31, 46, 57, 61b, 68 |
| 3e | Several assumed labels on one side and extent are compared with each other. A group is a contradiction if any pair is one. Units are compared separately, and such a line never has full coverage | 67, 68 |
| 3f | Removing every assumed label leaves the established comparisons unchanged. Established and assumed labels may share a group only if that holds. [It does not](#assumed-extents-in-the-search), so they are separate | 57, 68b |
| 3g | Comparisons that follow from others are kept if the finder lists them | 56 |
| 4 | Relationships that need subtraction are deferred, reported as unsupported and never as passing | 53, 58 |
| 5 | The contradiction rule comes before the midpoint rule | 21a |
| 6 | Step 6B will check whether all labels of a line can be right at once. Designed now, implemented later. `LineAssessment` will then require its answer, and only "possible" allows a pass | 51, 56, 59, 62, 63 |
| 7 | Statistical severity stays deferred | 38, 39 |
| 8 | The two lines that guard the [defect found in step 5](testing.md#the-defect-in-the-finder) are cases 69 and 70. The user has checked them by hand | 69, 70 |
| 9 | The [speed and the limits](#12-complexity-and-performance) of the finder are accepted | |
| 10 | Issues have two layers. If the searches complete, assumed labels never change an established issue or its suggested review locations. Issues that depend on an assumption may refer to related established ones | 69, 71 |
| 11 | An established rounding Warning may still suppress a location. No recommendation depends on a tolerance. [Looked at again with step 6B](milestone-1-consistency-design.md#to-decide-with-step-6b-rounding-next-to-a-high-finding) | |
| 12 | The measured counterpart of a (P) label must have an established extent to satisfy the coverage | 72 |
| 13 | Unresolved and mixed comparisons that follow from others may be left out of the reasons, if everything the drafter can act on [is still named](milestone-1-step-6-design.md#why-production-names-fewer-comparisons) | |
| 14 | The distance for close points is a [setting](milestone-1-step-6-design.md#settings) in the unit of the stations, 0.05 by default | |
