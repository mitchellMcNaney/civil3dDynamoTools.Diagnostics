using System.Diagnostics;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcadEntity = Autodesk.AutoCAD.DatabaseServices.Entity;
using DBObject = Autodesk.AutoCAD.DatabaseServices.DBObject;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>Text found by exploding. Position and direction are in drawing coordinates.</summary>
/// <param name="Height">As stored; not multiplied by a block's scale.</param>
internal sealed record ExplodedText(
    CandidateSource Source, int Level, string Kind, string Text, string RawContents, Point3d Position,
    double RotationDegrees, double Height, string Attachment, string Layer, bool Visible);

/// <param name="CreatedDuringRun">The definition's handle was assigned after the run started.</param>
/// <param name="InLabelDatabase">The definition is in the same database as the exploded label.</param>
internal sealed record ExplodedBlock(
    int Level, string Name, bool Anonymous, string Handle, bool CreatedDuringRun, bool InLabelDatabase, Point3d Position,
    double RotationDegrees, Scale3d Scale, IReadOnlyDictionary<RuntimeTypeName, int> DefinitionTypes);

internal sealed class ExplodeTrace
{
    public List<ExplodeAttempt> Attempts { get; } = new();
    public List<ExplodedText> Texts { get; } = new();
    public List<ExplodedBlock> Blocks { get; } = new();
    public List<ProbeFailure> Failures { get; } = new();
}

/// <summary>
/// Explodes an entity in memory and reads any text. This code never adds the pieces to the drawing and
/// always disposes them. Whether Autodesk's Explode itself writes to the drawing is one of the things
/// being tested, so exploding stops as soon as a change is observed in the guarded drawing.
/// </summary>
/// <param name="guard">Watches the drawing that must not change.</param>
/// <param name="own">Watches the label's own database, when that is a disposable one. Changes there are allowed.</param>
/// <param name="explodeBlocks">False = read a returned block's definition instead of exploding it again.</param>
internal sealed class LabelExploder(
    Transaction tr, ChangeAudit guard, StepRunner steps, ChangeAudit? own = null, bool explodeBlocks = true)
{
    private const int MaxLevels = 4;

    private Database? _database;

    public ExplodeTrace Explode(AcadEntity entity)
    {
        _database = entity.Database;
        var trace = new ExplodeTrace();
        ExplodeLevel(entity, 1, trace);
        return trace;
    }

    private ExplodeOutcome ExplodeLevel(AcadEntity source, int level, ExplodeTrace trace)
    {
        SkipReason? skip = level > MaxLevels ? SkipReason.DepthLimit
            : guard.HasObservedChange ? SkipReason.ChangeObserved
            : level > 1 && !explodeBlocks ? SkipReason.DefinitionReadInstead
            : null;
        if (skip is SkipReason reason)
        {
            trace.Attempts.Add(ExplodeAttempt.NotCalled(level, reason));
            return ExplodeOutcome.NotAttempted;
        }

        using var pieces = new DBObjectCollection();
        try
        {
            ProbeStep step = level == 1 ? ProbeStep.ExplodeLabel : ProbeStep.ExplodeNestedBlock;
            long start = Stopwatch.GetTimestamp();
            bool succeeded = steps.Run(step, trace.Failures, () => source.Explode(pieces));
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
            var attempt = ExplodeAttempt.Called(level, count, types, alreadyInDrawing, succeeded ? null : trace.Failures[^1].Kind, elapsed);
            trace.Attempts.Add(attempt);

            foreach (DBObject piece in pieces)
            {
                if (piece is BlockReference block)
                    ReadBlock(block, level, trace);
                else
                    steps.Run(ProbeStep.ReadExplodedPiece, trace.Failures,
                        () => AddText(piece, CandidateSource.ExplodedLabel, level, Matrix3d.Identity, trace));
            }
            return attempt.Outcome;
        }
        finally
        {
            foreach (DBObject piece in pieces)
                steps.Run(ProbeStep.DisposePieces, trace.Failures, piece.Dispose);
        }
    }

    private void ReadBlock(BlockReference block, int level, ExplodeTrace trace)
    {
        // Explode before opening the definition, so that nothing extra is open during the call.
        ExplodeOutcome outcome = ExplodeLevel(block, level + 1, trace);
        bool readText = outcome != ExplodeOutcome.ReturnedObjects;

        steps.Run(ProbeStep.ReadNestedBlockDefinition, trace.Failures, () =>
        {
            var definition = (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead);
            var types = new Dictionary<RuntimeTypeName, int>();
            trace.Blocks.Add(new ExplodedBlock(level, definition.Name, definition.IsAnonymous, definition.Handle.ToString(),
                (own ?? guard).IsAssignedSinceStart(definition.Handle), definition.Database == _database, block.Position, Degrees(block.Rotation), block.ScaleFactors, types));
            ReadDefinition(definition, block.BlockTransform, level + 1, types, readText, trace);
        });
    }

    private void ReadDefinition(BlockTableRecord definition, Matrix3d transform, int level,
        Dictionary<RuntimeTypeName, int> types, bool readText, ExplodeTrace trace)
    {
        foreach (ObjectId id in definition)
        {
            DBObject member = tr.GetObject(id, OpenMode.ForRead);
            Count(types, member);
            if (!readText)
                continue;
            if (member is BlockReference nested && level < MaxLevels)
                ReadDefinition((BlockTableRecord)tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead),
                    transform * nested.BlockTransform, level + 1, types, readText, trace);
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
