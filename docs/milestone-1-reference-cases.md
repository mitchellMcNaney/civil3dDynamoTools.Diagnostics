# Milestone 1 reference cases

**Expected results** for the [arithmetic engine](milestone-1-proposal.md), worked out by hand from the values shown. All
data is synthetic.

**What produces them today**

- The [exhaustive reference implementation](testing.md), in the test project: everything except step 6B.
- Production (steps 4 to 6): every comparison and its result, what is unresolved or not compared, coverage, issues and suggested review locations.
- **Not in production yet:** whether a line passes. Nothing passes before step 6B.
- Results marked **step 6B** are expected later. Nothing produces them.

**Changed since the first version:** the results of 31, 38 and 40. Case 21 is split into six, and 40 into two. Cases 41 to
58 came with the first review, 59 to 66 with the second, 67 and 68 with step 4, 69 and 70 after step 5, and 71 to 73 with step 6. Case numbers are
otherwise the same.

**Changed by decision, not to match a program (step 4):** 61b is a Warning instead of High, and the coverage of 31 and 46 is
partial instead of full. See [the decisions](milestone-1-proposal.md#15-decisions).

## How to read them

- **Points** are numbered in order and identified as P0, P1 and so on. Stations are in feet and only set the order.
- `A 0–2 110.01` is a dimension on side A from P0 to P2 that displays 110.01. That is also its physical extent.
- "Lots" are consecutive dimensions from P0 on side A. Overalls and subtotals are on side B. Exceptions are stated.
- **Unless stated:** extents are established, values are unmarked and count as measured, units are feet, and precision is
  as shown.
- Results give both totals, then *difference / limit*. An agreement has a difference of zero.
- **Coverage** is evaluation coverage: full, partial or none. **Conf.** is the confidence of the comparisons.
- "Unresolved" and "not evaluated" are never agreements.
- Suggested review locations are listed only where that is the point of the case.
- **(or equivalent)** marks a comparison for which another choice of routes would be just as valid. All others must appear
  exactly as shown, except that either of two identical labels on one side may stand for both. In an unresolved comparison, any
  of the disputed labels may be named in the route, because all of them are listed as disputed.

The same cases exist as test data in `tests/CivilDynamoTools.QA.Core.Tests/ReferenceCases`. That also names every label in
every comparison. How it is checked is in [testing.md](testing.md#reference-cases).

**Layouts**

| Name | Stations |
| --- | --- |
| Base | 0, 50, 110.006, 185.006, 225.006 |
| Thirds | 0, 33.3349, 66.6698, 100.0047 |
| Two sides | 0, 50, 80, 110.006, 185.006, 225.006 |
| Single | 0, 100 |

**Base input:** layout Base, lots `50.00 60.01 75.00 40.00`, overall 0–4 `225.01`. Every value is correctly rounded.

## Whole, parts and subtotals

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 1 | Base | 225.01 = 225.01 | Full | Normal | The ordinary correct line |
| 2 | Thirds, lots 33.33 ×3, overall 100.00 | 99.99 and 100.00: 0.01 / 0.02. Warning | Full | Normal | All labels are right and still do not add up |
| 3 | Base, lot 3 = 75.01 | 225.02 and 225.01: 0.01 / 0.025. Warning | Full | Normal | A typing error that looks like rounding |
| 4 | Base, lot 3 = 75.01, lot 4 = 45.00 | 230.02 and 225.01: 5.01 / 0.025. High | Full | Normal | A clear override error |
| 5 | Base, lot 2 = 61.00 | 226.00 and 225.01: 0.99 / 0.025. High | Full | Normal | Digits out of place |
| 6 | Base, plus subtotals 0–2 110.01 and 2–4 115.00 | 110.01 = 110.01. 115.00 = 115.00. Overall 225.01 = 225.01 against the subtotals | Full | Normal | Subtotals sit between lots and overall |
| 7 | Stations 0 to 80 by 10. Lots 10.00 ×8 with lot 2 = 10.10, pairs 20.00 ×4, fours 40.00 ×2, overall 80.00 | Seven comparisons: four pairs, two fours, and the overall (or equivalent). Only 0–2 fails: 20.10 and 20.00: 0.10 / 0.015. High | Full | Normal | One wrong lot is reported once, not at every level |
| 8 | Stations 0, 74.9985, 150.0036, 224.9985, 300.0034. Lots 75.00 75.01 74.99 75.00, subtotals 150.00 ×2, overall 300.00 | 150.01 and 150.00: 0.01 / 0.015. Warning. 149.99 and 150.00: 0.01 / 0.015. Warning. Overall agrees. Two issues | Full | Normal | Errors that cancel must both show |
| 9 | Case 6 with lot 1 = 50.10, lot 4 = 40.10, overall 225.10 | 0–2: 110.11 and 110.01, 0.10. 2–4: 115.10 and 115.00, 0.10. 0–4: 225.01 and 225.10, 0.09. Limits 0.015. Three High, one issue | Full | Normal | Several real errors at once |

## Opposite and mixed sides

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 10 | Stations 0, 50, 110. A 50.01 60.00. B 50.00 60.01 | 0–1: 0.01, High. 1–2: 0.01, High | Full | Normal | Both sides total 110.01, which hides nothing |
| 11 | Stations 0, 39.996, 50.004, 110.012. A 0–2 50.00, 2–3 60.01. B 0–1 40.00, 1–3 70.02 | 0–3: 110.01 and 110.02: 0.01 / 0.02. Warning | Full | Normal | Lot lines do not line up, and there is no overall |
| 12 | Two sides. A 0–1 50.00, 1–3 60.01, 3–4 75.00, 4–5 40.00. B 0–2 80.00, 2–3 30.01, 3–5 115.00 | 0–3: 110.01 = 110.01. 3–5: 115.00 = 115.00 | Full | Normal | Compare over the shortest shared stretches |
| 13 | Case 12 with B 2–3 = 31.01 | 0–3: 110.01 and 111.01: 1.00 / 0.02. High. 3–5 agrees | Full | Normal | The error is placed in the right stretch |
| 14 | Base. A 0–1 50.00, 1–2 60.01. B 2–3 75.00, 3–4 40.00, 0–4 225.01 | 225.01 = 225.01, marked mixed | Full | Normal | Neither side is complete |
| 15 | Base. A has the lots and the overall. B 50.00 60.02 75.00 40.00 | 1–2: 60.01 and 60.02, 0.01. High. The other three lots agree. A's overall and lots agree | Full | Normal | Each side keeps its own value |
| 16 | Base. A 0–1 50.00, 1–2 60.01. B 1–2 60.02, 2–3 75.00, 3–4 40.00, 0–4 225.01 | 1–2: 0.01. High. Overall **unresolved** | Partial | Normal | A mixed chain would pass with 60.01 and fail with 60.02 |
| 17 | Base, P0 to P3. A 0–2 110.01, 1–3 135.01. B 50.00 60.01 75.00 | 0–2: 110.01 = 110.01. 1–3: 135.01 = 135.01 | Full | Normal | One lot belongs to two valid comparisons |
| 18 | Base, P0 to P3. A 0–1 50.00, 1–3 135.01, 0–3 185.01. B 0–2 110.01, 2–3 75.10 | A: 185.01 = 185.01. 0–3 against B (or equivalent): 185.01 and 185.11: 0.10 / 0.015. High | Full | Normal | One agreeing route must not end the search |

## Duplicates, markers and precision

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 19 | Base, with a second label A 1–2 60.01 | Informational duplicate. 225.01 = 225.01 | Full | Normal | Two labels, counted once |
| 20 | Base, with a second label A 1–2 60.02 | 1–2: 0.01. High. Overall **unresolved** | Partial | Normal | One side contradicts itself |
| 21a | Single. A 60.01, B 60.02 | 0.01 / 0.01. High | Full | Normal | The contradiction rule comes before the midpoint rule |
| 21b | Single. A 225.0, B 225.00 | Agrees. Informational: precision differs | Full | Normal | Equal value, different precision |
| 21c | Single. A 225.0, B 225.01 | 0.01 / 0.055. Warning | Full | Normal | Explained by the coarser value |
| 21d | Single. A 225.0, B 225.05 | 0.05 / 0.055. Warning | Full | Normal | Just possible |
| 21e | Single. A 225.0, B 225.06 | 0.06 / 0.055. High | Full | Normal | Just impossible |
| 21f | Single. A 225.0, B 225.47 | 0.47 / 0.055. High | Full | Normal | Lower precision does not excuse a large difference |
| 22 | Single. A 100.00 (M) with 100.02 (P). B 100.00 | 100.00 = 100.00. (P) kept as context. B's "measured" is noted as inferred | Full | Normal | (M) is primary |
| 23 | Single. A 100.00 (M). B 100.02 (P), a separate label | Nothing to compare. No contradiction | None | n/a | (P) and (M) may differ legitimately |
| 24 | Base, lot 2 shown only as 60.01 (P) | Not evaluated: 1–2 has only a (P) value | None | n/a | Using it would give exactly 225.01 |
| 25 | Single. A 100.00 ft, B 30.48 m | Not compared: different units | None | n/a | No silent conversion |

## Gaps, unknowns and traps

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 26 | Base without lot 2 | Not evaluated: 1–2 missing | None | n/a | A gap is not a pass |
| 27 | Base without lot 3, overall 150.01 | Not evaluated: 2–3 missing | None | n/a | The three lots add up to exactly 150.01 |
| 28 | Base, lot 2's extent unknown | Not evaluated. That label is listed as unused | None | n/a | Its number would fit, which proves nothing |
| 29 | Base without the overall | Nothing to compare | None | n/a | Unchecked is not correct |
| 30 | Base. A 0–2 110.01. B 1–4 175.01, 0–4 225.01 | Not evaluated: 0–2 and 1–4 overlap on 1–2 | None | n/a | Parts must cover each stretch once |
| 31 | Case 3, with the overall's extent **assumed** | 225.02 and 225.01: 0.01 / 0.025. Warning. Not adjustable | Partial: the lots are checked only against an assumption | Low | Evaluated, but not verified. Compare 68a |

## Geometry and order

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 32 | Stations 0, 50, 50.01, 110.01. Lots 50.00 0.01 60.00, overall 110.01 | 110.01 = 110.01. Note: P1 and P2 are close | Full, with a reservation | Normal | A short lot is kept, not cleaned up |
| 33 | Stations 0, 110.006, 110.009, 225.006. A 0–1 110.01, 1–3 115.00. B 0–2 110.01, 2–3 115.00 | 0–3: 225.01 = 225.01. Note: P1 and P2 are close | Full, with a reservation | Normal | Nearby points are not merged |
| 34 | Case 4 reversed | Identical to case 4, including identities | Full | Normal | Drawing direction has no meaning |
| 35 | Case 3 with 6,543,210.987 added to every station | Identical to case 3 | Full | Normal | Civil coordinates are large |
| 36 | Case 6 in all 5,040 input orders | Identical every time | Full | Normal | Extraction order has no meaning |

## Long lines and rounding limits

Cases 37 and 38 use lots 50.11 51.22 52.33 53.44 54.55 55.66 56.77 57.88 58.99 60.10 61.21 62.32, total 674.58, with
stations at their running totals.

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 37 | Overall 674.61 | 0.03 / 0.065, 13 values. Warning | Full | Normal | Compatible with rounding |
| 38 | Overall 674.63 | 0.05 / 0.065, 13 values. **Warning** (was High) | Full | Normal | Unusual, but not impossible. The size and limit are shown |
| 39 | Twelve lots, stations every 33.3349. Lots 33.33 ×12, overall 400.02 | 399.96 and 400.02: 0.06 / 0.065, 13 values. Warning | Full | Normal | Every label is right |
| 40a | Thirds, overall typed as 100.01 | 99.99 and 100.01: 0.02 / 0.02. **Warning: midpoint uncertain** (was High) | Full | Normal | Exactly at the limit |
| 40b | Stations 0, 33.335, 66.67, 100.005. Lots 33.34 ×3, overall 100.00 | 100.02 and 100.00: 0.02 / 0.02. Warning: midpoint uncertain | Full | Normal | Every label is right if midpoints round to even |

## Structure, contradictions and evidence

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 41a | Stations 0, 50, 100, 150, 200. A 0–2 100.00, 1–2 50.00, 2–4 100.00. B 0–3 150.01, 1–3 100.00, 3–4 50.00 | 1–4: 150.00 = 150.00. 0–4: 200.00 and 200.01: 0.01 / 0.02. Warning | Full | Normal | Starts P0 and P1 do not lead to each other. Both must be used |
| 41b | 41a with every dimension on side A | The same two comparisons and results | Full | Normal | The start rule must find them within one side |
| 41c | 41a with every side unknown | The same, marked mixed | Full | Normal | And across sides |
| 42 | Base, with a second label A 1–2 60.02, overall 230.00 | 1–2: 0.01. High. Overall **unresolved** | Partial | Normal | It would fail with either value (225.01 or 225.02). The current rules do not claim that yet |
| 43a | Stations 0, 50, 110.006, 150, 225, 265. A 0–1 50.00, 1–2 60.01, 3–4 75.00, 4–5 40.00. B 0–2 110.01, 3–5 115.01 | 0–2: 110.01 = 110.01. 3–5: 115.00 and 115.01: 0.01 / 0.015. Warning. 2–3 is not dimensioned | Partial | Normal | Separate groups are checked separately |
| 43b | Stations 0, 50, 100, 150. A 0–2 100.00, 1–3 100.00. B 0–2 100.01, 1–3 100.00 | 0–2: 0.01. High. 1–3 agrees | Full | Normal | Groups can overlap physically and still be unconnected |
| 44a | Stations 0, 50.004, 100.000, 150.001. Lots 50.00 ×3, overall 150.00 | 150.00 = 150.00 | Full | Normal | Equal displays, errors of −0.004, +0.004 and −0.001 |
| 44b | Stations 0, 50.004, 100.008, 150.012. Lots 50.00 ×3, overall 150.01 | 150.00 and 150.01: 0.01 / 0.02. Warning | Full | Normal | The same lot labels, with errors that add up. The engine says nothing about how the errors are distributed |
| 45a | Base, lot 2's side unknown | 225.01 = 225.01, marked mixed. Not adjustable: unknown side | Full | Normal | Allowed in a chain only as mixed |
| 45b | Single. A 60.01. Unknown side 60.01 | Agrees. Not called a duplicate or an opposite side | Full | Normal | An individual comparison needs no side |
| 45c | Base, lot 2's side unknown and lot 3's extent assumed | Not evaluated: a mixed chain cannot use an assumed extent | None | n/a | The two restrictions combine |
| 45d | Base, the overall's side unknown | 225.01 = 225.01, not mixed. Not adjustable: unknown side | Full | Normal | One dimension against a complete side |
| 46 | Base, the overall's extent **assumed** | 225.01 = 225.01. Not adjustable. **Does not agree without reservation** | Partial, as 31 | Low | A numerical match does not prove the relationship |
| 47a | Single. A 100.00, with the same source supplied twice | Used once and noted. Nothing to compare | None | n/a | A label cannot confirm itself |
| 47b | Base, lot 2's source supplied twice | Used once and noted. 225.01 = 225.01 | Full | Normal | Counting it twice would give 285.02 |
| 47c | Base, lot 2's source supplied as 60.01 and as 60.10 | Input error: both rejected. Not evaluated: 1–2 missing | None | n/a | One label cannot display two values |
| 48 | Base, plus A 1–2 60.02 and B 1–2 60.03 | 1–2: one High finding listing 60.01, 60.02 and 60.03, spread 0.02. Overall **unresolved** | Partial | Normal | One group, not three pairs |
| 49 | Base. A 0–1 50.00, 1–2 60.01, 3–4 40.00. B 2–3 75.00, 1–3 135.10, 0–4 225.01 | 1–3: 135.01 and 135.10: 0.09 / 0.015. High, mixed. 0–4 (or equivalent): 225.10 and 225.01: 0.09 / 0.02. High, mixed. One issue. Suggested review location: B 1–3 | Full | Normal | Another route gives exactly 225.01. It must not hide the error |
| 50a | Case 6 with subtotal 0–2 = 110.11 | 0–2: 110.01 and 110.11: 0.10 / 0.015. High. 0–4: 225.11 and 225.01: 0.10 / 0.015. High. 2–4 agrees. One issue. Suggested review location: subtotal 0–2 | Full | Normal | One label, two failures |
| 50b | Case 6 with lot 1 = 50.10 and overall 225.51 | 0–2: 110.11 and 110.01: 0.10. High. 0–4: 225.01 and 225.51: 0.50. High. Limits 0.015. One issue, **no** suggested review location | Full | Normal | Looks like 50a, but one correction cannot fix both |
| 51 | Stations 0, 25, 50, 100. A 0–2 50.00, 2–3 50.00. B 0–1 24.99, 1–2 25.00, 0–3 100.01 | 0–2: 50.00 and 49.99: 0.01 / 0.015. Warning. 0–3: 100.00 and 100.01: 0.01 / 0.015. Warning | Full | Normal | Each could be rounding, but not both together. [Explained here](milestone-1-proposal.md#one-comparison-at-a-time-is-not-the-whole-line) |
| 52 | Base. A 0–4 225.01, 0–2 110.01, 2–4 115.00, 3–4 40.00. B 0–3 185.10 | A: 225.01 = 225.01. 0–4 against B 0–3 and A 3–4 (or equivalent): 225.01 and 225.10: 0.09 / 0.015. High, mixed | Full | Normal | A is complete, but only a mixed comparison checks B 0–3 |
| 53 | Base, P0 to P3. A 0–2 110.01, 0–3 185.01. B 1–2 60.01, 1–3 135.01 | Not evaluated. All four listed as unsupported | None | n/a | Can be checked only by subtracting, which is deferred |
| 54 | Base. A has the lots and overall 225.01. B has the same lots and overall 225.02 | 0–4: 225.01 and 225.02, 0.01. High. The four lots agree. A's overall and lots agree. B's: 225.01 and 225.02: 0.01 / 0.025. Warning. One issue. Suggested review location: B's overall | Full | Normal | The contradiction must appear as High, not only as a Warning |
| 55a | Base, P0 to P2. A 0–1 50.0 and a second label A 0–1 50.00, A 1–2 60.01. B 0–2 110.05 | 0–1: agrees. Informational: precision differs. 0–2: 110.01 and 110.05: 0.04 / 0.015. High | Full | Normal | Counted once, with the finest precision. With 50.0 the limit would be 0.06, and this would be a Warning |
| 55b | Base, P0 to P2. A 0–1 50.0 and a second label A 0–1 50.01, A 1–2 60.01. B 0–2 110.02 | 0–1: 0.01 / 0.055. Warning. 0–2 **unresolved** | Partial | Normal | 50.01 would give exactly 110.02. Choosing it for that reason is not allowed |
| 56 | Stations 0 to 40 by 10. All on side A: lots 10.00 ×4, 0–2 20.01, 0–3 30.02, 0–4 40.03 | 0–2: 20.00 and 20.01. 0–3 (or equivalent): 30.01 and 30.02. 0–4 (or equivalent): 40.02 and 40.03. Each 0.01 / 0.015. Warning. One issue | Full | Normal | The lots against 40.03 differ by 0.03 / 0.025, which would be High. It follows from the three listed, so it is not shown. Step 6B reports it |
| 57 | Base, plus a second label A 1–2 60.02 with an **assumed** extent | 1–2: 60.01 and 60.02: 0.01 / 0.01. Warning: midpoint uncertain. Low confidence. Not adjustable. 0–4: 225.01 = 225.01, normal confidence | Full, relationships include assumed | Low and normal | An assumed label does not dispute an established one, and the contradiction rule does not apply to it |
| 58 | Base, P0 to P3. A and B both show 0–2 110.01, 0–3 190.01, 1–2 60.01, 1–3 135.01 | All four extents agree, A against B. The eight labels are listed as unsupported beyond that | Partial | Normal | 110.01 + 135.01 − 60.01 = 185.01, not 190.01. Agreeing pairs must not become a pass |

## Fit, repetition and equivalent results

In 59 to 63b, "impossible" and "midpoint dependent" are **step 6B** results. The local results are shown before them.

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 59a | Stations 0, 25, 100. A and B both show 0–2 100.00, 1–2 110.00 | Both extents agree. Step 6B: **impossible**, 1–2 needs 110.00 and 0–2 allows 100.00 | Full, but no pass | Normal | The first 25 ft would have a length of −10.00 |
| 59b | Stations 0, 25, 50, 75. A and B both show 0–2 50.00, 1–3 50.00, 0–3 120.00 | All three agree. Step 6B: **impossible**, 0–3 needs 120.00, and 0–2 and 1–3 allow 100.00 | Full, but no pass | Normal | The overlap would be −20.00. No label is longer than one that contains it |
| 59c | Stations 0, 45, 55, 100. A and B both show 0–1 60.00, 2–3 60.00, 0–3 100.00 | All three agree. Step 6B: **impossible**, 0–1 and 2–3 need 120.00, and 0–3 allows 100.00 | Full, but no pass | Normal | The gap would be −20.00 |
| 59d | Stations 0, 10, 40, 50. A and B both show 0–3 50.00, 1–2 60.00 | Both agree. Step 6B: **impossible**, 1–2 needs 60.00 and 0–3 allows 50.00 | Full, but no pass | Normal | The groups share no point. Only the order of the points relates them |
| 60a | Stations 0, 0.003, 60.003. A and B both show 0–2 60.00, 1–2 60.00 | Both agree. Step 6B: possible. Note: P0 and P1 are close | Full, with a reservation | Normal | Different extents may show the same value. The reservation comes only from the close points |
| 60b | Stations 0, 0.3, 60.3. A and B both show 0–2 60, 1–2 60 | Both agree. Step 6B: possible. **Passes** | Full | Normal | The same at low precision, without close points |
| 60c | Stations 0, 49.998, 49.9985, 100.0045. A and B both show 0–1 50.00, 2–3 50.01, 0–3 100.00 | All three agree. Step 6B: possible. Note: P1 and P2 are close | Full, with a reservation | Normal | The parts add up to more than the whole, but only by what rounding allows. Compare 59c |
| 61a | Base, P0 to P3. A 0–3 185.01, B 0–3 185.01. A 1–2 190.00, **assumed** | 0–3 agrees. A 1–2 has nothing to compare with. Step 6B: possible. With the assumed label: impossible, low confidence | Partial | Normal | The established labels keep their own answer |
| 61b | Base, plus B 0–2 110.51, **assumed** | 0–2: 110.01 and 110.51: 0.50 / 0.015. Warning, low confidence, **not explained by rounding**. Not adjustable. 0–4: 225.01 = 225.01. Step 6B: possible. With the assumed label: impossible, low confidence | Full, relationships include assumed | Low and normal | The established labels cover everything and agree. The difference exists only if the assumption is right |
| 62 | Stations 0, 10, 20, 30, 40, 60, 80, 95. All on side A. Group 1: lots 10.01 10.03 10.00, 0–2 20.0, 0–3 29.96. Group 2: 4–5 20.02, 5–6 20.02, 6–7 15.00, 4–6 40.0, 4–7 54.96 | 0–2: 20.04 and 20.0. 0–3 (or equivalent): 30.00 and 29.96. 4–6: 40.04 and 40.0. 4–7 (or equivalent): 55.00 and 54.96. Each 0.04 / 0.06. Warning. Two issues. Step 6B: **two conflicts**, 30.04 against 29.96 and 55.04 against 54.96, each 0.08 / 0.02 | Partial: 3–4 is not dimensioned | Normal | Finding one impossible group must not hide the other |
| 63a | Stations 0, 10.005, 20.03, 30.035. All on side A: lots 10.00 10.02 10.00, 0–2 20.03, 0–3 30.04 | 0–2: 20.02 and 20.03. 0–3 (or equivalent): 30.03 and 30.04. Each 0.01 / 0.015. Warning. Step 6B: **midpoint dependent**, 30.04 against 30.02: 0.02 / 0.02 | Full | Normal | Every label is right if midpoints round to even. If they always round up, or always down, it is impossible |
| 63b | Stations 0, 10, 70. A and B both show 0–2 60.00, 1–2 60.01 | Both agree. Step 6B: **impossible**, 60.01 against 60.00: 0.01 / 0.01 | Full, but no pass | Normal | Both would have to be exactly 60.005, but the whole must be longer. No midpoint rule helps |
| 64a | Stations 0 to 30 by 10. Group 1 of case 62 | The two Warnings of case 62. **Just as valid:** 0–2 as before, and 0–3 as 30.04 and 29.96: 0.08 / 0.02. High. Step 6B: impossible either way | Full | Normal | The coarse subtotal hides how large the difference is |
| 64b | 64a with 0–3 = 30.04 | 0–2: 20.04 and 20.0. 0–3 (or equivalent): 30.00 and 30.04. Each 0.04 / 0.06. Warning. **Just as valid:** 0–3 as 30.04 = 30.04. Step 6B: possible | Full | Normal | Almost the same labels, but possible. The difference in 0–2 shows in either list |
| 65 | Single. A 60.01, 60.01 and 60.0. B 60.01 and 60.02 | One High finding that lists all five. The deciding pair is 60.01 and 60.02: 0.01 / 0.01 | Full | Normal | 60.0 and 60.02 are further apart, but are only a Warning |
| 66 | Case 6, with the source of subtotal 0–2 supplied three times | Used once and noted. Otherwise identical to case 6 | Full | Normal | Repeated evidence adds no comparison, no coverage and no confidence |

## Units and assumed extents

In 67, stations are in feet and m marks a label in meters. Exactly, 50 ft = 15.24 m, 60.006 ft = 18.2898288 m, and
110.006 ft = 33.5298288 m. A line with two units never has full coverage.

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 67a | Base, P0 to P2. A 0–1 50.00, A 1–2 60.01, B 0–2 110.01. The same in meters: 15.24, 18.29 and 33.53 | 110.01 = 110.01. 33.53 m = 33.53 m. Limits 0.015 | Partial: two units | Normal | Nobody checked that 110.01 ft and 33.53 m are the same length |
| 67b | 67a with B 0–2 33.63 m | Feet agree. 33.53 m and 33.63 m: 0.10 / 0.015. High | Partial: two units | Normal | The agreement in feet must not hide the error in meters |
| 67c | Single. A 100.00, B 100.00 m | Nothing is compared | None | | Equal numbers are not an agreement: 100.00 m is 328.08 ft |
| 67d | Single. A 60.01, B 60.02, A 18.29 m | 60.01 and 60.02: 0.01 / 0.01. High. The label in meters has nothing to compare with | Partial: two units | Normal | It neither joins nor weakens the contradiction |
| 67e | Base, P0 to P2. A 0–1 50.00, A 1–2 18.29 m, B 0–2 110.01 | Nothing is compared | None | | Converting would give 60.01 ft, but nothing is converted silently |
| 67f | 67a without A 0–1 and B 0–2 in meters | 110.01 = 110.01. A 1–2 18.29 m has nothing to compare with | Partial: two units | Normal | Different numbers in different units are not a dispute |
| 68a | Base, overall 275.01 with an **assumed** extent | 225.01 and 275.01: 50.00 / 0.025. Warning, low confidence, **not explained by rounding**. Not adjustable | Partial, as 31 | Low | The same severity as 31, where the difference is 0.01 and rounding can explain it. Both facts stay visible |
| 68b | Single. A 60.01, B 60.02, and A 110.01 with an **assumed** extent | 60.01 and 60.02: High, normal confidence. 60.01 and 110.01: 50.00 / 0.01, and 60.02 and 110.01: 49.99 / 0.01. Both Warning, low confidence, not explained by rounding | Full, relationships include assumed | Normal and low | An assumed label never weakens a contradiction between established ones |
| 68c | Base, P0 to P2. A 0–1 50.00, B 0–2 110.01, and two labels A 1–2 60.01, both **assumed** | 60.01 = 60.01. 110.01 = 110.01, counting 60.01 once. Both with low confidence | Partial, as 31 | Low | Two assumptions that agree are still assumptions |
| 68d | 68c with the second one 60.10 | 60.01 and 60.10: 0.09 / 0.01. Warning, low confidence, not explained by rounding. 0–2: **unresolved** | Partial | Low | 60.01 would fit. Choosing it for that reason is not allowed. No contradiction, because neither extent is established |

**Generated stress version of 65:** the test data can also produce a group of any size, such as 10,000 labels. It is not
hand-worked, and is used only to check that no label is lost.

## Disputes next to assumed extents

These two lines guard a [defect found in step 5](testing.md#the-defect-in-the-finder). The displayed values do not fit the stations,
which only set the order.

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 69 | Stations 0, 37, 93, 181. A 0–2 93.40, 2–3 87.39. Unknown side 0–3 180.79. B 0–3 180.79 and a second label B 0–3 180.80, B 0–1 37.01 **assumed**, B 1–3 143.88 | 0–3, the three labels: 0.01 / 0.01. High. 0–3, A against the unknown side: 180.79 = 180.79. Limit 0.015. 0–3, A against B 0–1 and 1–3 (or equivalent): 180.79 and 180.89: 0.10 / 0.02. Warning, low confidence, **not explained by rounding**. Two issues. Suggested review location: the B 0–3 that shows 180.80. [The other choice](#the-other-choice-in-case-69) | Partial, as 31: only the assumed B 0–1 allows B 1–3 to be checked | Normal and low | The disputed overalls of B are known to follow from other comparisons. That says nothing about B 0–1 and 1–3 |
| 70 | Stations 0, 50, 80, 100, 140. A 0–1 50.00 and a second label A 0–1 50.01, A 1–4 90.00, 2–4 60.00, 3–4 40.00, A 0–3 100.10 **assumed**. B 0–1 50.00, 1–2 30.00. Unknown side 0–2 80.00, 0–4 140.00 | 0–1, the three labels: 0.01 / 0.01. High. 0–2: 80.00 = 80.00. 1–4: 90.00 = 90.00, mixed. 0–4, unknown side 0–2 and A 2–4 against the unknown side: 140.00 = 140.00, mixed. Limits 0.015. 0–4, A 0–3 and 3–4 against the unknown side: 140.10 and 140.00: 0.10 / 0.015. Warning, low confidence, **not explained by rounding**. Two issues. Suggested review location: the A 0–1 that shows 50.01 | Partial, as 31: only the assumed A 0–3 allows A 3–4 to be checked | Normal and low | The same for a label of unknown side. A 0–1 and 1–4 against 0–4 is not listed, because its result follows from the first four |

### The other choice in case 69

The chain B 0–1, 1–3 has to be compared once. Two comparisons do that equally well:

| | As listed: against A 0–2, 2–3 | Just as valid: against the unknown side 0–3 |
| --- | --- | --- |
| Totals | 180.79 and 180.89 | 180.79 and 180.89 |
| Difference / limit | 0.10 / 0.02, 4 values | 0.10 / 0.015, 3 values |
| Result | Warning, low confidence | Warning, low confidence |
| Shares a label with the contradiction | No | Yes, the label of unknown side |
| Issues | Two | Two. The Warning refers to the contradiction as related |
| Suggested review location | The B 0–3 that shows 180.80 | The same |

A 0–2, 2–3 against the unknown side is not a matter of choice. It is the only check of side A that relies on no assumption.

By the first rule for issues, the second choice gave one issue and **no** location: no single correction makes both comparisons agree. That
is why [issues have two layers](milestone-1-step-6-design.md#issues-and-the-question-from-case-69).

## Issues, and labels that are not used

| # | Input | Expected | Coverage | Conf. | Why |
| --- | --- | --- | --- | --- | --- |
| 71 | Stations 0, 50, 110. A 0–1 50.00, 1–2 60.00. B 0–1 50.02, 1–2 60.03. Unknown side 0–2 110.50 **assumed** | 0–1: 0.02 / 0.01. High. 1–2: 0.03 / 0.01. High. 0–2, A 0–1 and 1–2 against the assumed label (or equivalent): 110.00 and 110.50: 0.50 / 0.015. Warning, low confidence, **not explained by rounding**. Three issues. Suggested review locations: both labels of each contradiction. **Just as valid:** 0–2 with B, 110.05 and 110.50: 0.45 / 0.015, and the same issues and locations | Full, relationships include assumed | Normal and low | The assumed label shares labels with both contradictions. It must neither join them nor take away their locations |
| 72 | Stations 0, 50, 110. A and B both show 0–1 50.00, 1–2 60.00. A 0–2 110.00 **assumed**. B 0–2 110.00 (P) only | 0–1 and 1–2 agree. 0–2, A's lots against the assumed label: 110.00 = 110.00. Limit 0.015. B 0–2 is not used. No issue | Partial: 0–2 on B shows only a (P) value | Normal and low | Only an assumed label shows a measured length there, and an assumption cannot complete the coverage |
| 73 | Base, and an annotation on the line whose text was not understood | 225.01 = 225.01. Limit 0.025. No issue | Partial: unusable annotation | Normal | What could not be read was not checked |

### Overlap with earlier cases

| Case | Relation |
| --- | --- |
| Case 63 | 40a, 40b and 51 are also midpoint dependent. 63a adds a line where no single comparison is at the limit, but half to even still helps. 63b adds point order |
| Case 64 | 49 shows the same with an agreement instead of a Warning, and now lists its equivalent result too |
| Case 65 | Extends 48 with different precision and equal values |
| Case 66 | Extends 47b, where the repeated label is used in only one comparison |

### Expected step 6B results of earlier cases

| Result | Cases |
| --- | --- |
| Possible | 1, 6, 8, 12, 14, 17, 19, 21b, 22, 44a, 45a, 45b, 45d, 47b, 53, 57. That includes every case that passes |
| Midpoint dependent | 40a, 40b, 51. Half to even helps only in 40b |
| Impossible | 4, 49, 50a, 52, 55a, 56, 58 |

The other cases do not state a result. Every stated result has a proof in the test data: positions that work, or two sets of
labels that do not fit.
