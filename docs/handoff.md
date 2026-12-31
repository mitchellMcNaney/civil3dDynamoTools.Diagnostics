# Session handoff

Last updated 2026-12-31, after Milestone 1 step 4.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** the [design](milestone-1-proposal.md) is approved in principle. Steps 1 to 3 are accepted. Step 4, the
  [production arithmetic](milestone-1-proposal.md#the-arithmetic-as-implemented), is done and waits for review. It works only on
  comparisons that are supplied to it. **Do not start step 5, which chooses comparisons, without approval.**
- **Step 6B**, whether all labels can be right at once, is [designed](milestone-1-consistency-design.md) (revision 2, approved in
  principle) but not authorized. A search that records strictness as yes or no would miss conflicts. The design explains why.
- **Git:** local commits only, on `milestone-0-annotation-probe`. Nothing is pushed or merged. Do neither without explicit
  approval.
- **Baseline:** 199 existing and 1,241 QA Core tests pass, with three known MSB3277 warnings. One test is skipped on purpose:
  production cannot choose comparisons yet. See [testing.md](testing.md).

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
- A difference that relies on an assumed extent is at most a Warning, whatever its size. Its size is kept.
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
2. Review of step 4, of revision 2 of the step 6B design, and of the reference cases 67 and 68.
3. Two points [to confirm](milestone-1-proposal.md#15-decisions) in the design.

## Next steps

1. After approval, step 5: choosing the comparisons, checked against the reference implementation for every stretch.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
