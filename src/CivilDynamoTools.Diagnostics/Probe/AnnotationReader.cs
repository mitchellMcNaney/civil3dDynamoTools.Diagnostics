using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.DatabaseServices;
using Autodesk.Civil.DatabaseServices.Styles;
using CivilDynamoTools.Diagnostics.Interop;
using AcadEntity = Autodesk.AutoCAD.DatabaseServices.Entity;
using AcadTable = Autodesk.AutoCAD.DatabaseServices.Table;
using CivilEntity = Autodesk.Civil.DatabaseServices.Entity;
using CivilTable = Autodesk.Civil.DatabaseServices.Table;
using DBObject = Autodesk.AutoCAD.DatabaseServices.DBObject;
using Label = Autodesk.Civil.DatabaseServices.Label;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>Text that might be what the drawing displays. Unproven until compared with the screen.</summary>
internal sealed record TextCandidate(CandidateSource Source, string Text, bool PieceVisible, Point3d Position);

/// <summary>Everything read from one annotation. Holds drawing content, so it is for local output only.</summary>
internal sealed class AnnotationResult
{
    public required string Handle { get; init; }
    public required AnnotationCategory? Category { get; init; }
    public string RuntimeType { get; set; } = string.Empty;

    public List<TextCandidate> Candidates { get; } = new();

    /// <summary>Overrides, templates and raw contents: what the text is made from, not what it displays.</summary>
    public Dictionary<string, object?> TextSources { get; } = new();

    /// <summary>Values calculated from geometry. Never evidence of what is displayed.</summary>
    public Dictionary<string, object?> GeometryDerived { get; } = new();

    public Dictionary<string, object?> Properties { get; } = new();
    public List<Dictionary<string, object?>> Components { get; } = new();
    public List<string> LiteralOverrides { get; } = new();
    public HashSet<ProbeFlag> Flags { get; } = new();
    public List<ProbeFailure> Failures { get; } = new();

    /// <summary>Null when exploding was not requested or does not apply.</summary>
    public ExplodeTrace? Explosion { get; set; }

    public List<double> PieceLengths { get; } = new();
    public List<bool> PieceIsCurve { get; } = new();
    public int? RatioPiece { get; set; }
}

/// <summary>
/// Reads annotations without changing the drawing: everything is opened for read, exploded pieces are
/// never added to the database, and exploding stops once any change has been observed. A step that
/// fails is recorded and the remaining steps still run.
/// </summary>
internal sealed class AnnotationReader
{
    private readonly Transaction _tr;
    private readonly LabelExploder? _exploder;
    private readonly StepRunner _steps;
    private readonly bool _readPieces;

    /// <param name="readPieces">Read segment lengths, which needs COM for parcel segments.</param>
    public AnnotationReader(Transaction tr, ChangeAudit audit, bool explode, bool readPieces = true)
    {
        _tr = tr;
        _steps = new StepRunner(audit);
        _readPieces = readPieces;
        _exploder = explode ? new LabelExploder(tr, audit, _steps) : null;
    }

    public Dictionary<ProbeStep, (int Attempts, int Failures, double Milliseconds)> Steps => _steps.Stats;

    /// <summary>Null = not an annotation the probe knows about.</summary>
    public static AnnotationCategory? Categorize(DBObject obj) => obj switch
    {
        ParcelSegmentLabel => AnnotationCategory.ParcelSegmentLabel,
        GeneralSegmentLabel => AnnotationCategory.GeneralSegmentLabel,
        LabelBase => AnnotationCategory.OtherCivilLabel,
        MText => AnnotationCategory.MText,
        Dimension => AnnotationCategory.Dimension,
        MLeader => AnnotationCategory.MultiLeader,
        CivilTable or AcadTable => AnnotationCategory.Table,
        DBText => AnnotationCategory.PlainText,
        _ => null,
    };

    public static bool IsSupported(AnnotationCategory category) => category <= AnnotationCategory.MultiLeader;

    public AnnotationResult Read(ObjectId id)
    {
        string handle = id.Handle.ToString();
        var opening = new List<ProbeFailure>();
        AcadEntity? entity = Run(ProbeStep.Classify, opening, () => (AcadEntity)_tr.GetObject(id, OpenMode.ForRead));

        var result = new AnnotationResult { Handle = handle, Category = entity is null ? null : Categorize(entity) };
        result.Failures.AddRange(opening);
        if (entity is null)
            return result;

        result.RuntimeType = entity.GetType().Name;
        Run(ProbeStep.ReadCommon, result.Failures, () => ReadCommon(entity, result));
        Run(ProbeStep.ReadLayer, result.Failures, () => ReadLayer(entity, result));

        switch (entity)
        {
            case GeneralSegmentLabel label: // ParcelSegmentLabel derives from this
                ReadSegmentLabel(label, result);
                break;
            case MText mtext:
                ReadMText(mtext, result);
                break;
            case Dimension dimension:
                ReadDimension(dimension, result);
                break;
            case MLeader leader:
                Run(ProbeStep.ReadMultiLeader, result.Failures, () => ReadMultiLeader(leader, result));
                break;
            default:
                return result;
        }

        if (!result.Candidates.Any(c => !string.IsNullOrWhiteSpace(c.Text)))
            result.Flags.Add(ProbeFlag.NoCandidateText);
        return result;
    }

    private static void ReadCommon(AcadEntity entity, AnnotationResult result)
    {
        result.Properties["Visible"] = entity.Visible;
        result.Properties["Annotative"] = entity.Annotative.ToString();
        if (!entity.Visible)
            result.Flags.Add(ProbeFlag.EntityNotVisible);
        if (entity.Annotative == AnnotativeStates.True)
            result.Flags.Add(ProbeFlag.Annotative);
    }

    /// <summary>Drawing-wide layer state only. Viewport freezes and overrides are not examined.</summary>
    private void ReadLayer(AcadEntity entity, AnnotationResult result)
    {
        var layer = (LayerTableRecord)_tr.GetObject(entity.LayerId, OpenMode.ForRead);
        result.Properties["Layer"] = layer.Name;
        result.Properties["LayerOff"] = layer.IsOff;
        result.Properties["LayerFrozen"] = layer.IsFrozen;
        result.Properties["LayerPlottable"] = layer.IsPlottable;
        if (layer.IsOff || layer.IsFrozen || !layer.IsPlottable)
            result.Flags.Add(ProbeFlag.LayerNotVisible);
    }

    // ---- Civil 3D segment labels ----

    private void ReadSegmentLabel(GeneralSegmentLabel label, AnnotationResult result)
    {
        Run(ProbeStep.ReadLabelProperties, result.Failures, () =>
        {
            result.Properties["Ratio"] = label.Ratio;
            result.Properties["Dragged"] = label.Dragged;
            result.Properties["Flipped"] = label.Flipped;
            result.Properties["Reversed"] = label.Reversed;
            result.Properties["LabelLocation"] = PointText(label.LabelLocation);
            if (label.Dragged)
                result.Flags.Add(ProbeFlag.Dragged);
        });
        ReadLabeledObject(label, result);
        Run(ProbeStep.ReadLabelStyle, result.Failures, () => ReadLabelStyle(label, result));
        ReadTextComponents(label, result);
        ExplodeLabel(label, result);
    }

    private void ReadLabeledObject(GeneralSegmentLabel label, AnnotationResult result)
    {
        DBObject? feature = Run(ProbeStep.ReadLabeledObject, result.Failures, () =>
        {
            DBObject opened = _tr.GetObject(label.FeatureId, OpenMode.ForRead);
            result.Properties["LabeledObjectType"] = opened.GetType().Name;
            result.Properties["LabeledObjectHandle"] = opened.Handle.ToString();
            if (opened is CivilEntity { IsReferenceObject: true })
                result.Flags.Add(ProbeFlag.ExternalReference);
            if (opened is ParcelSegment segment)
                result.Properties["ListedByItsSegment"] = segment.GetAvailableParcelSegmentLabelIds().Contains(label.ObjectId);
            return opened;
        });
        if (feature is null || !_readPieces)
            return;

        Run(ProbeStep.ReadSegmentPieces, result.Failures, () => ReadPieces(feature, result));

        if (result.PieceLengths.Count > 1)
            result.Flags.Add(ProbeFlag.SplitSegment);
        if (result.PieceLengths.Count > 0 && result.Properties.TryGetValue("Ratio", out object? value) && value is double ratio)
        {
            // Assumes the documented meaning (0..n across n segments); experiment 6 tests it for parcels.
            int piece = Math.Clamp((int)Math.Floor(ratio), 0, result.PieceLengths.Count - 1);
            result.RatioPiece = piece;
            result.GeometryDerived["PieceAtRatio(assumed)"] = piece;
        }
    }

    private static void ReadPieces(DBObject feature, AnnotationResult result)
    {
        var rows = new List<Dictionary<string, object?>>();
        void Add(double length, bool isCurve, Point2d start, Point2d end)
        {
            rows.Add(new()
            {
                ["Index"] = rows.Count,
                ["Length"] = length,
                ["IsCurve"] = isCurve,
                ["Start"] = $"{start.X:F4}, {start.Y:F4}",
                ["End"] = $"{end.X:F4}, {end.Y:F4}",
            });
            result.PieceLengths.Add(length);
            result.PieceIsCurve.Add(isCurve);
        }

        switch (feature)
        {
            case ParcelSegment segment:
                foreach (SegmentPiece p in ParcelSegmentPieceReader.Read(segment))
                    Add(p.Length, p.IsCurve, new Point2d(p.StartX, p.StartY), new Point2d(p.EndX, p.EndY));
                break;
            case Polyline polyline:
                int count = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                for (int i = 0; i < count; i++)
                {
                    double length = polyline.GetDistanceAtParameter(i + 1) - polyline.GetDistanceAtParameter(i);
                    Add(length, polyline.GetSegmentType(i) == SegmentType.Arc,
                        polyline.GetPoint2dAt(i), polyline.GetPoint2dAt((i + 1) % polyline.NumberOfVertices));
                }
                break;
            case Line line:
                Point2d a = new(line.StartPoint.X, line.StartPoint.Y), b = new(line.EndPoint.X, line.EndPoint.Y);
                Add(a.GetDistanceTo(b), false, a, b);
                break;
            case Arc arc:
                Add(arc.Length, true, new(arc.StartPoint.X, arc.StartPoint.Y), new(arc.EndPoint.X, arc.EndPoint.Y));
                break;
            default:
                result.GeometryDerived["Note"] = $"Lengths are not read for {feature.GetType().Name}.";
                break;
        }
        result.GeometryDerived["Pieces"] = rows;
        if (rows.Count > 0)
            result.GeometryDerived["WholeLength"] = result.PieceLengths.Sum();
    }

    private void ReadLabelStyle(GeneralSegmentLabel label, AnnotationResult result)
    {
        bool? onCurve = result.RatioPiece is int piece ? result.PieceIsCurve[piece] : null;
        foreach (var (name, styleId, applies) in new[]
        {
            ("LineStyle", label.LineLabelStyleId, onCurve != true),
            ("CurveStyle", label.CurveLabelStyleId, onCurve != false),
        })
        {
            if (styleId.IsNull)
                continue;
            var style = (LabelStyle)_tr.GetObject(styleId, OpenMode.ForRead);
            LabelDisplayModeType mode = style.Properties.Label.DisplayMode.Value;
            result.Properties[name] = style.Name;
            result.Properties[name + "DisplayMode"] = mode.ToString();
            // When the labeled piece is unknown both styles count, so tag mode may be over-reported but not missed.
            if (applies && mode == LabelDisplayModeType.Tag)
                result.Flags.Add(ProbeFlag.TagMode);
        }
    }

    private void ReadTextComponents(Label label, AnnotationResult result)
    {
        ObjectIdCollection? ids = Run(ProbeStep.ReadTextComponents, result.Failures, label.GetTextComponentIds);
        if (ids is null)
            return;

        if (ids.Count > 1)
            result.Flags.Add(ProbeFlag.MultipleTextComponents);

        foreach (ObjectId id in ids)
        {
            var row = new Dictionary<string, object?>();
            result.Components.Add(row);
            Run(ProbeStep.ReadTextComponents, result.Failures, () => ReadComponentStyle(id, row, result));
            Run(ProbeStep.ReadTextComponents, result.Failures, () => ReadComponentOverride(label, id, row, result));
        }
    }

    private void ReadComponentStyle(ObjectId id, Dictionary<string, object?> row, AnnotationResult result)
    {
        DBObject component = _tr.GetObject(id, OpenMode.ForRead);
        row["ComponentType"] = component.GetType().Name;

        // The three text component types expose the same members through unrelated nested classes.
        var (name, visible, spans, contents) = component switch
        {
            LabelStyleTextComponent t => (t.General.Name, t.General.Visible.Value, t.General.SpanOutsideSegments.Value, t.Text.Contents.Value),
            LabelStyleReferenceTextComponent t => (t.General.Name, t.General.Visible.Value, t.General.SpanOutsideSegments.Value, t.Text.Contents.Value),
            LabelStyleTextForEachComponent t => (t.General.Name, t.General.Visible.Value, t.General.SpanOutsideSegments.Value, t.Text.Contents.Value),
            _ => throw new NotSupportedException(),
        };
        row["Name"] = name;
        row["Visible"] = visible;
        row["SpanOutsideSegments"] = spans;
        row["StyleTemplate"] = contents;
        if (!visible)
            result.Flags.Add(ProbeFlag.HiddenComponent);
        if (spans)
            result.Flags.Add(ProbeFlag.SpanningComponent);
    }

    private static void ReadComponentOverride(Label label, ObjectId id, Dictionary<string, object?> row, AnnotationResult result)
    {
        bool overridden = label.IsTextComponentOverriden(id);
        row["Overridden"] = overridden;
        if (!overridden)
            return;

        string text = label.GetTextComponentOverride(id) ?? string.Empty;
        bool hasField = text.Contains("<[", StringComparison.Ordinal) || text.Contains("%<", StringComparison.Ordinal);
        row["OverrideText"] = text;
        row["OverrideKind"] = hasField ? "ContainsFieldCode" : "LiteralText";
        result.Flags.Add(ProbeFlag.ComponentOverridden);
        result.Flags.Add(hasField ? ProbeFlag.OverrideContainsFieldCode : ProbeFlag.OverrideIsLiteralText);
        if (!hasField)
            result.LiteralOverrides.Add(text);
    }

    // ---- Explode ----

    private void ExplodeLabel(Label label, AnnotationResult result)
    {
        if (_exploder is null)
            return;

        ExplodeTrace trace = _exploder.Explode(label);
        result.Explosion = trace;
        result.Failures.AddRange(trace.Failures);
        result.Candidates.AddRange(trace.Texts.Select(t => new TextCandidate(t.Source, t.Text, t.Visible, t.Position)));
        if (trace.Attempts.Any(a => a.Skipped == SkipReason.ChangeObserved))
            result.Flags.Add(ProbeFlag.ExplodeSkippedAfterChange);
    }
    private static bool AddText(DBObject obj, CandidateSource source, AnnotationResult result)
    {
        TextCandidate? candidate = obj switch
        {
            MText m => new TextCandidate(source, m.Text, m.Visible, m.Location),
            DBText t => new TextCandidate(source, t.TextString, t.Visible, t.Position),
            _ => null,
        };
        if (candidate is null)
            return false;
        result.Candidates.Add(candidate);
        return true;
    }

    private void ReadBlockDefinition(ObjectId blockId, CandidateSource source, ProbeStep step, AnnotationResult result)
        => Run(step, result.Failures, () =>
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            foreach (ObjectId id in block)
                AddText(_tr.GetObject(id, OpenMode.ForRead), source, result);
        });

    // ---- AutoCAD annotation ----

    private void ReadMText(MText mtext, AnnotationResult result)
    {
        Run(ProbeStep.ReadMText, result.Failures, () =>
        {
            AddText(mtext, CandidateSource.MTextPlainText, result);
            result.TextSources["Contents"] = mtext.Contents;
            result.Properties["Location"] = PointText(mtext.Location);
            result.Properties["RotationDegrees"] = mtext.Rotation * 180.0 / Math.PI;
            result.Properties["TextHeight"] = mtext.TextHeight;
            result.Properties["HasFields"] = mtext.HasFields;
        });
        if (result.Properties.TryGetValue("HasFields", out object? hasFields) && hasFields is true)
            Run(ProbeStep.ReadMTextFieldCodes, result.Failures, () => { result.TextSources["FieldCodes"] = mtext.getMTextWithFieldCodes(); });
    }

    private void ReadDimension(Dimension dimension, AnnotationResult result)
    {
        Run(ProbeStep.ReadDimension, result.Failures, () =>
        {
            string typed = dimension.DimensionText ?? string.Empty;
            result.TextSources["DimensionText"] = typed;
            result.TextSources["DimensionTextMeaning"] =
                typed.Length == 0 ? "Blank: AutoCAD shows the measurement"
                : typed.Contains("<>", StringComparison.Ordinal) ? "Contains <>, which stands for the measurement"
                : "Typed text replaces the measurement";
            if (typed.Length > 0 && typed != "<>")
            {
                result.Flags.Add(ProbeFlag.ComponentOverridden);
                if (!typed.Contains("<>", StringComparison.Ordinal))
                {
                    result.Flags.Add(ProbeFlag.OverrideIsLiteralText);
                    result.LiteralOverrides.Add(typed);
                }
            }

            result.Properties["DimensionStyle"] = dimension.DimensionStyleName;
            result.Properties["TextPosition"] = PointText(dimension.TextPosition);
            result.Properties["LinearScaleFactor"] = dimension.Dimlfac;
            result.GeometryDerived["Measurement"] = dimension.Measurement;

            (Point3d First, Point3d Second)? ends = dimension switch
            {
                RotatedDimension d => (d.XLine1Point, d.XLine2Point),
                AlignedDimension d => (d.XLine1Point, d.XLine2Point),
                _ => null,
            };
            if (ends is var (first, second))
            {
                result.GeometryDerived["FirstDefinitionPoint"] = PointText(first);
                result.GeometryDerived["SecondDefinitionPoint"] = PointText(second);
                result.PieceLengths.Add(dimension.Measurement);
            }
        });

        // The dimension's own display block is what AutoCAD draws, so its text is a displayed-text candidate.
        if (!dimension.DimBlockId.IsNull)
            ReadBlockDefinition(dimension.DimBlockId, CandidateSource.DimensionBlock, ProbeStep.ReadDimensionBlock, result);
    }

    private static void ReadMultiLeader(MLeader leader, AnnotationResult result)
    {
        result.Properties["ContentType"] = leader.ContentType.ToString();
        result.Properties["LeaderCount"] = leader.LeaderCount;
        if (leader.ContentType != ContentType.MTextContent)
            return;

        using (MText content = leader.MText)
        {
            AddText(content, CandidateSource.MultiLeaderMText, result);
            result.TextSources["Contents"] = content.Contents;
        }

        var ends = new List<string>();
        foreach (int leaderIndex in leader.GetLeaderIndexes())
        {
            foreach (int line in leader.GetLeaderLineIndexes(leaderIndex))
                ends.Add($"line {line}: first {PointText(leader.GetFirstVertex(line))}; last {PointText(leader.GetLastVertex(line))}");
        }
        result.GeometryDerived["LeaderEnds"] = ends;
    }

    // ---- Step runner ----

    private T? Run<T>(ProbeStep step, List<ProbeFailure> failures, Func<T> action) => _steps.Run(step, failures, action);

    private void Run(ProbeStep step, List<ProbeFailure> failures, Action action) => _steps.Run(step, failures, action);
    private static string PointText(Point3d p) => $"{p.X:F4}, {p.Y:F4}";
}
