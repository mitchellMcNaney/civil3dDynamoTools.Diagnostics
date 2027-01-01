# Architecture

Statements here are marked where it matters:

- **Confirmed**: demonstrated by existing code that has run in Civil 3D, or by a direct check.
- **Metadata**: the member exists in the installed Autodesk assemblies. Its behavior is not proven.
- **Hypothesis**: believed, not yet tested.

## Objective

Give drafters and reviewers a reliable check of subdivision plats inside Civil 3D. The first feature
adds up *displayed* dimensions that describe the same physical extent and reports where they disagree.

This package is one of two independent applications. The other reviews published PDFs. Both should
eventually contribute to one report, but each must stay useful and testable alone. Everything runs
locally and offline.

## Existing structure

```text
Dynamo input
  -> Interop/ParcelUnwrapper          any wrapper -> ObjectId
  -> Interop/ParcelTopologyReader     managed Parcel -> COM ParcelLoops -> plain data
  -> Topology/LoopSegmentMapper       -> LoopSegment
  -> Geometry: SegmentOrderAnalyzer -> ParcelCornerAnalyzer -> AngleLabelPlanner
  -> Annotation/AngleLabelWriter      MText + XData (the only code that writes to a drawing)
  -> Models/*Output                   dictionaries for Dynamo
```

| Project | Role |
| --- | --- |
| `CivilDynamoTools.Diagnostics` | Dynamo nodes and all Autodesk access |
| `CivilDynamoTools.Diagnostics.Geometry` | Geometry logic with no Autodesk references |
| `CivilDynamoTools.Diagnostics.Geometry.Tests` | Unit tests |
| `CivilDynamoTools.QA.Core` | QA models and checks. No Autodesk, Dynamo or package references. Holds models and input checks (`Lines`, `Results`), the arithmetic of one comparison (`Arithmetic`) the [comparison finder](milestone-1-proposal.md#the-finder-as-implemented) (`Discovery`), and [what the comparisons mean for the line](milestone-1-step-6-design.md) (`Assessment`). Its entry point is `LineReviewer.Review`. It cannot pass a line yet, and nothing uses it |
| `CivilDynamoTools.QA.Core.Tests` | Its unit tests, the reference cases, and the exhaustive reference implementation. That one never ships, and the production engine must not share code with it |
| `development/CivilDynamoTools.Development` | Development-only diagnostic nodes. Not in the solution or the production package |

The node assembly references no Dynamo assembly, so another host could reuse its code later.

## Confirmed engineering requirements

**Values**

- Arithmetic uses displayed values exactly as written, with exact decimal arithmetic. Measured
  lengths never silently replace them.
- Manual overrides are preserved. Missing dimensions are never invented.
- Plats can show platted (P) and measured (M) distances. When both are present, (M) is primary and
  (P) is kept as context. Ambiguous cases stay identifiable.
- A value shown only as (P) is left out of measured arithmetic and reported as a coverage limitation. It never
  stands in for a missing measured value. A difference between (P) and (M) is not a contradiction.
- The displayed precision is kept separately from the value: 225.0 and 225.00 are equal but not the same.
- Unusual differences between displayed and drawn distances are flagged for review. Scale
  corrections are never applied automatically.

**Severity** is separate from cause and from confidence.

| Situation | Initial severity |
| --- | --- |
| Discrepancy compatible with rounding | Warning |
| Discrepancy exactly at the rounding limit, which depends on how midpoints are rounded | Warning, with an explanation |
| Discrepancy not compatible with rounding | High |
| Different measured values for the same established extent, shown to the same precision and unit | High at any size, even 0.01. Comes before the rounding rows |
| Equal values shown to different precision | Informational |
| Likely stale or incorrect override | High |
| Potential missing dimension | Warning |
| Ambiguous association | Informational or coverage notice |
| Unsupported annotation | Coverage notice |

A 0.01 ft mismatch is a legitimate finding even when every dimension is correctly rounded. Rounding
is the most common cause of real dimension errors, so these are always reported. Severity uses a fixed rounding limit, not
statistics.

**Comparisons**

- A passing comparison never hides a failing one inside it. Two errors that cancel in the overall are both reported.
- Dimensions from both sides of a line may be combined where single-side comparisons leave a dimension unchecked, even if
  one side is complete. Extents must be established and cover every part exactly once. The result says it is mixed.
  Same-side groups are preferred when they check the same thing. Values never influence which comparisons are made.
- Equal totals never justify a combination. Identical and contradictory duplicates are told apart, and both
  annotations are kept.
- If a comparison would need a choice between different values, at any precision, it is unresolved. Other comparisons
  continue.
- Relationships that can be checked only by subtraction are deferred. They are reported as unsupported, never as passing.
- **A line passes only if all its labels can be right at once**, given their rounding and the order of the points. Labels
  can agree in pairs and still be impossible, such as a part longer than the whole. The check is
  [designed](milestone-1-consistency-design.md), not implemented. No node may report a pass before it exists.
- An assumed extent never disputes, replaces or blocks an established one. A difference that relies on one is at most a
  Warning, and it never completes the coverage. Removing every label with an assumed extent leaves the established
  comparisons exactly as they were.
- Established findings are grouped into issues as if assumed labels did not exist. An assumption never changes them or their suggested
  review locations.
- Full coverage alone never means a pass.
- Comparisons that follow from others are kept if the finder lists them. Even so, a High one can be missing from the list. The line
  as a whole must still be High. [Step 6B](milestone-1-consistency-design.md#required-no-hidden-high) has to ensure that.
- "Compatible with rounding" describes one comparison. It says neither that rounding is the cause, nor that the whole
  line is consistent.
- Arithmetic never proves which label is wrong. A High finding may suggest where to look first, and keeps all
  contributing labels as evidence.
- Unmarked distances count as measured, and are recorded as inferred.
- Points within 0.05 ft ([configurable](milestone-1-step-6-design.md#settings)) are noted as suspicious. That never connects or merges them.
- One finding never hides another that needs its own action. Related failures are grouped, not removed.

**Coverage**

- A review with incomplete coverage is never reported as complete.
- Evaluated, agreeing, established and adjustable are four separate answers. A comparison that relies on an assumed
  extent has low confidence, never leads to a rounding recommendation, and never counts as an unqualified success.
- Hidden text, suppressed components, frozen layers and non-plotting annotations are handled explicitly. Being
  visible in model space is never presented as proof of being visible on the published plat.
- Placeholder text inside symbol blocks never silently becomes a dimension.

**Protection**

- Boundary dimensions are never recommended for adjustment. Overall dimensions are protected by default.
- The boundary layer is important evidence, combined with topology, annotation and geometry. Objects
  may be on the wrong layer. The layer name is local configuration, for example `EXAMPLE-BOUNDARY`.
- Uncertain classifications are excluded from recommendations until resolved.
- Protected dimensions are still verified.

**Scope**

- Same-line comparisons come first. Centerline and right-of-way cross-checks are deferred.
- Tables are deferred. Tagged annotations are identified where practical and reported as unsupported.
- External and data references are never modified or synchronized.

**Running**

- QA must never damage or unintentionally modify a production drawing.
- Dynamo Player is the main way end users run QA.
- Every run must give fresh results, without the user changing a refresh input. How to do this is not decided.
  Results should also show when the file was saved and checked, so an old result is recognizable.
- QA never silently reviews an outdated revision of the drawing.
- Recommendations are advisory. QA never applies them.

## Approved decisions

1. **A separate QA Core** with no Autodesk references, plus its test project. It rejects mistakes by the calling code and
   keeps defects in the drawing as evidence. See [the rules](milestone-1-proposal.md#2-input-checks).
2. **Immutable snapshots.** Extraction records raw facts once. Interpretation and checks work only on
   the snapshot, so they can be tested without Civil 3D. Snapshots are not saved automatically. Extracted facts
   are kept apart from inferred relationships, and every value keeps its source.
3. **A dimension graph per straight line.** Points along the line are nodes, displayed dimensions are
   edges, and a comparison is two routes between the same two points.
   - Contradictory duplicates are kept as evidence.
   - Routes must be geometrically meaningful. Arbitrary combinations are not comparisons.
   - Side, source and physical extent are preserved.
4. **Association never depends on the number matching.** Otherwise a transposed value would appear
   "unassociated" instead of wrong.
5. **Suspicious short segments and other possible defects are preserved**, not cleaned up.
6. **QA ships in the existing package**, targeting the .NET 10 build of Civil 3D 2026.
7. **PDF corroboration is part of the design.** The published PDF is the final authority on what was
   published, and later provides the evidence of what was visible.
8. **One node per production QA feature (permanent).** See below.
9. **QA checks the saved drawing.** If there are unsaved changes, the check stops and asks the user to
   save. QA never saves for them. View-only changes are ignored. `DBMOD` helps detect unsaved changes but
   does not prove that the file and the open drawing match.
10. **QA never explodes labels in the active drawing**, not even with rollback. See
    [the evidence](#exploding-writes-to-the-drawing).
11. **QA extracts from an isolated in-memory copy of the saved drawing.** See
    [extraction](#extraction-an-isolated-database). Approved as the preferred architecture on the strength of
    one synthetic drawing. That is not approval for unrestricted production use.
12. **Network drives: allowed for the finished application, never for development.** See below.

### Development access and runtime access

These are two different permissions. **One never implies the other.** This is a permanent decision.

| | Claude and the development environment | The compiled application, run by a user in Civil 3D |
| --- | --- | --- |
| Network drives | **Prohibited**, mapped or UNC, including while developing network support | Allowed by design, because drawings are normally stored there. Not implemented yet |
| Drawings | None, ever | The selected or active saved drawing, and separately approved dependencies |
| Permissions used | Local files in this repository | The user's own Windows permissions |

The application must never:

- list network drives or scan unrelated folders
- handle credentials or impersonate another user
- change, save or synchronize a drawing or its references
- upload drawing data, use cloud or external AI services, or send telemetry
- leave temporary copies of a drawing, or store its extracted contents automatically

Until network support has been investigated and validated on its own, the development nodes keep refusing anything
that is not on a local fixed drive.

### One node per feature

A standard check is one node. The completed dimension arithmetic feature, for example, is
`QA.MathChecks`. Users never wire separate extraction, interpretation, geometry, arithmetic, accuracy
and recommendation nodes together.

Each production feature:

- has a single, intuitive entry point, minimal configuration and sensible defaults
- does all of its own internal processing
- returns consolidated findings, recommendations and coverage
- works on its own, and can also be run through a unified QA interface

Nodes stay thin. The complexity belongs in the QA engine, which stays modular, with separate
responsibilities and independently testable parts. A later, optional `QA.RunAll` runs every applicable
check and extracts the drawing data once for all of them. The immutable snapshot (decision 2) is what
makes that sharing possible, so checks take a snapshot and never read the drawing themselves.

Several diagnostic or experimental nodes are acceptable during development, in the development-only assembly.
They are not a model for production nodes.

## Extraction: an isolated database

1. Check that the drawing is saved and eligible.
2. Load the saved DWG into a separate, disposable in-memory database. No copy is written to disk.
3. Extract geometry, topology, displayed text, overrides and relationships from it.
4. Build an immutable, Autodesk-independent snapshot.
5. Dispose of the database without saving it.
6. Run the calculations and checks on the snapshot.
7. Return consolidated findings through one node per feature.

Everything comes from the same database, so nothing has to be matched against the active drawing.

What must still be proven before real drawings are used is listed in
[roadmap.md](roadmap.md#required-before-production-use).

## What the live experiments have shown

All of this comes from **one synthetic drawing** with 5 parcels and 15 parcel segment labels, in Civil 3D
13.8.0.1873. Experiment details are in [roadmap.md](roadmap.md#milestone-0-experiments).

### The isolated database works

Observed in one single-label run, one 15-label run, and three 15-label runs that also read geometry:

- All 15 labels gave their displayed text, with no failures. All six reference cases matched the screen:
  100.00, 60.01, a typed 75.01, a wrong typed 45.00, a spanning 225.01, and a combined bearing with
  100.00 (M) and 100.02 (P).
- Civil 3D objects loaded as native objects, with no proxies.
- No document lock was taken and the working database was not switched.
- The active drawing showed no change events, no handle seed change, no block count change and `DBMOD` 0
  before and after. The file hash was unchanged.
- Every COM parcel and segment object belonged to the isolated database. A control check on the active
  drawing gave the expected answer, so the test can tell them apart.
- Topology was identical to the active drawing: 5 parcels, 23 elements. That agrees with a hand count of four
  lots with 4 sides each, plus a larger parcel with 3 undivided sides and one side in 4 pieces.
- Text and positions were the same in every 15-label run. The digest used to compare runs covers only those.
  Topology was compared with the active drawing separately in each geometry run.

| Milliseconds | Run 1 | Run 2 | Run 3 |
| --- | --- | --- | --- |
| Load file | 332.5 | 264.6 | 214.1 |
| Extract text (15 labels) | 16.4 | 13.4 | 11.6 |
| Read geometry | 499.7 | 148.3 | 143.4 |

Geometry times include reading the active drawing for comparison, which production would not do. None of
these figures predict the time for a full plat.

The 16 distances in the 15 labels were also compared with the drawn lengths:

| Result | Count | Meaning |
| --- | --- | --- |
| `OnlyPiece` | 6 | Matches a segment that has only one piece |
| `RatioPiece` | 6 | Matches the piece that `Ratio` points to, in a segment with several |
| `WholeSegment` | 1 | Matches the whole segment |
| `OneUnitOff` | 1 | Off by one in the last displayed place |
| `NoMatch` | 2 | Matches nothing |

The file and the open drawing had the same fingerprint, version ID and update time, but
[not the same handle seed](#the-handle-seed-differs-between-the-two-databases). These values may help to detect
a mismatched revision. No experiment has yet shown that they differ when the revisions differ.

### Exploding writes to the drawing

Civil 3D evaluates a label's text when the label is exploded. Doing that in the active drawing gave:

| Condition | Result |
| --- | --- |
| Three variants without a document lock | No error, no objects |
| Label alone, with a write lock | One block reference. Its definition held MText with the displayed text. 44.7 ms |

The locked call added four objects (a block definition, its begin and end markers, and the MText) and
modified existing ones, including the block table. Discarding the transaction removed the additions, but the
**handle seed did not go back**. `DBMOD` was already 21, so that run could not show whether the drawing was
newly marked as modified. Effects on undo history and other add-ins are unknown.

### The handle seed differs between the two databases

Just after loading, the isolated database's next handle was not the same as the active drawing's, although
the drawing had no unsaved changes. The active seed did not move during any run.

- It is **not a sign of damage**. Both databases found the same labels by handle, with identical properties
  and topology.
- The cause is not known. Either opening the drawing in the editor assigns handles, or loading it does. The
  probe reported only that the values differ, not which was higher.
- **Equal seeds cannot be used to test whether two databases are the same revision.**

### Labels, anchors and extents

- Typed overrides can be read without exploding. One component can mix live fields, typed numbers and
  (M)/(P) markers.
- Two labels with the same style, on the same segment, both with `SpanOutsideSegments` on and both with a
  `Ratio` pointing to piece 1, displayed different lengths: one piece and the whole segment. One was flipped
  and the other was not.
- So neither `SpanOutsideSegments` nor `Ratio` says what length is displayed. `Ratio` gives at most the
  label's **anchor**. The **extent** must be established and stored separately.
- A label is identified by its own handle and component, never by its segment.

**Hypotheses, not established**

- `Ratio` is the piece index plus the position along that piece. The six `RatioPiece` matches support this for one
  drawing. Reversed segments and labels exactly at a vertex are untested.
- The displayed extent depends on which side of the line the label is on. `Flipped` alone must not decide it.
- Without write access, Explode cannot create its block, so it returns nothing.

Extracted text is what the *drawing* displays. Viewports, frozen layers and plotting can make the
*published* plat different.

## Development-only diagnostics

`Survey`, `Inspect` and `IsolatedTest` live in their own assembly and package, for synthetic scratch drawings. How
to build and load them is in `development/CivilDynamoTools.Development/README.md`.

- The production package script deletes the old package before building, and fails if a packaged DLL contains
  development code.
- The production COM readers are compiled into the development assembly from the same source files. Referencing the
  production DLL would load a second copy of it into Civil 3D.
- `LabelExploder` refuses to explode a label unless it is in the isolated database and that database does not belong
  to an open drawing.

Removed after Milestone 0, and kept only in Git history: `ExplodeTest`, the `runExplode` options, the
`CDTEXPLODE` commands and the working database switch. The first three could write to the active drawing.

**The current revision, 4, has not been run in Civil 3D.** The live results above come from revisions 2 and 3.
The way labels are exploded and read was kept, but the code around it was reorganized.

| Part | Later use |
| --- | --- |
| `LabelExploder`, `ChangeAudit`, `DrawingChecks`, `StepRunner` | Basis for the Milestone 2 extractor |
| `ComObjectIdentity` | Safety check in tests |
| `NumberFit`, `TextMask`, `ShareableReport` | Diagnostics only. Never use them in checks |

## Known limitations

- `ParcelTopologyReader` stops at the first unreadable object, and a parcel with no loops stops a
  site-wide run. QA needs per-object failures.
- `LoopSegment` drops length, handle and curve data.
- Reference counting is inside the COM reader and has no unit tests.
- `SegmentElementKey` matches endpoints by rounding to 6 decimals, so nearly identical points on
  either side of a rounding boundary do not match.
- "Referenced by one parcel" is a hint, not proof, that a segment is on the plat boundary.
- Comments in `ParcelTopologyReader` still describe confirmed behavior as unverified.
- Older Civil 3D 2026 updates are reported to host .NET 8, which cannot load this build.
- Dynamo may not rerun a node when only the drawing changed. Development nodes have a `refresh` input for this.
  Production nodes need a better answer.
- The parcel readers leave COM objects to the garbage collector. The isolated test forces a collection before
  disposing of the database. A production extractor should release them directly.

## Build warnings

The Release build gives three MSB3277 warnings: `WindowsBase`, `System.Drawing` and
`Microsoft.VisualBasic`. They have one cause. The project uses the base .NET reference pack, while
the Autodesk assemblies were built against the Windows Desktop versions. The development project gives the same three.

| Assembly | Base pack | Autodesk assemblies |
| --- | --- | --- |
| WindowsBase | 4.0.0.0 | 10.0.0.0 |
| System.Drawing | 4.0.0.0 | 10.0.0.0 |
| Microsoft.VisualBasic | 10.0.0.0 | 10.1.0.0 |

The compiled node assembly references none of the three, and Civil 3D loads the desktop runtime, so
no runtime effect is expected. They could become compile errors once WPF, ribbon or bitmap APIs are
used. The likely fix is a framework reference to `Microsoft.WindowsDesktop.App`. It is untested, and it needs
the matching reference pack to be installed locally. The warnings are not suppressed.

They do not need fixing before Milestone 1, which has no Autodesk references. Try the fix as a separate change
before Milestone 2.
