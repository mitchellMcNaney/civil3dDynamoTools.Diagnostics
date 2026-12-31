# Session handoff

Last updated 2026-12-31, after Milestone 1 step 3.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** revision 4 of the [design](milestone-1-proposal.md) is approved in principle. Steps 1 and 2 are accepted.
  Step 3, the [exhaustive reference implementation](testing.md#exhaustive-reference-implementation), is done in the test
  project and waits for review. **Do not start step 4 or write any production comparison logic without approval.**
- **Step 6B**, whether all labels can be right at once, is [designed](milestone-1-consistency-design.md) but not authorized.
- **Git:** local commits only, on `milestone-0-annotation-probe`. Nothing is pushed or merged. Do neither without explicit
  approval.
- **Baseline:** 199 existing and 992 QA Core tests pass, with three known MSB3277 warnings. One test is skipped on purpose:
  it stands for the missing production engine. See [testing.md](testing.md).

## What was settled

- Civil 3D only gives a label's displayed text when the label is exploded, and exploding writes to the drawing.
- Doing it in an in-memory copy of the saved file works and left the active drawing unchanged.
- Parcel geometry can be read from that same copy, so one source supplies everything.
- A label's anchor does not tell you which length it displays.
- The finished application may read network drives. Claude may not.
- Two dimensions ending at one point may need a comparison from **several** starts, because an earlier point does not always
  lead to a later one. The first version of the algorithm missed this (reference case 41).
- Comparisons that each fit rounding can be impossible together (cases 51 and 56).
- Labels can all agree and still not fit into each other (case 59). Counting comparisons can never show it. Until step 6B exists,
  nothing may be presented as a pass.
- All labels can agree while a relationship that needs subtraction is wrong (case 58). That must never count as full coverage.

Evidence and limits are in [architecture.md](architecture.md#what-the-live-experiments-have-shown).

## Watch out for

- Commit `7be8699` contains code that writes to the active drawing. Never distribute a build of it.
- `HOMEDRIVE` is a network drive on the development computer. Follow the Git rule in `CLAUDE.md`.
- Check `AUTOCAD_ROOT` and `CIVIL3D_ROOT` before building, or the build can fall back to a network drive.
- The user runs everything in Civil 3D. Claude does not open drawings.
- After adding a project, restore only from the local package cache: `dotnet restore <project> --source <local cache>
  -p:NuGetAudit=false`. A plain restore can use the network.

## Waiting for the user

1. The [regression checks](milestone-0-regression.md): the five `Parcel.*` nodes, development revision 4, and package
   separation.
2. Review of step 3 and of the reference cases 59 to 66.
3. The two [open questions](milestone-1-proposal.md#15-decisions) in the design.

## Next steps

1. After approval, step 4: arithmetic, rounding and severity in production code, for comparisons entered by hand. Then step
   5, checked against the reference implementation.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
