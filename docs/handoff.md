# Session handoff

Last updated 2026-12-30, at the Milestone 0 closeout review.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** experiments passed on one synthetic drawing. Waiting for the user to review the closeout.
- **Milestone 1:** proposed in [milestone-1-proposal.md](milestone-1-proposal.md). Not approved. Do not start it.
- **Git:** everything from Milestone 0 is **uncommitted** on the local branch `milestone-0-annotation-probe`.
- **Baseline:** 203 tests pass, with three known MSB3277 warnings.

## What was settled

- Civil 3D only gives a label's displayed text when the label is exploded, and exploding writes to the drawing.
- Doing it in an in-memory copy of the saved file works and left the active drawing unchanged.
- Parcel geometry can be read from that same copy, so one source supplies everything.
- A label's anchor does not tell you which length it displays.

Evidence and limits are in [architecture.md](architecture.md#what-the-live-experiments-have-shown).

## Watch out for

- **`ExplodeTest` writes to the active drawing.** `runExplode` on `Survey` and `Inspect` can too, if the drawing
  is locked. Both are in the package currently built in `dist`, which still says version 1.0.0. Do not
  distribute it.
- The isolated test refuses network drives and drawings with xrefs or data references. It does not detect
  images, underlays or other linked files.
- Check `AUTOCAD_ROOT` and `CIVIL3D_ROOT` before building, or the build can fall back to a network drive.
- The user runs everything in Civil 3D. Claude does not open drawings.

## Next steps

1. The user reviews the closeout findings.
2. With approval, commit Milestone 0 as it is, so the evidence is kept.
3. With approval, remove or separate the experimental code
   ([recommendations](architecture.md#the-annotation-probe-temporary)), rebuild the package, and check that the
   five `Parcel.*` nodes still work.
4. The user answers the open questions in the Milestone 1 proposal and approves it.
5. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
