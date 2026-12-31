using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Results;

/// <summary>
/// The comparisons that were found on one line, and what they leave unchecked.
/// </summary>
/// <remarks>
/// NOT a result for the line. It does not say whether the line passes, not even if every comparison agrees. That needs
/// the coverage of the whole line, and whether all labels can be right at once.
/// </remarks>
public sealed class ComparisonSearch
{
    /// <param name="notCompared">Usable labels that take part in no comparison. Never to be read as agreement.</param>
    /// <param name="notUsable">Labels without a measured value or without a known extent.</param>
    public ComparisonSearch(
        IEnumerable<Comparison> comparisons,
        IEnumerable<SourceId> notCompared,
        IEnumerable<SourceId> notUsable,
        IEnumerable<CoverageLimitation> limitations)
    {
        Comparisons = Guard.Items(comparisons, nameof(comparisons));
        NotCompared = [.. Guard.Items(notCompared, nameof(notCompared)).Distinct().Order()];
        NotUsable = [.. Guard.Items(notUsable, nameof(notUsable)).Distinct().Order()];
        Limitations = Guard.Items(limitations, nameof(limitations));

        if (IsComplete && NotCompared.Except(Limitations.SelectMany(l => l.Sources)).Any())
            throw new ArgumentException("Every label that was not compared needs a reason.", nameof(limitations));
    }

    /// <summary>
    /// Evaluated and unresolved ones, always in the same order for the same line. Other choices can be just as valid.
    /// Comparisons that follow from these are not listed.
    /// </summary>
    public ImmutableArray<Comparison> Comparisons { get; }

    public ImmutableArray<SourceId> NotCompared { get; }

    public ImmutableArray<SourceId> NotUsable { get; }

    /// <summary>
    /// Relationships between usable labels that no comparison checks, and why. Reasons that can be read from the line
    /// itself, such as a stretch without a label, are not repeated here.
    /// </summary>
    public ImmutableArray<CoverageLimitation> Limitations { get; }

    /// <summary>False if a resource limit was reached. Comparisons, and differences, may then be missing.</summary>
    public bool IsComplete => Limitations.All(l => l.Kind != CoverageLimitationKind.ResourceLimit);
}
