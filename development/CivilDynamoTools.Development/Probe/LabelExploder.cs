using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcadEntity = Autodesk.AutoCAD.DatabaseServices.Entity;
using DBObject = Autodesk.AutoCAD.DatabaseServices.DBObject;

namespace CivilDynamoTools.Development.Probe;

/// <summary>Text found by exploding. Position and direction are in drawing coordinates.</summary>
/// <param name="Level">1 = returned directly, 2 = in the returned block's definition, and so on.</param>
/// <param name="Height">As stored; not multiplied by a block's scale.</param>
internal sealed record ExplodedText(
    CandidateSource Source, int Level, string Kind, string Text, string RawContents, Point3d Position,
    double RotationDegrees, double Height, string Attachment, string Layer, bool Visible);

/// <param name="CreatedDuringRun">The definition's handle was assigned after the run started.</param>
/// <param name="InLabelDatabase">The definition is in the same database as the exploded label.</param>
internal sealed record ExplodedBlock(
    string Name, bool Anonymous, string Handle, bool CreatedDuringRun, bool InLabelDatabase, Point3d Position,
    double RotationDegrees, Scale3d Scale, IReadOnlyDictionary<RuntimeTypeName, int> DefinitionTypes);

internal sealed class ExplodeTrace
{
    public ExplodeAttempt Attempt { get; set; } = ExplodeAttempt.NotCalled;
    public List<ExplodedText> Texts { get; } = new();
    public List<ExplodedBlock> Blocks { get; } = new();
    public List<ProbeFailure> Failures { get; } = new();
}

/// <summary>
/// Explodes a label and reads the text of the result. Exploding a Civil 3D label WRITES to the label's
/// database, so this refuses to work on any drawing that is open in the editor.
/// </summary>
/// <param name="disposable">The isolated database the label must belong to. It is changed and must be thrown away.</param>
/// <param name="guard">Watches the active drawing. Nothing is exploded once it has changed.</param>
/// <param name="own">Watches the disposable database, where changes are expected.</param>
internal sealed class LabelExploder(Transaction tr, Database disposable, ChangeAudit guard, ChangeAudit own, StepRunner steps)
{
    private const int MaxLevels = 4;

    public ExplodeTrace Explode(AcadEntity label)
    {
        RequireDisposable(label);
        var trace = new ExplodeTrace();
        if (guard.HasObservedChange)
            return trace;

        using var pieces = new DBObjectCollection();
        try
        {
            long start = Stopwatch.GetTimestamp();
            bool succeeded = steps.Run(ProbeStep.ExplodeLabel, trace.Failures, () => label.Explode(pieces));
            int count = pieces.Count; // before anything else touches the collection
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            var types = new Dictionary<RuntimeTypeName, int>();
            int alreadyInDrawing = 0;
            foreach (DBObject piece in pieces)
            {
                Count(types, piece);
                if (!piece.ObjectId.IsNull)
                    alreadyInDrawing++;
            }
            trace.Attempt = ExplodeAttempt.Called(count, types, alreadyInDrawing, succeeded ? null : trace.Failures[^1].Kind, elapsed);

            foreach (DBObject piece in pieces)
            {
                if (piece is BlockReference block)
                    ReadBlock(block, trace);
                else
                    steps.Run(ProbeStep.ReadExplodedPiece, trace.Failures,
                        () => AddText(piece, CandidateSource.ExplodedLabel, 1, Matrix3d.Identity, trace));
            }
            return trace;
        }
        finally
        {
            foreach (DBObject piece in pieces)
                steps.Run(ProbeStep.DisposePieces, trace.Failures, piece.Dispose);
        }
    }

    /// <summary>Throws rather than reporting a failed step, because continuing could change a user's drawing.</summary>
    private void RequireDisposable(AcadEntity label)
    {
        if (label.Database != disposable)
            throw new InvalidOperationException("The label is not in the isolated database. Nothing was exploded.");
        foreach (Document open in Application.DocumentManager)
        {
            if (open.Database == disposable)
                throw new InvalidOperationException("The database belongs to an open drawing. Nothing was exploded.");
        }
    }

    /// <summary>The block's definition holds the displayed text, so the block itself does not need exploding.</summary>
    private void ReadBlock(BlockReference block, ExplodeTrace trace)
        => steps.Run(ProbeStep.ReadNestedBlockDefinition, trace.Failures, () =>
        {
            var definition = (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead);
            var types = new Dictionary<RuntimeTypeName, int>();
            trace.Blocks.Add(new ExplodedBlock(definition.Name, definition.IsAnonymous, definition.Handle.ToString(),
                own.IsAssignedSinceStart(definition.Handle), definition.Database == disposable, block.Position,
                Degrees(block.Rotation), block.ScaleFactors, types));
            ReadDefinition(definition, block.BlockTransform, 2, types, trace);
        });

    private void ReadDefinition(BlockTableRecord definition, Matrix3d transform, int level,
        Dictionary<RuntimeTypeName, int> types, ExplodeTrace trace)
    {
        foreach (ObjectId id in definition)
        {
            DBObject member = tr.GetObject(id, OpenMode.ForRead);
            Count(types, member);
            if (member is BlockReference nested && level < MaxLevels)
                ReadDefinition((BlockTableRecord)tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead),
                    transform * nested.BlockTransform, level + 1, types, trace);
            else
                AddText(member, CandidateSource.ExplodedLabelBlockDefinition, level, transform, trace);
        }
    }

    private static void AddText(DBObject piece, CandidateSource source, int level, Matrix3d transform, ExplodeTrace trace)
    {
        ExplodedText? text = piece switch
        {
            MText m => new(source, level, nameof(MText), m.Text, m.Contents, m.Location.TransformBy(transform),
                Rotation(m.Rotation, transform), m.TextHeight, m.Attachment.ToString(), m.Layer, m.Visible),
            DBText t => new(source, level, nameof(DBText), t.TextString, t.TextString, t.Position.TransformBy(transform),
                Rotation(t.Rotation, transform), t.Height, t.Justify.ToString(), t.Layer, t.Visible),
            _ => null,
        };
        if (text is not null)
            trace.Texts.Add(text);
    }

    private static void Count(Dictionary<RuntimeTypeName, int> types, DBObject obj)
    {
        RuntimeTypeName name = RuntimeTypeName.From(obj.GetType());
        types[name] = types.GetValueOrDefault(name) + 1;
    }

    private static double Rotation(double radians, Matrix3d transform)
    {
        Vector3d direction = new Vector3d(Math.Cos(radians), Math.Sin(radians), 0).TransformBy(transform);
        return Degrees(Math.Atan2(direction.Y, direction.X));
    }

    private static double Degrees(double radians) => radians * 180.0 / Math.PI;
}
