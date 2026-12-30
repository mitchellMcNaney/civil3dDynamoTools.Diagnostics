# Roadmap

## Current status

**Milestone 0: feasibility shown, cleanup pending. EXPERIMENTAL: do not distribute a build of this state.** Displayed text and parcel geometry can be read
from an isolated in-memory copy of the saved drawing without changing the active one. This was shown on one
synthetic drawing.

The experimental code is kept here for the record and is removed or separated next. Some of it can write to an active drawing. See
[architecture.md](architecture.md#the-annotation-probe-temporary).

**Milestone 1: proposed, not approved, not started.** See [milestone-1-proposal.md](milestone-1-proposal.md).

Baseline: 203 unit tests and three known MSB3277 warnings. The code that talks to Civil 3D has no automated
tests; only live experiments check it.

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

Testing documentation arrives with Milestone 1, and a guide to adding checks once two checks exist.

## Milestone 0 experiments

Results are recorded here after the user reports them.

| # | Experiment | Decides | Result |
| --- | --- | --- | --- |
| 0 | Empty graph, then `Survey` without explode | Whether Dynamo itself marks a drawing modified | **Done.** `DBMOD` stayed 0, no change seen, file hash matched |
| 1 | Explode parcel labels from Dynamo | Whether displayed text is obtainable | **Done.** Three labels: no error, no objects, no change seen |
| 1a | `EXPLODE` by hand on six labels | Whether the labels hold evaluated text at all | **Done.** All six gave the displayed text |
| 1b | `ExplodeTest` | Whether lock or order matters, and whether exploding writes to the drawing | **Done** in Dynamo. A write lock is needed, and it does write. The two commands were not needed |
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

| Area | What must be shown | Needed by |
| --- | --- | --- |
| Displayed extent | How to tell which length a spanning label covers, without using its number | Milestone 2 |
| `Ratio` | Its meaning on every piece, at endpoints, and on reversed segments | Milestone 2 |
| Other annotation types | General line and curve labels, tags, MText, multileaders and dimensions, also in paper space and blocks | Milestones 2 and 4 |
| Label states | Hidden components, tags, frozen layers, annotation scales, block components with attributes | Milestone 2 |
| External references | Loading does not open, change or synchronize referenced drawings | Before any real drawing |
| Data references | The same for data-referenced alignments, surfaces and other Civil objects | Before any real drawing |
| Linked files | The same for PDF and DGN underlays, images, point clouds and data links. The probe does not detect these | Before any real drawing |
| Unsaved changes | Detection that does not rest on `DBMOD` alone, which other add-ins can reset. A file replaced on disk after opening is caught too | Milestone 2 |
| File location | Whether drawings on network drives are allowed. The probe refuses them | Milestone 2 |
| Failure recovery | Damaged, password-protected and locked files, one unreadable object, and a failure partway through | Milestone 2 |
| Scale | Time and memory for hundreds and thousands of labels, and memory after repeated runs | Milestone 2 |
| Fresh results | Dynamo and Dynamo Player always rerun the check | Before the first production node |
| Environments | Other computers, Civil 3D 2027, and sessions with other add-ins loaded | Before release |
| Packaging | No experimental node in the package, a new version number, and the QA Core DLL included | Before release |
