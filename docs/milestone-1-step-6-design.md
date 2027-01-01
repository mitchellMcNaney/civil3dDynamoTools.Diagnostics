# Milestone 1 step 6: from comparisons to a result for the line

**Status: approved on 2026-12-31**, with [these decisions](#decisions). Step 6B is not part of this.

## What it adds

`LineReviewer.Review(line)` runs the [comparison finder](milestone-1-proposal.md#the-finder-as-implemented), which stays as it is, and
returns a `LineReview`:

| Part | Holds |
| --- | --- |
| `Assessment` | The existing `LineAssessment`: coverage with reasons, relationships, differences, close points, and the reservations |
| `Issues` | Failing comparisons, grouped, with severity, basis and suggested review locations |
| `Unresolved` | Each with the issues that hold its disputed labels ("because of") |
| `Agreements` | All other comparisons |
| `HighestListedSeverity` | Called that on purpose. It is not the severity of the line |

Issues, unresolved and agreements together must be exactly the comparisons of the finder, each once. The constructor refuses anything
else, so grouping cannot drop a finding.

New code goes into `Assessment/` (coverage, grouping, locations, order) and `Results/` (models). Step 5 code is not touched.

## Coverage

The rules are those of [section 9](milestone-1-proposal.md#9-coverage-and-confidence). Decision 3d says that coverage is full only if it
would also be full without the assumed labels. The proposal is to do literally that: if a line has assumed labels and looks full,
**search it again without them**, and apply the same rules. That needs no change to step 5.

| Reason | Read from |
| --- | --- |
| Unusable annotation, conflicting records, unknown extent, only a (P) value, different units, stretch without a label | The line |
| Nothing to compare with, needs subtraction, mixed with an assumed extent, resource limit | The finder, already there |
| Unresolved | The listed comparisons |
| Parts that overlap or do not meet | Labels that were not compared. One reason for each run of overlapping labels, not for each pair, because there can be very many pairs |
| Assumed extent | The second search. Names the assumed labels |

An incomplete search is never full, and names the limit.

## Confidence of the line

No score. The line says whether its relationships are established or include assumed ones, as section 9 already has it. Each issue has
a basis: established, or dependent on an assumption.

## Nothing can pass before step 6B

`LineAssessment` gets a list of **reservations**: coverage incomplete, differences found, assumed extents, close points, and *consistency
not checked*. "Agrees without reservation" means that the list is empty. Until step 6B the last one is **always** in it, and no argument
can remove it. Step 6B replaces it by a required argument.

- The same reservation carries the message that a High discrepancy may exist that is not listed. It is there on every line, also if
  a High one is listed, because another may be hidden (case 62).
- The list of five cases that would pass wrongly (59a to 59d, 63b) becomes the list of cases that only this reservation stops.

## Issues, and the question from case 69

**Question:** may a Warning that depends on an assumption suppress a suggested review location that comes from an established High
contradiction?

**Decided: no.** Established findings are grouped first, as if assumed ones did not exist. Findings that depend on an assumption
form issues of their own, and never join, connect or change an established one. If they share a label, they say so ("related to").
Review locations use established comparisons only.

| | A. Keep the current rule | B. Two layers (approved) | C. One issue, locations from established comparisons only |
| --- | --- | --- | --- |
| Case 69, listed choice | 2 issues, B 0–3 showing 180.80 | 2 issues, the same | 2 issues, the same |
| Case 69, other choice | 1 issue, **no location** | 2 issues, the same location | 1 issue, the same location |
| Adding an assumed label changes established findings | Yes | No | Yes: it can join two established issues into one, and then neither gets a location |
| What the drafter sees | Fewest issues. Advice can disappear because of a guess | The sure finding with its advice, and the doubtful one apart | One issue that mixes sure and doubtful evidence |
| Work | None | Small: the same grouping, run twice | Small, but needs B's grouping inside the issue to be right |
| Fits the design | Contradicts the idea of decision 3f | The same as the finder's two searches (3f), and as "an assumed label never weakens" | Partly |

**Costs of B**

- Sometimes one more issue is listed.
- An assumed comparison that agrees no longer rules a label out. So there can be more suggested labels than before, never fewer for that
  reason.
- The rule in [section 7](milestone-1-proposal.md#7-from-comparisons-to-findings) had to be changed.

**What B does not solve**

- Between *established* comparisons, the choice of routes can still change grouping and locations, as section 7 permits.
- **An established rounding Warning can suppress a location in the same way.** Lots 50.00 60.01 75.01 40.00 (225.02), overall A 225.01, overall
  B 225.11. The contradiction (0.10) is High, and the lots against A's overall (0.01) are a Warning. They share A's overall. No single
  correction makes both agree, so there is no location, although B's overall is the obvious one. This may be common, because rounding
  is the most common cause of differences.

  Decided: it stays as it is in step 6, and is [looked at again with step 6B](milestone-1-consistency-design.md#to-decide-with-step-6b-rounding-next-to-a-high-finding).
  A tolerant rule would depend on the limits, and so on which comparisons are listed, which
  would cost the guarantee that a line with one issue always gets the same answer. Step 6B may offer a better basis: a label is a
  location if the rest of the line is possible without it. That does not depend on the list. It would suggest both overalls in case
  54, where the accepted result names only B's, so it needs its own decision.

## Suggested review locations

Unchanged from section 7 except for the layers: only for issues with a High finding, names only, never a value. A label is suggested if
it is in every comparison of the issue, one and the same correction makes all of them agree, and it is in no established comparison that
agrees. In a group on one extent, that means that all other labels show the same value.

**No locations if the search was stopped by a limit**, because an agreement that rules a label out may be missing.

## Identity and order

As in [section 10](milestone-1-proposal.md#10-identity-and-order):

- **Comparison:** line, kind (same extent, or chain), start, end, and the sources of each route. No values and no severity. Whether it is a
  contradiction depends on values, so that is not a kind.
- **Issue:** the identity of its first comparison, with the basis. First means smallest stretch, then start, end, kind and source, never
  severity.
- **Limits:** identity is only as stable as the point and source identities supplied. Adding or removing a label can change which route
  is listed, and with it the identity. So can a changed value, if it creates or ends a dispute. An issue also gets another identity if a
  smaller stretch in it starts to fail or stops failing.
- **Order of issues:** severity, line, start, end, kind, first source. The basis only breaks ties. Text by character code.

## Acceptance

1. Every hand-worked case matches on coverage, reasons, issues and locations, including both lists of case 69.
2. Coverage, and the labels and stretches named in the reasons, equal the reference on every generated line.
3. Every comparison of the finder is in the review exactly once.
4. Two issues of the same basis never share a label, and every issue is connected.
5. Removing all assumed labels leaves the established issues, their locations, identities and order exactly as they were.
6. Each suggested location is confirmed by applying the correction in a test and reviewing again. On lines with one established issue,
   it equals the answer from the complete established list.
7. No line passes, and every result has the reservation about step 6B.
8. Order, direction and repeated records change nothing. A changed value never changes the identity of a comparison that is still listed,
   nor that of an issue whose first comparison is still the same.
9. Deliberate mistakes for each rule are caught.

Today the reference checks a location only for cases with one issue. Cases 69 and 70 have two, so **their suggested locations are not
checked by any program yet.** Step 6 has to close that.

## Gaps found while planning

- **A (P) label whose only measured counterpart is assumed.** The reference accepted that as complete, which does not fit decision 3d.
  Decided: the counterpart must be established.
- **No hand-worked case has an unusable annotation**, and generated lines have no unusable annotations, (P) values, unknown extents or
  conflicting records. Generated lines should get some, in a series of their own.

**New cases, checked by the user by hand**

| # | Input | Result |
| --- | --- | --- |
| 71 | Stations 0, 50, 110. A 0–1 50.00, 1–2 60.00. B 0–1 50.02, 1–2 60.03. Unknown side 0–2 110.50, **assumed** | 0–1: 0.02 / 0.01, High. 1–2: 0.03 / 0.01, High. 0–2, A or B against the assumed label (or equivalent): A gives 110.00 and 110.50: 0.50 / 0.015, Warning, low confidence. Coverage full, relationships include assumed. Three issues. Locations: both labels of each contradiction. By the current rule: one issue and no location |
| 72 | Stations 0, 50, 110. A and B both 0–1 50.00, 1–2 60.00. A 0–2 110.00, **assumed**. B 0–2 110.00 (P) only | All agree. Partial: 0–2 on B shows only a (P) value |
| 73 | Base, and an annotation whose text was not understood | 225.01 = 225.01. Partial: unusable annotation |

## Decisions

1. **Two layers** for issues and locations. If the searches complete, adding or removing assumed labels never changes an established issue
   or its suggested locations. An issue that depends on an assumption may refer to related established ones, without being merged.
2. **A rounding Warning may still suppress a location.** It is looked at again with step 6B. No recommendation in step 6 depends on a
   tolerance.
3. The measured counterpart of a (P) label must have an **established** extent to satisfy the coverage.
4. Cases 71 to 73 are approved, including the equivalent comparison in case 71.
5. The rest of the design is approved as written here.

## Risks

- A reservation on every line may be ignored as noise. How it is shown is decided with the node in Milestone 2.
- More issues on lines with assumed labels.
- The reference and production have the same author, so a misunderstood rule can be in both. Only the hand-worked cases protect against that.
- The second search can double the time on lines with assumed labels.

## Evidence so far

A throwaway experiment (2026-12-31, not in the repository) on the 103 cases and the generated lines. These lines are far more crowded and
faulty than a real plat, so the shares say nothing about how often this happens in practice.

| Question | Result |
| --- | --- |
| Does searching twice give the coverage of the reference? | Yes, on 30,103 lines (random, crowded, two units, cases) and all 59,049 five-point layouts |
| Do assumed labels change an established issue with two layers? | On no line |
| On lines with one established issue, does the location equal the one from the complete list? | Yes, on all 9,655 |
| How many established High issues have a location? | 12,884 of 15,802 with two layers, 10,588 with the current rule. So an assumed finding suppressed 2,296 |
| How often are the locations different, but not suppressed? | 1,719 |
| How many issues are listed? | 36,315 instead of 27,084 |
| How often does an established Warning suppress a location? | 484 of the 1,195 High issues that also hold a Warning. The hand example above is confirmed |

The experiment did not cover reasons, identity, order, (P) values or unusable annotations.
