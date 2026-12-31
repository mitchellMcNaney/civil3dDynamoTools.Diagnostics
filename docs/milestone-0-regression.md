# Milestone 0 regression checks in Civil 3D

**Status: open.** The user runs these. They must pass before anything is merged into `main` or distributed.

Use synthetic scratch drawings on a local drive. Do the parts in this order.

| Package | Folder to add in Dynamo | Nodes |
| --- | --- | --- |
| Production | `C:\Dev\DynamoNodeDev\dist` | `Parcel.*` |
| Development | `C:\Dev\DynamoNodeDev\dist-development` | `AnnotationProbe.*` |

## 1. Prepare

1. **Avoid two copies of the production package.** An installed copy has the same name, version and assembly identity as
   the one in `dist`. If both are found, you cannot tell which one ran. Note your current Dynamo package paths, then make
   the installed copy unavailable for the test. If it is in Dynamo's own packages folder, close Civil 3D and move its
   folder somewhere else. Put it back afterwards.
2. Make **two copies** of the scratch drawing: one for part 3, and a disposable one for part 4.
3. Confirm the package contents in PowerShell. The first line must be `False` and the second `True`:

   ```powershell
   cd C:\Dev\DynamoNodeDev
   Select-String -Path "dist\*\bin\*.dll" -Pattern AnnotationProbe -SimpleMatch -Quiet
   Select-String -Path "dist-development\*\bin\*.dll" -Pattern AnnotationProbe -SimpleMatch -Quiet
   ```

   No output at all from the first line also means "not found".

## 2. Package separation

1. In Dynamo, open **Preferences > Package Settings > Node and Package Paths** and add only `dist`. Restart Civil 3D.
2. Search the library. All five `Parcel` nodes appear, and `AnnotationProbe` **does not**.
3. Add `dist-development` too and restart. `AnnotationProbe` has exactly `Survey`, `Inspect` and `IsolatedTest`. The five
   `Parcel` nodes are still there, and Dynamo reports no load conflict.

The assemblies have different names and share no public types, so no conflict is expected. This has not been seen live yet.

## 3. Read-only checks

Use the first copy. Set Dynamo to **Manual** run mode, and place no `Label` nodes in this graph.

1. With the drawing closed, record its hash: `Get-FileHash "<path to the copy>"`.
2. Open it, check that `DBMOD` is 0 (8, 16 or 24 only means that the view changed), and start with an empty graph.
3. Run `AnnotationProbe.IsolatedTest` with:

   | Input | Value |
   | --- | --- |
   | `handle` | empty |
   | `run` | true |
   | `refresh` | a new number |
   | `maxLabels` | 25 |
   | `readGeometry` | true |
   | `includeTextShapes` | false |

4. Compare with revision 3:

   | Output | Expected |
   | --- | --- |
   | `ProbeRevision`, `Status` | 4, Finished |
   | `ActiveDrawingChanged` | false |
   | Labels | 15 selected, 15 with text, 15 identical to active |
   | Proxies, failures | 0, none |
   | Geometry | 5 parcels in both, 23 elements, 7 segments, topology identical |
   | COM owners | All from the isolated database |
   | Numbers in text | `OnlyPiece` 6, `RatioPiece` 6, `WholeSegment` 1, `OneUnitOff` 1, `NoMatch` 2 |
   | Same as active | Fingerprint, version ID and update time: yes. Handle seed: no |
   | `ResultDigest` | Same as revision 3, if the drawing has not been saved since. Compare it yourself and do not share it |

   Times may differ. The report no longer mentions a working database switch.
5. Run `Survey` once, and `Inspect` with one label's handle. Neither has a `runExplode` input. Both should show no change
   in `ReadOnlyAudit`. They no longer give the displayed text of Civil 3D labels.
6. Run `Parcel.SegmentReferenceCounts`, `Parcel.SegmentOrder` and `Parcel.Corners` on one lot and on the larger parcel. No
   errors, and the same results as your installed version.
7. Check `DBMOD` again. **Close without saving** and compare the hash. It must be the same.

## 4. Label nodes

**`LabelAngles` and `LabelSiteAngles` change the drawing on purpose.** Use only the disposable copy, in a new session.

1. Select one lot. Run `Parcel.LabelAngles` with `skipRightAngles` **false**. Square lots get no labels otherwise.
   `LabelsCreated` should be more than 0, and the labels should look right.
2. Run it again by changing `offset` slightly. `PreviousLabelsDeleted` should equal the first `LabelsCreated`, with no
   doubled labels.
3. Run `Parcel.LabelSiteAngles` twice, with `skipRightAngles` and `skipExteriorCorners` false. Check the same things.
4. Other text and Civil 3D labels must be unchanged. Close without saving and delete the copy.

## 5. Restore

Put your original Dynamo paths and installed package back, and remove `dist-development`.

**Please report:** pass or fail for each part, plus the `Shareable` text from step 3.3. Do not send handles, paths,
`ResultDigest` or other outputs.
