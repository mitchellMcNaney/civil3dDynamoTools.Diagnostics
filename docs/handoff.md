# Session handoff

Last updated 2026-12-30, after approval of the Milestone 1 design in principle.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** revision 3 of the [design](milestone-1-proposal.md) is approved in principle. Only steps 1 and 2 (models,
  and [reference cases](milestone-1-reference-cases.md) as data) are authorized. **Do not write any comparison algorithm.**
- **Git:** local commits only, on `milestone-0-annotation-probe`. Nothing is pushed or merged. Do neither without explicit
  approval.
- **Baseline:** 199 tests pass, with three known MSB3277 warnings.

## What was settled

- Civil 3D only gives a label's displayed text when the label is exploded, and exploding writes to the drawing.
- Doing it in an in-memory copy of the saved file works and left the active drawing unchanged.
- Parcel geometry can be read from that same copy, so one source supplies everything.
- A label's anchor does not tell you which length it displays.
- The finished application may read network drives. Claude may not.
- Two dimensions ending at one point may need a comparison from **several** starts, because an earlier point does not always
  lead to a later one. The first version of the algorithm missed this (reference case 41).

Evidence and limits are in [architecture.md](architecture.md#what-the-live-experiments-have-shown).

## Watch out for

- The first of the two commits contains code that writes to the active drawing. Never distribute a build of it.
- `HOMEDRIVE` is a network drive on the development computer. Follow the Git rule in `CLAUDE.md`.
- Check `AUTOCAD_ROOT` and `CIVIL3D_ROOT` before building, or the build can fall back to a network drive.
- The user runs everything in Civil 3D. Claude does not open drawings.

## Waiting for the user

1. The [regression checks](milestone-0-regression.md): the five `Parcel.*` nodes, development revision 4, and package
   separation.
2. Independent review of the revised proof and the reference cases, before step 3.
3. The [open questions](milestone-1-proposal.md#15-decisions) in the Milestone 1 design.

## Next steps

1. After approval, implement Milestone 1 in the order the design gives. The user reviews the reference cases, then the
   exhaustive reference implementation, before the engine is written.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
