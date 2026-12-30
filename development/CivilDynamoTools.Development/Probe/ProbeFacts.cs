namespace CivilDynamoTools.Development.Probe;

// Facts about a run, with no Autodesk types so they can be unit-tested.

/// <summary>Conditions the test ran under. Null = could not be read.</summary>
internal sealed record ContextFacts(
    bool? ApplicationContext, bool? CommandActive, int? TransactionsAlreadyActive, bool? WorkingDatabaseIsActiveDrawing);

/// <summary>What the change audit saw, frozen so it can be reported after the audit has ended.</summary>
internal sealed record AuditSnapshot(
    IReadOnlyDictionary<(ProbeStep During, AuditEvent Event), int> Observed,
    IReadOnlyCollection<RuntimeTypeName> ObjectTypes,
    bool HandleSeedChanged,
    int DbmodBefore,
    int DbmodAfter)
{
    public bool ChangeObserved => Observed.Count > 0 || HandleSeedChanged || DbmodBefore != DbmodAfter;
}

/// <summary>Number of block definitions in a database, to show whether exploding leaves any behind.</summary>
internal readonly record struct BlockCensus(int Total, int Anonymous);
