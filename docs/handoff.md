# Session handoff

Last updated 2026-12-30, after Milestone 1 steps 1 and 2.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** revision 3 of the [design](milestone-1-proposal.md) is approved in principle. Step 1 (models in
  `CivilDynamoTools.QA.Core`) and step 2 ([reference cases](milestone-1-reference-cases.md) as test data) are done and
  waiting for review. **Do not start step 3 or write any comparison algorithm without approval.**
- **Git:** local commits only, on `milestone-0-annotation-probe`. Nothing is pushed or merged. Do neither without explicit
  approval.
- **Baseline:** 199 existing and 626 QA Core tests pass, with three known MSB3277 warnings. One test is skipped on purpose:
  it stands for the missing engine. See [testing.md](testing.md).

## What was settled

- Civil 3D only gives a label's displayed text when the label is exploded, and exploding writes to the drawing.
- Doing it in an in-memory copy of the saved file works and left the active drawing unchanged.
- Parcel geometry can be read from that same copy, so one source supplies everything.
- A label's anchor does not tell you which length it displays.
- The finished application may read network drives. Claude may not.
- Two dimensions ending at one point may need a comparison from **several** starts, because an earlier point does not always
  lead to a later one. The first version of the algorithm missed this (reference case 41).
- Comparisons that each fit rounding can be impossible together (cases 51 and 56). Whether to check that is an open question.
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
2. Independent review of the revised proof, the models and the reference cases, before step 3.
3. The [open questions](milestone-1-proposal.md#15-decisions) in the Milestone 1 design.

## Next steps

1. After approval, step 3: the exhaustive reference implementation, in the test project only. The user reviews it before
   the engine is written.
2. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
