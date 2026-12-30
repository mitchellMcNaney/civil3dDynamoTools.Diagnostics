using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.Civil.DatabaseServices;

namespace CivilDynamoTools.Diagnostics.Probe;

/// <summary>One variant's results. Trace holds drawing content; Report does not.</summary>
internal sealed record ExplodeVariantResult(ExplodeVariantReport Report, ExplodeTrace? Trace, IReadOnlyList<ProbeFailure> Failures);

internal sealed record ExplodeExperimentResult(ContextFacts Context, string ActiveCommand, IReadOnlyList<ExplodeVariantResult> Variants)
{
    public static Dictionary<VersionOf, Version?> Versions => new()
    {
        [VersionOf.AutoCad] = typeof(Database).Assembly.GetName().Version,
        [VersionOf.Civil3D] = typeof(GeneralSegmentLabel).Assembly.GetName().Version,
        [VersionOf.DotNet] = Environment.Version,
    };

    public string Shareable(int revision) => ExplodeReport.Build(revision, Versions, Context, Variants.Select(v => v.Report).ToList());
}

/// <summary>
/// Explodes one label several ways, changing one condition at a time. The same code runs from Dynamo and
/// from AutoCAD commands, so a difference between them comes from where it was started. No transaction is
/// committed, and nothing more is exploded once a change has been observed.
/// </summary>
internal static class ExplodeExperiment
{
    public const int Revision = 3;

    public static ExplodeExperimentResult Run(Document document, ObjectId id, ProbeHost host, bool includeTextShapes)
    {
        var (context, command) = ReadContext(document, host);

        // An ordinary command already holds a lock, so taking another would repeat the same conditions.
        IEnumerable<ExplodeVariant> variants = Enum.GetValues<ExplodeVariant>()
            .Where(v => host != ProbeHost.Command || !TakesLock(v));

        var results = new List<ExplodeVariantResult>();
        bool changed = false;
        foreach (ExplodeVariant variant in variants)
        {
            ExplodeVariantResult result = changed
                ? new(new ExplodeVariantReport { Variant = variant, Run = false }, null, [])
                : RunVariant(document, id, variant, includeTextShapes);
            changed |= result.Report.ChangeObserved;
            results.Add(result);
        }
        return new ExplodeExperimentResult(context, command, results);
    }

    private static bool TakesLock(ExplodeVariant v) => v is ExplodeVariant.IsolatedLocked or ExplodeVariant.ExistingOrderLocked;

    private static ExplodeVariantResult RunVariant(Document document, ObjectId id, ExplodeVariant variant, bool includeTextShapes)
    {
        Database db = document.Database;
        var failures = new List<ProbeFailure>();
        BlockCensus? before = CountBlocks(db, failures);
        ExplodeTrace? trace = null;
        Enum? lockMode = null;
        AuditSnapshot snapshot;

        using (var audit = new ChangeAudit(db))
        {
            try
            {
                audit.Current = ProbeStep.LockDocument;
                using DocumentLock? documentLock = TakesLock(variant) ? document.LockDocument() : null;
                lockMode = document.LockMode();

                using Transaction tr = variant == ExplodeVariant.IsolatedOpenClose
                    ? db.TransactionManager.StartOpenCloseTransaction()
                    : db.TransactionManager.StartTransaction();
                try
                {
                    trace = variant is ExplodeVariant.ExistingOrder or ExplodeVariant.ExistingOrderLocked
                        ? ExplodeAfterReading(tr, audit, id, failures)
                        : ExplodeOnly(tr, audit, id, failures);
                }
                finally
                {
                    audit.Current = ProbeStep.Closing; // covers discarding the transaction and releasing the lock
                }
            }
            catch (Exception ex)
            {
                failures.Add(StepRunner.Describe(audit.Current, ex));
            }
            snapshot = audit.Snapshot();
        }

        List<ExplodedText> texts = trace?.Texts ?? [];
        List<ExplodedBlock> blocks = trace?.Blocks ?? [];
        BlockCensus? after = CountBlocks(db, failures);
        return new ExplodeVariantResult(new ExplodeVariantReport
        {
            Variant = variant,
            Run = true,
            LockMode = lockMode,
            Attempts = trace?.Attempts ?? [],
            TextsFromPieces = texts.Count(t => t.Source == CandidateSource.ExplodedLabel),
            TextsFromBlockDefinitions = texts.Count(t => t.Source == CandidateSource.ExplodedLabelBlockDefinition),
            Blocks = blocks.Count,
            AnonymousBlocks = blocks.Count(b => b.Anonymous),
            BlocksCreatedDuringRun = blocks.Count(b => b.CreatedDuringRun),
            Failures = failures.Select(f => (f.Step, f.Kind)).ToList(),
            Audit = snapshot,
            BlocksBefore = before,
            BlocksAfter = after,
            Shapes = includeTextShapes ? texts.Select(t => TextMask.Mask(t.Text)).ToList() : null,
        }, trace, failures);
    }

    private static ExplodeTrace? ExplodeOnly(Transaction tr, ChangeAudit audit, ObjectId id, List<ProbeFailure> failures)
    {
        var steps = new StepRunner(audit);
        var label = steps.Run(ProbeStep.Classify, failures, () => (GeneralSegmentLabel)tr.GetObject(id, OpenMode.ForRead));
        if (label is null)
            return null;
        ExplodeTrace trace = new LabelExploder(tr, audit, steps).Explode(label);
        failures.AddRange(trace.Failures);
        return trace;
    }

    private static ExplodeTrace? ExplodeAfterReading(Transaction tr, ChangeAudit audit, ObjectId id, List<ProbeFailure> failures)
    {
        AnnotationResult result = new AnnotationReader(tr, audit, explode: true).Read(id);
        failures.AddRange(result.Failures);
        return result.Explosion;
    }

    /// <summary>Uses its own transaction, closed before and opened after the test, so it adds nothing to what is open.</summary>
    internal static BlockCensus? CountBlocks(Database db, List<ProbeFailure> failures)
    {
        try
        {
            using Transaction tr = db.TransactionManager.StartOpenCloseTransaction();
            int total = 0, anonymous = 0;
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                total++;
                if (((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).IsAnonymous)
                    anonymous++;
            }
            return new BlockCensus(total, anonymous);
        }
        catch (Exception ex)
        {
            failures.Add(StepRunner.Describe(ProbeStep.CountBlocks, ex));
            return null;
        }
    }

    internal static (ContextFacts Facts, string Command) ReadContext(Document document, ProbeHost host)
    {
        string? command = Read(() => document.CommandInProgress);
        return (new ContextFacts(
            host,
            ReadValue(() => Application.DocumentManager.IsApplicationContext),
            ReadValue(() => document.Editor.IsQuiescent),
            ReadValue(() => HostApplicationServices.WorkingDatabase == document.Database),
            ReadValue(() => document.Database.TileMode),
            ReadValue(() => document.Database.TransactionManager.NumberOfActiveTransactions),
            command is null ? null
                : command.Length == 0 ? CommandState.None
                : command.StartsWith("CDTEXPLODE", StringComparison.OrdinalIgnoreCase) ? CommandState.ProbeCommand
                : CommandState.Other,
            Thread.CurrentThread.GetApartmentState(),
            Environment.CurrentManagedThreadId), command ?? "unknown");
    }

    private static T? ReadValue<T>(Func<T> read) where T : struct
    {
        try { return read(); }
        catch (Exception) { return null; } // reported as "unknown"
    }

    private static string? Read(Func<string?> read)
    {
        try { return read() ?? string.Empty; }
        catch (Exception) { return null; }
    }
}
