using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Results;

/// <summary>How much of a line was checked. It says nothing about whether the values agree.</summary>
public enum EvaluationCoverage
{
    /// <summary>Nothing was compared.</summary>
    None = 0,
    Partial,
    /// <summary>
    /// Every annotation was usable and compared, every stretch is dimensioned, and no relationship was left
    /// unchecked.
    /// </summary>
    Full,
}

public enum DifferenceStatus
{
    /// <summary>Nothing was compared. This is not agreement.</summary>
    NotTested = 0,
    NoneFound,
    Found,
}

/// <summary>Why part of a line was not checked.</summary>
public enum CoverageLimitationKind
{
    // There is no zero value, so a kind is always given.
    /// <summary>No dimension covers this stretch.</summary>
    StretchNotDimensioned = 1,
    /// <summary>The labels overlap or do not meet, so they do not add up to anything comparable.</summary>
    LabelsDoNotFitTogether,
    /// <summary>No other label describes the same length.</summary>
    NothingToCompareWith,
    /// <summary>The relationship can be checked only by subtraction, which is not supported yet.</summary>
    NeedsSubtraction,
    /// <summary>Labels from both sides are needed, but not every extent is established.</summary>
    MixedNeedsEstablishedExtents,
    UnknownExtent,
    PlattedValueOnly,
    DifferentUnits,
    UnusableAnnotation,
    ConflictingRecords,
    /// <summary>A comparison would need a choice between different values.</summary>
    UnresolvedComparison,
    /// <summary>Compared, but only by relying on this assumed extent. That does not count as full coverage.</summary>
    AssumedExtent,
    /// <summary>The search stopped at a limit that protects the computer. Comparisons may be missing.</summary>
    ResourceLimit,
}

/// <summary>One reason why a line was not fully checked, with the labels or the stretch it concerns.</summary>
public sealed class CoverageLimitation
{
    public CoverageLimitation(CoverageLimitationKind kind, IEnumerable<SourceId> sources, PointPair? stretch = null)
    {
        Kind = Guard.Defined(kind, nameof(kind));
        Sources = [.. Guard.Items(sources, nameof(sources)).Distinct().Order()];
        Stretch = stretch;
        if (Sources.IsEmpty && stretch is null)
            throw new ArgumentException("Name the labels or the stretch that this concerns.", nameof(sources));
    }

    public CoverageLimitationKind Kind { get; }

    public ImmutableArray<SourceId> Sources { get; }

    public PointPair? Stretch { get; }
}

/// <summary>
/// The overall result for one line. Coverage, trust in the relationships and agreement are separate
/// answers. Only <see cref="AgreesWithoutReservation"/> may be presented as a successful check.
/// </summary>
public sealed class LineAssessment
{
    /// <param name="reliesOnAssumedExtents">True if any comparison that was made uses an assumed extent.</param>
    /// <param name="limitations">Required unless coverage is full, and not allowed if it is.</param>
    /// <param name="closePoints">
    /// Pairs of points that are suspiciously close. Informational: they change no comparison.
    /// </param>
    public LineAssessment(
        EvaluationCoverage coverage,
        DifferenceStatus differences,
        bool reliesOnAssumedExtents,
        IEnumerable<CoverageLimitation> limitations,
        IEnumerable<PointPair> closePoints)
    {
        Coverage = Guard.Defined(coverage, nameof(coverage));
        Differences = Guard.Defined(differences, nameof(differences));
        ReliesOnAssumedExtents = reliesOnAssumedExtents;
        Limitations = Guard.Items(limitations, nameof(limitations));
        ClosePoints = Guard.Items(closePoints, nameof(closePoints));

        if ((coverage == EvaluationCoverage.None) != (differences == DifferenceStatus.NotTested))
            throw new ArgumentException("Differences are untested exactly when nothing was compared.", nameof(differences));
        if (coverage == EvaluationCoverage.None && reliesOnAssumedExtents)
            throw new ArgumentException("Nothing was compared, so nothing relies on an extent.", nameof(reliesOnAssumedExtents));
        if ((coverage == EvaluationCoverage.Full) != Limitations.IsEmpty)
            throw new ArgumentException("Incomplete coverage needs a reason, and full coverage has none.", nameof(limitations));
    }

    public EvaluationCoverage Coverage { get; }

    public DifferenceStatus Differences { get; }

    public bool ReliesOnAssumedExtents { get; }

    public ImmutableArray<CoverageLimitation> Limitations { get; }

    public ImmutableArray<PointPair> ClosePoints { get; }

    // Has no setter or constructor argument on purpose: a caller cannot claim it.
    public bool AgreesWithoutReservation =>
        Coverage == EvaluationCoverage.Full
        && Differences == DifferenceStatus.NoneFound
        && !ReliesOnAssumedExtents
        && ClosePoints.IsEmpty;
}
