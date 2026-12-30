# Development-only diagnostics

Dynamo nodes for finding out what Civil 3D exposes. **For synthetic scratch drawings only. Never distribute them.**
They are not in the solution or the production package.

| Node | What it does |
| --- | --- |
| `AnnotationProbe.Survey` | Counts the annotations in model space and reads their properties |
| `AnnotationProbe.Inspect` | Reads everything available from one annotation |
| `AnnotationProbe.IsolatedTest` | Loads the saved drawing into memory, explodes labels there to get their displayed text, and discards it |

They only read the active drawing. `IsolatedTest` refuses drawings that have unsaved changes, that contain external
or data references, or that are not on a local fixed drive. It does **not** detect images, underlays or other linked
files.

## Build

`AUTOCAD_ROOT` and `CIVIL3D_ROOT` must point to a local installation. Close Civil 3D first if it has loaded these
nodes, because it locks the DLL.

```powershell
.\development\CivilDynamoTools.Development\Build-DevelopmentPackage.ps1
```

The result is in `dist-development\`. It is separate from `dist\` so that adding the production folder to Dynamo
never loads these nodes. Expect the same three MSB3277 warnings as the main build.

## Load

1. In Dynamo, open **Preferences > Package Settings > Node and Package Paths** and add `dist-development`.
2. Restart Civil 3D and Dynamo. The nodes appear under `CivilDynamoTools.Development`.
3. Remove the path again when you finish testing.

Graphs made with revision 3 or earlier need these nodes placed again: the assembly, namespace and some inputs changed.

## Sharing results

Only the `Shareable` output is sanitized. Every other output, including `ResultDigest`, comes from drawing content
and must stay on the machine.
