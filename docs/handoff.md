# Session handoff

Last updated 2026-12-31, after Milestone 1 step 5.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** the [design](milestone-1-proposal.md) is approved in principle. Steps 1 to 4 are accepted. Step 5, the
  [comparison finder](milestone-1-proposal.md#the-finder-as-implemented), is done and waits for review. It finds and evaluates the
  comparisons on a line, but does not judge the line. **Do not start step 6 without approval.**
- **Step 6B**, whether all labels can be right at once, is [designed](milestone-1-consistency-design.md) (revision 2, approved in
  principle) but not authorized. A search that records strictness as yes or no would miss conflicts. The design explains why.
- **Git:** local commits only, on `milestone-0-annotation-probe`. Nothing is pushed or merged. Do neither without explicit
  approval.
- **Baseline:** 199 existing and 1,386 QA Core tests pass, none is skipped, with three known MSB3277 warnings. See
  [testing.md](testing.md).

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
- Removing every assumed label must leave the established comparisons exactly as they were. The finder therefore searches twice.
- That the answer to a disputed comparison is known does not mean that both sides are settled. The finder got this wrong at first,
  and only one random line in about 170,000 showed it.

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
2. Review of step 5.

## Next steps

1. After approval, step 6: coverage, issues, suggested review locations and order. Then step 6B, before anything may pass.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
