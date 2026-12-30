# Session handoff

Last updated 2026-12-30, after the Milestone 0 cleanup.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up.
- **Milestone 1:** approved in principle. Its [detailed design](milestone-1-proposal.md) is waiting for the user's
  review. **Do not start implementing it.**
- **Git:** two local commits on `milestone-0-annotation-probe`: the experiments, then the cleanup. Nothing is pushed
  or merged. Do neither without explicit approval.
- **Baseline:** 199 tests pass, with three known MSB3277 warnings.

## What was settled

- Civil 3D only gives a label's displayed text when the label is exploded, and exploding writes to the drawing.
- Doing it in an in-memory copy of the saved file works and left the active drawing unchanged.
- Parcel geometry can be read from that same copy, so one source supplies everything.
- A label's anchor does not tell you which length it displays.
- The finished application may read network drives. Claude may not.

Evidence and limits are in [architecture.md](architecture.md#what-the-live-experiments-have-shown).

## Watch out for

- The first of the two commits contains code that writes to the active drawing. Never distribute a build of it.
- `HOMEDRIVE` is a network drive on the development computer. Follow the Git rule in `CLAUDE.md`.
- Check `AUTOCAD_ROOT` and `CIVIL3D_ROOT` before building, or the build can fall back to a network drive.
- The user runs everything in Civil 3D. Claude does not open drawings.

## Waiting for the user

1. Run the five `Parcel.*` nodes from the rebuilt production package once in Civil 3D.
2. Run development revision 4 once on the scratch drawing. `IsolatedTest` should give the same `ResultDigest` as
   revision 3 if the drawing has not changed.
3. Review the Milestone 1 design and answer its open questions.

## Next steps

1. After approval, implement Milestone 1 in the order the design gives, starting with the reference cases.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
