# CivilDynamoTools.Diagnostics

C#/.NET 10 Dynamo package for Civil 3D 2026. Today it inspects parcel topology and creates angle
labels. It is being extended into an engineering QA suite for subdivision plats, starting with
verification of displayed dimension arithmetic.

Read these before changing anything:

- [docs/handoff.md](docs/handoff.md): where things stand and what comes next. **Start here**
- [docs/architecture.md](docs/architecture.md): structure, requirements, decisions, what is still unverified
- [docs/roadmap.md](docs/roadmap.md): milestones and **current status**
- [docs/testing.md](docs/testing.md): what the tests show, and how to add reference cases

## Security and confidentiality

This is developed in a professional engineering environment. These rules are not optional.

- Work only inside this repository. Installed Autodesk assemblies and the .NET SDK may be read.
- Do not access network drives, other projects, real drawings, external references or company data. The finished
  application may read drawings from network drives. **That never allows Claude to**, not even to develop or test it.
  See [the decision](docs/architecture.md#development-access-and-runtime-access).
- No network requests, dependency downloads, telemetry, automatic exports or persistent logs.
- Never put company names, client or project information, real drawing data or company-specific
  configuration (layer names, style names, paths) in code, tests or documentation. Use synthetic
  values such as `EXAMPLE-BOUNDARY`.
- Real drawing snapshots never enter version control.
- Do not launch or control Civil 3D. The user runs all live experiments and returns sanitized results.
- Do not change machine-wide configuration.
- Use PowerShell with explicit local paths, not Git Bash or `~`: the home folder can be a network drive. Before any
  Git command, set `$env:HOME = $env:USERPROFILE` and `$env:GIT_CONFIG_GLOBAL = 'NUL'`, and check that
  `USERPROFILE` is on `C:`.

## Working rules

- Commit or push only when the user explicitly asks.
- Work one milestone at a time and stop for review at the end of each.
- The five existing `Parcel.*` nodes are in production use. Preserve their names, inputs and behavior.
- QA code is read-only towards drawings. Never explode a label in the active drawing: it writes to it. Use the
  [isolated database](docs/architecture.md#extraction-an-isolated-database).
- Everything in `development/` is for scratch drawings only and must never ship in the production package.
- Each production QA feature is **one thin node** over the QA engine, such as `QA.MathChecks`. See
  [docs/architecture.md](docs/architecture.md#one-node-per-feature).
- Never describe Civil 3D runtime behavior as verified until the user has confirmed it live. Metadata
  shows that a member exists, not what it does.
- Report what could not be evaluated. Silence must never look like success.
- Never present a value calculated from geometry as text read from the drawing.

## Build and test

`AUTOCAD_ROOT` and `CIVIL3D_ROOT` must be set and point to a local installation. **Check them first:**
without them, `Directory.Build.props` falls back to an `H:` path, which can be a network drive.

```powershell
Test-Path "$env:AUTOCAD_ROOT\AcDbMgd.dll"; Test-Path "$env:CIVIL3D_ROOT\AeccDbMgd.dll"   # both True
dotnet build civil3dNodes.slnx -c Release --no-restore
dotnet test civil3dNodes.slnx -c Release --no-build
.\package\Build-Package.ps1                                                        # production, into dist\
.\development\CivilDynamoTools.Development\Build-DevelopmentPackage.ps1            # diagnostics, into dist-development\
```

The full tests take 5 to 9 minutes. For a quick run while working, add `--filter "Category!=Exhaustive"`. Run all of them
before a commit. After changing the production arithmetic, the comparison finder or how a line is judged, also run
`tests\Test-ProductionFaults.ps1` with `-Area Arithmetic`, `Discovery` or `Assessment`.

The development project is not in the solution, so build it too after changing the files it shares with `src/`.

Baseline: three MSB3277 warnings, explained in [docs/architecture.md](docs/architecture.md#build-warnings).
Do not suppress them. Any other warning is new and needs attention.

## Code conventions

- Autodesk types stay in `src/CivilDynamoTools.Diagnostics`. COM (`dynamic`) stays in its `Interop/` folder.
- `src/CivilDynamoTools.QA.Core` has no Autodesk, Dynamo or package references. It throws on mistakes by the calling code.
  Defects in a drawing never throw: they are kept as evidence and reported.
- Logic that can be written without Autodesk types should be, so it can be unit-tested.
- Every public type in the node assembly can appear in the Dynamo library. Keep everything except
  node classes `internal`.
- Tests assert independently worked-out answers, not whatever the implementation returns. No code may calculate the expected
  results of a reference case.
- Comments explain why, not what.
