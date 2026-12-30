# Roadmap

## Current status

**Milestone 0: accepted as a successful feasibility investigation.** Displayed text and parcel geometry can be
read from an isolated in-memory copy of the saved drawing without changing the active one. This was shown on one
synthetic drawing. Unsafe experimental code is removed, and the rest is in a separate development-only package. The
[regression checks in Civil 3D](milestone-0-regression.md) are still open. Nothing is merged or pushed until they pass.

**Milestone 1: steps 1 and 2 of 7 done, waiting for review.** The QA Core models exist, and the
[reference cases](milestone-1-reference-cases.md) are test data. The comparison algorithm in the
[design](milestone-1-proposal.md) is a proposal: not implemented, and to be reviewed independently before step 3.

Baseline: 199 existing tests, 626 QA Core tests with one skipped on purpose, and three known MSB3277 warnings. What the
tests do and do not show is in [testing.md](testing.md). The code that talks to Civil 3D has no automated tests; only live
experiments check it.

## Milestones

| # | Milestone | Done when |
| --- | --- | --- |
| 0 | Annotation feasibility probe | Extracted text is compared with the screen for each label type, and failures are listed |
| 1 | Arithmetic core (QA Core project, no Autodesk) | Hand-worked cases pass, a 0.01 error is always found, and gaps never pass |
| 2 | Extraction and same-line displayed arithmetic | Every annotation is used or listed with a reason, and the drawing is unchanged |
| 3 | Accuracy check and rounding classification | Seeded stale, transposed and misplaced values are found |
| 4 | MText, multileaders and AutoCAD dimensions | Association is measured against a hand-made answer key |
| 5 | Missing and duplicate dimensions | Intentional omissions are not reported as confirmed errors |
| 6 | Rounding recommendations (advisory) | Protected values never change and no new mismatch is introduced |
| 7 | Later: parallel lines, tables, geometry integrity, PDF exchange, curves, `QA.RunAll` | Scoped separately |

Milestones 1 to 3 and 6 build the parts of one node, `QA.MathChecks`. They do not each add a node. See
[one node per feature](architecture.md#one-node-per-feature).

Milestone 0 covered parcel segment labels only. The other label types moved to the list below.

A guide to adding checks follows once two checks exist.

## Milestone 0 experiments

Results are recorded here after the user reports them.

| # | Experiment | Decides | Result |
| --- | --- | --- | --- |
| 0 | Empty graph, then `Survey` without explode | Whether Dynamo itself marks a drawing modified | **Done.** `DBMOD` stayed 0, no change seen, file hash matched |
| 1 | Explode parcel labels from Dynamo | Whether displayed text is obtainable | **Done.** Three labels: no error, no objects, no change seen |
| 1a | `EXPLODE` by hand on six labels | Whether the labels hold evaluated text at all | **Done.** All six gave the displayed text |
| 1b | `ExplodeTest` | Whether lock or order matters, and whether exploding writes to the drawing | **Done.** A write lock is needed, and it does write. The test has since been removed |
| A | `IsolatedTest` on one label | Whether labels work in an isolated database, without touching the active drawing | **Passed** |
| B | A with the working database switched | Only if A gives no text and nothing changed | Not needed |
| C | All 15 labels, then again with geometry | Whether the six test cases match the screen, and whose objects COM returns | **Passed.** 15 of 15 labels, six of six cases, all COM objects from the isolated database |
| D | C three times | Consistency, timing and memory | **Passed** for consistency and timing. Identical results |
| 2 | General line and curve labels | Whether the same method works | Pending |
| 3 | Full, partial and no override | Whether typed text can be told apart from fields | **Done** for parcel labels: yes |
| 4 | Label with (P) and (M) | Whether they are separate components | **Done** for one style: both were in one component |
| 5 | Split segment, spanning on and off, both sides | What length a label covers | Partly. The same setting gave one piece and the whole segment |
| 6 | Labels on different pieces of one segment | What `Ratio` means for parcels | Partly. Six labels on split segments matched the piece `Ratio` points to |
| 7 | Dragged, tagged and hidden-component labels | Whether each state is detectable | Partly. Dragged is detected |
| 8 | Same label at two annotation scales | Whether text depends on scale | Pending |
| 9 | Dimensions, MText, multileader | Reliability of secondary types | Pending |
| 10 | Whole site | Extraction time | Pending |

Experiments 0 to 1b and A to D used the synthetic scratch drawing. Matching repeated runs show consistency on
one small drawing. They are not production validation.

## Required before production use

### Tracked work from the Milestone 0 review

None of these blocks Milestone 1. Each must be resolved before the production feature that depends on it is released.

| # | Work | Done when | Needed by |
| --- | --- | --- | --- |
| I1 | External dependency detection | Xrefs, data references, images, underlays, point clouds and data links are found and reported, and loading is shown not to open, change or synchronize them | Before any real drawing |
| I2 | Network drive support | It works within the [runtime rules](architecture.md#development-access-and-runtime-access) and is validated by the user | Before any real drawing on a network drive |
| I3 | Revision mismatch | A saved file that differs from the open drawing stops the check. Shown with a file replaced on disk after opening | Milestone 2 |
| I4 | Unsaved changes | Detection does not rest on `DBMOD` alone, which other add-ins can reset | Milestone 2 |
| I5 | Incomplete coverage | A run with skipped, unreadable or cut-off annotations is never called finished or complete | Milestone 2 |
| I6 | COM lifetime | COM objects are released directly, without releasing objects that Civil 3D shares | Milestone 2 |
| I7 | Failure isolation | One unreadable parcel is reported, and the others are still read | Milestone 2 |
| I8 | Fresh results | Dynamo and Dynamo Player rerun the check every time, without a refresh input | Before the first production node |

### Other validation

| Area | What must be shown | Needed by |
| --- | --- | --- |
| Displayed extent | How to tell which length a spanning label covers, without using its number | Milestone 2 |
| `Ratio` | Its meaning at endpoints and on reversed segments | Milestone 2 |
| Label rounding | Each label style's rounding setting, and how Civil 3D rounds midpoints. The rounding limit assumes rounding to the nearest place | Milestone 2 |
| Label states | Hidden and suppressed components, tags, frozen and non-plotting layers, annotation scales | Milestone 2 |
| Symbol blocks | Placeholder and attribute text is not mistaken for a dimension | Milestone 2 |
| Other annotation types | General line and curve labels, MText, multileaders and dimensions, also in paper space and blocks | Milestones 2 and 4 |
| Failure recovery | Damaged, password-protected and locked files, and a failure partway through | Milestone 2 |
| Scale | Time and memory for hundreds and thousands of labels, and memory after repeated runs | Milestone 2 |
| Build warnings | The three MSB3277 warnings are fixed or accepted | Before Milestone 2 |
| Environments | Other computers, Civil 3D 2027, and sessions with other add-ins loaded | Before release |
| Packaging | The QA Core DLL is included, with a new version number | Before release |

## Deferred ideas

- **Statistical severity** for long chains. Actual geometry in Milestone 3 is better evidence. Details are in the
  [Milestone 1 design](milestone-1-proposal.md#8-rounding-and-severity).
- **Contradictions that fail either way.** Report that a larger comparison fails whichever value is right (case 42).
- **Checks by subtraction** for overlapping dimensions, such as 0–2 plus 1–3 minus 1–2 against 0–3. Until then they are
  reported as unsupported (cases 53 and 58).
- **Rounding consistency of a whole line.** Whether all labels can be right at once (cases 51 and 56). Proposed as an
  [open question](milestone-1-proposal.md#15-decisions) for Milestone 1.
