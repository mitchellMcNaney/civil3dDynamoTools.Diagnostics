# Milestone 1 reference cases

**Status: for review. These describe future behavior: nothing produces these results yet.** Expected results for the
[arithmetic engine](milestone-1-proposal.md), worked out by hand from the values shown. All data is synthetic.

**Changed since the first version:** the results of 31, 38 and 40. Case 21 is split into six, and 40 into two. Cases 41 to
58 are new, of which 55 to 58 came with the approved decisions. Case numbers are otherwise the same.

**Case 57 waits for a decision**, and case 56 shows a known weakness. See the
[open questions](milestone-1-proposal.md#15-decisions).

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
  exactly as shown, except that either of two identical labels on one side may stand for both.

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
| 31 | Case 3, with the overall's extent **assumed** | 225.02 and 225.01: 0.01 / 0.025. Warning. Not adjustable | Full, relationships include assumed | Low | Evaluated, but not verified |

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
| 46 | Base, the overall's extent **assumed** | 225.01 = 225.01. Not adjustable. **Does not agree without reservation** | Full, relationships include assumed | Low | A numerical match does not prove the relationship |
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
| 56 | Stations 0 to 40 by 10. All on side A: lots 10.00 ×4, 0–2 20.01, 0–3 30.02, 0–4 40.03 | 0–2: 20.00 and 20.01. 0–3 (or equivalent): 30.01 and 30.02. 0–4 (or equivalent): 40.02 and 40.03. Each 0.01 / 0.015. Warning. One issue | Full | Normal | **Known weakness.** The lots against 40.03 differ by 0.03 / 0.025, which would be High. It follows from the three listed, so it is not shown |
| 57 | Base, plus a second label A 1–2 60.02 with an **assumed** extent | 1–2: 60.01 and 60.02: 0.01 / 0.01. Warning: midpoint uncertain. Low confidence. Not adjustable. 0–4: 225.01 = 225.01, normal confidence | Full, relationships include assumed | Low and normal | **Waits for a decision.** The contradiction rule needs established extents, so it does not apply |
| 58 | Base, P0 to P3. A and B both show 0–2 110.01, 0–3 190.01, 1–2 60.01, 1–3 135.01 | All four extents agree, A against B. The eight labels are listed as unsupported beyond that | Partial | Normal | 110.01 + 135.01 − 60.01 = 185.01, not 190.01. Agreeing pairs must not become a pass |
