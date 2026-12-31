# Session handoff

Last updated 2026-12-31, at the end of the session in which Milestone 1 step 5 was accepted.

## Where things stand

- **Goal:** a QA suite for subdivision plats. The first feature checks that displayed dimensions add up.
- **Milestone 0:** accepted and cleaned up. The [regression checks in Civil 3D](milestone-0-regression.md) are open.
- **Milestone 1:** the [design](milestone-1-proposal.md) is approved in principle. Steps 1 to 5 are accepted. The
  [comparison finder](milestone-1-proposal.md#the-finder-as-implemented) finds and evaluates the comparisons on a line, but does not
  judge the line. **Do not implement step 6 before the user has approved its design.**
- **Step 6B**, whether all labels can be right at once, is [designed](milestone-1-consistency-design.md) (revision 2, approved in
  principle) but not authorized. A search that records strictness as yes or no would miss conflicts. The design explains why.
- **Git:** branch `milestone-0-annotation-probe`, pushed to `origin` at the end of that session. The GitHub repository is
  **public**. Nothing is merged into `main`. Push or merge only when the user asks for it.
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
  and only one random line in about 170,000 showed it ([details](testing.md#the-defect-in-the-finder)).
- Comparisons that follow from others are kept. A High one can still be missing from the list, so **step 6B has to make sure that
  [no High stays hidden](milestone-1-consistency-design.md#required-no-hidden-high)**.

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
2. **First thing next session:** check [candidates 69 and 70](testing.md#the-defect-in-the-finder) by hand. If they are right, they become
   numbered reference cases, with coverage and the other results for the line worked out as well.
3. Approval of the step 6 design, once it is written.

## Next steps

1. The user reviews candidates 69 and 70.
2. Plan and design step 6, without code: coverage, confidence of the line, [issues and suggested review
   locations](milestone-1-proposal.md#7-from-comparisons-to-findings), and [identity and order](milestone-1-proposal.md#10-identity-and-order).
   Proposed acceptance: every hand-worked case matches; coverage equals the reference on every generated line; grouping drops nothing;
   assumed labels never complete the coverage; and nothing can say "agrees without reservation" before step 6B.
3. After approval, step 6. Then step 6B, before anything may pass.
4. Before Milestone 2: work out how to establish a spanning label's extent, and go through
   [what production use still requires](roadmap.md#required-before-production-use).
