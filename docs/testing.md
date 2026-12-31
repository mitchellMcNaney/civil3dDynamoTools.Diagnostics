# Testing

How the QA Core is tested, what the tests show today, and what is planned. Commands are in
[CLAUDE.md](../CLAUDE.md#build-and-test). All test data is synthetic.

## What exists today

| Tests | Show | Do not show |
| --- | --- | --- |
| `Diagnostics.Geometry.Tests` | The existing geometry and diagnostic logic works | Anything about Civil 3D, which only live checks can |
| `QA.Core.Tests/Models` | The models keep values exactly, reject malformed input, keep drawing defects, and refuse misleading results | That anything produces correct results |
| `QA.Core.Tests/ReferenceCases` | The expected results are complete and written without mistakes | **That any engine gives these results. There is no engine yet** |

One test, `The_engine_gives_the_expected_results`, is skipped on purpose. It keeps the missing engine visible in every
run. Replace it when the engine exists, and never turn it into an empty passing test.

Many reference tests run once per case, so the number of tests is much larger than the number of rules they check.

## Reference cases

[The document](milestone-1-reference-cases.md) explains the cases. `ReferenceCases/Cases01To36.cs`, `Cases37To58.cs` and
`Cases59To66.cs` hold the same cases as data. If one changes, change the other. A test checks only that both have the same case numbers.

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

## Planned: exhaustive reference implementation (step 3, not authorized yet)

A second, slow and simple implementation will list *every* allowed comparison on small lines. It will share only the input
models with the engine. The checks are described in [the design](milestone-1-proposal.md#11-exhaustive-reference-implementation).
In short, for every stretch of every generated line:

- nothing the engine lists is false or not allowed
- the engine's list carries the same information as the complete list
- if any allowed comparison fails, a listed one in the same stretch fails

It is not enough that *some* finding exists somewhere on the line.

**Generated lines and their restrictions**

| Set | Lines | Restrictions |
| --- | --- | --- |
| Five points | 3¹⁰ = 59,049 | 10 possible extents. Each has no label, one on A, or one on B. Never both |
| Four points | 4⁶ = 4,096 | 6 possible extents. Each has no label, one on A, one on B, or one on each |
| Random | Fixed number, fixed seeds | 6 to 8 points, up to 14 labels. Includes unknown sides, assumed extents, different values on one side and extent, different precision |

- In the first two sets every extent is established, every side is known, and no side shows an extent twice. They cover
  every *layout* under those restrictions, not every combination of values. Values are assigned afterwards: correct ones,
  then one or more errors.
- Longer lines are only sampled.
- **Testing every small case is strong evidence, not a proof.** The proof in the design is separate and still needs an
  independent review.

**Further checks**

- **Order and direction:** shuffled labels and reversed lines give identical results.
- **Smallest failing example:** when a check fails, labels and then points are removed one at a time while it still fails.
  The rest is printed in the notation of the reference cases, with the seed.
- **Deliberate faults:** known mistakes are put back to prove that a test catches them. First is the original
  last-common-start rule, which case 41 must catch. The full list is in the design.

These three methods stay independent: hand-worked cases, exhaustive comparison, and deliberate faults. A mistake in one
should not be able to hide in another.

## Checking the data tests themselves

On 2026-12-30, eight mistakes were put into the case data one at a time: a wrong total, a wrong limit, a wrong outcome, a
route from the wrong start, a label not accounted for, a second label without its own key, an assumed extent claimed as
a pass, and a forgotten pair on one extent. Each was caught.
