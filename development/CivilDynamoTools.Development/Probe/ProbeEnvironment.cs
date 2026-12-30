using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace CivilDynamoTools.Development.Probe;

/// <summary>Reads facts about the session and a database without changing either.</summary>
internal static class ProbeEnvironment
{
    public static Dictionary<VersionOf, Version?> Versions => new()
    {
        [VersionOf.AutoCad] = typeof(Database).Assembly.GetName().Version,
        [VersionOf.Civil3D] = typeof(Autodesk.Civil.DatabaseServices.Label).Assembly.GetName().Version,
        [VersionOf.DotNet] = Environment.Version,
    };

    public static ContextFacts ReadContext(Document document) => new(
        Read<bool>(() => Application.DocumentManager.IsApplicationContext),
        Read<bool>(() => !string.IsNullOrEmpty(document.CommandInProgress)),
        Read<int>(() => document.Database.TransactionManager.NumberOfActiveTransactions),
        Read<bool>(() => HostApplicationServices.WorkingDatabase == document.Database));

    /// <summary>Uses its own transaction, closed before and opened after the test, so it adds nothing to what is open.</summary>
    public static BlockCensus? CountBlocks(Database db, List<ProbeFailure> failures)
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

    private static T? Read<T>(Func<T> read) where T : struct
    {
        try { return read(); }
        catch (Exception) { return null; } // reported as "unknown"
    }
}
