using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;

namespace CivilDynamoTools.QA.Core.Results;

/// <summary>What the numbers show. It says nothing about the cause of a difference.</summary>
public enum ArithmeticOutcome
{
    /// <summary>The displayed totals are exactly equal.</summary>
    Agrees = 1,
    /// <summary>
    /// Rounding every label to its nearest last place could give this difference. That does not show that
    /// rounding caused it, nor that the line as a whole is consistent.
    /// </summary>
    CompatibleWithRounding,
    /// <summary>Exactly at the rounding limit. It depends on how values halfway between two places are rounded.</summary>
    MidpointUncertain,
    /// <summary>Rounding to the nearest place cannot give this difference.</summary>
    NotExplainedByRounding,
}

/// <summary>How important a finding is. Separate from its cause and from its confidence.</summary>
public enum Severity
{
    None = 0,
    Informational,
    Warning,
    High,
}

/// <summary>Either an <see cref="ArithmeticResult"/> or an <see cref="UnresolvedResult"/>.</summary>
public abstract class Evaluation
{
    private protected Evaluation() { }
}

/// <summary>The comparison was made.</summary>
public sealed class ArithmeticResult : Evaluation
{
    /// <param name="difference">
    /// Largest total minus smallest total. In a group of more than two labels, this and the limit describe
    /// the pair that decides the severity.
    /// </param>
    /// <param name="roundingLimit">Half of the last displayed place, added up over all values.</param>
    /// <param name="isContradiction">
    /// Different values on one established extent, with the same precision and unit. Always High.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The parts do not fit together. In particular, a difference can never be recorded as agreement or
    /// without at least a warning.
    /// </exception>
    public ArithmeticResult(
        decimal difference,
        decimal roundingLimit,
        ArithmeticOutcome outcome,
        Severity severity,
        bool isContradiction = false)
    {
        if (difference < 0) throw new ArgumentOutOfRangeException(nameof(difference));
        if (roundingLimit <= 0) throw new ArgumentOutOfRangeException(nameof(roundingLimit));
        Guard.Defined(outcome, nameof(outcome));
        Guard.Defined(severity, nameof(severity));

        if ((difference == 0) != (outcome == ArithmeticOutcome.Agrees))
            throw new ArgumentException("Totals agree exactly when their difference is zero.", nameof(outcome));
        if ((difference == 0) != (severity < Severity.Warning))
            throw new ArgumentException("Every difference is at least a warning, and only a difference is.", nameof(severity));
        if (isContradiction && difference == 0)
            throw new ArgumentException("Equal values do not contradict each other.", nameof(isContradiction));
        if ((isContradiction || outcome == ArithmeticOutcome.NotExplainedByRounding) != (severity == Severity.High))
            throw new ArgumentException(
                "Contradictions and differences not explained by rounding are High, and nothing else is.", nameof(severity));

        Difference = difference;
        RoundingLimit = roundingLimit;
        Outcome = outcome;
        Severity = severity;
        IsContradiction = isContradiction;
    }

    public decimal Difference { get; }

    public decimal RoundingLimit { get; }

    public ArithmeticOutcome Outcome { get; }

    public Severity Severity { get; }

    public bool IsContradiction { get; }
}

/// <summary>
/// The comparison is possible, but would need a choice between labels that show different values for the
/// same extent. It is never counted as agreement.
/// </summary>
public sealed class UnresolvedResult : Evaluation
{
    /// <param name="disputedSources">All labels with a value that would have to be chosen from.</param>
    public UnresolvedResult(IEnumerable<SourceId> disputedSources)
    {
        DisputedSources = [.. Guard.Items(disputedSources, nameof(disputedSources)).Distinct().Order()];
        if (DisputedSources.Length < 2)
            throw new ArgumentException("A dispute needs at least two labels.", nameof(disputedSources));
    }

    public ImmutableArray<SourceId> DisputedSources { get; }
}
