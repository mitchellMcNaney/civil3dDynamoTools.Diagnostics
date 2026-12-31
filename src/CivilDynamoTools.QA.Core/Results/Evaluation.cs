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
/// <remarks>
/// The outcome says what the numbers show, the severity how important that is, and the confidence of the
/// <see cref="Comparison"/> how far the relationship can be trusted. None of them replaces another.
/// </remarks>
public sealed class ArithmeticResult : Evaluation
{
    /// <param name="signedDifference">Total of the first route minus total of the second.</param>
    /// <param name="roundingLimit">Half of the last displayed place, added up over all values.</param>
    /// <param name="isContradiction">
    /// Different values on one established extent, with the same precision and unit. Always High.
    /// </param>
    /// <param name="severityLimitedByAssumption">
    /// Rounding cannot explain the difference, but it exists only if an assumed extent is right. It is then a
    /// Warning of any size. Required for that combination, so it cannot happen by mistake.
    /// </param>
    /// <param name="pairs">For labels with the same extent. See <see cref="Pairs"/>.</param>
    /// <param name="alsoShownBy">See <see cref="AlsoShownBy"/>.</param>
    /// <param name="establishedPairsLeftOut">See <see cref="EstablishedPairsLeftOut"/>.</param>
    /// <exception cref="ArgumentException">
    /// The parts do not fit together. In particular, a difference can never be recorded as agreement or
    /// without at least a warning.
    /// </exception>
    public ArithmeticResult(
        decimal signedDifference,
        decimal roundingLimit,
        ArithmeticOutcome outcome,
        Severity severity,
        bool isContradiction = false,
        bool severityLimitedByAssumption = false,
        IEnumerable<LabelPair>? pairs = null,
        IEnumerable<SourceId>? alsoShownBy = null,
        bool establishedPairsLeftOut = false)
    {
        if (roundingLimit <= 0) throw new ArgumentOutOfRangeException(nameof(roundingLimit));
        Guard.Defined(outcome, nameof(outcome));
        Guard.Defined(severity, nameof(severity));

        if ((signedDifference == 0) != (outcome == ArithmeticOutcome.Agrees))
            throw new ArgumentException("Totals agree exactly when their difference is zero.", nameof(outcome));
        if ((signedDifference == 0) != (severity < Severity.Warning))
            throw new ArgumentException("Every difference is at least a warning, and only a difference is.", nameof(severity));
        if (isContradiction && signedDifference == 0)
            throw new ArgumentException("Equal values do not contradict each other.", nameof(isContradiction));
        if (severityLimitedByAssumption && (isContradiction || outcome != ArithmeticOutcome.NotExplainedByRounding))
            throw new ArgumentException(
                "Only a difference that would otherwise be High can be limited, and never a contradiction.", nameof(severityLimitedByAssumption));
        var isHigh = isContradiction || (outcome == ArithmeticOutcome.NotExplainedByRounding && !severityLimitedByAssumption);
        if (isHigh != (severity == Severity.High))
            throw new ArgumentException(
                "Contradictions and differences not explained by rounding are High, unless an assumption limits that. Nothing else is.",
                nameof(severity));

        SignedDifference = signedDifference;
        RoundingLimit = roundingLimit;
        Outcome = outcome;
        Severity = severity;
        IsContradiction = isContradiction;
        EstablishedPairsLeftOut = establishedPairsLeftOut;
        SeverityLimitedByAssumption = severityLimitedByAssumption;
        Pairs = Guard.Items(pairs ?? [], nameof(pairs));
        AlsoShownBy = [.. Guard.Items(alsoShownBy ?? [], nameof(alsoShownBy)).Distinct().Order()];

        if (!Pairs.IsEmpty && (Pairs[0].Result.SignedDifference, Pairs[0].Result.RoundingLimit, Pairs[0].Result.Outcome, Pairs[0].Result.Severity)
            != (signedDifference, roundingLimit, outcome, severity))
            throw new ArgumentException("The first pair decides, so it must have the same numbers.", nameof(pairs));
        if (establishedPairsLeftOut && (isContradiction || Pairs.IsEmpty || Pairs.Any(p => !p.ReliesOnAssumedExtent)))
            throw new ArgumentException("Pairs of established labels were left out, so none can be reported.", nameof(pairs));
    }

    /// <summary>
    /// First route minus second: positive if the first shows more. For a group of more than two labels, the first
    /// label of the deciding pair minus the second.
    /// </summary>
    public decimal SignedDifference { get; }

    /// <summary>The same without the sign.</summary>
    public decimal Difference => Math.Abs(SignedDifference);

    public decimal RoundingLimit { get; }

    public ArithmeticOutcome Outcome { get; }

    public Severity Severity { get; }

    public bool IsContradiction { get; }

    /// <summary>Would be High if the assumed extent were established. The outcome and difference show how far off it is.</summary>
    public bool SeverityLimitedByAssumption { get; }

    /// <summary>
    /// For labels with the same extent: the pair that decides, followed by the most serious pair of every other kind
    /// that differs. The kinds are contradictions, other established labels, and assumed extents. So a
    /// contradiction never hides a large difference that depends on an assumption, or the other way around. Empty
    /// for chains.
    /// </summary>
    public ImmutableArray<LabelPair> Pairs { get; }

    /// <summary>
    /// This group holds established and assumed labels, but only pairs with an assumed one were looked at. The
    /// established labels have a comparison of their own, so that this one cannot change its severity or confidence.
    /// </summary>
    public bool EstablishedPairsLeftOut { get; }

    /// <summary>
    /// Labels that take no part, but show the same value for a length that does, on the same side. The finest
    /// precision among them counts.
    /// </summary>
    public ImmutableArray<SourceId> AlsoShownBy { get; }
}

/// <summary>Two labels with the same extent, compared directly.</summary>
public sealed class LabelPair
{
    public LabelPair(SourceId first, SourceId second, bool reliesOnAssumedExtent, ArithmeticResult result)
    {
        First = Guard.NotNull(first, nameof(first));
        Second = Guard.NotNull(second, nameof(second));
        Result = Guard.NotNull(result, nameof(result));
        ReliesOnAssumedExtent = reliesOnAssumedExtent;
        if (first == second)
            throw new ArgumentException("A label cannot confirm itself.", nameof(second));
        if (result.IsContradiction && reliesOnAssumedExtent)
            throw new ArgumentException("A contradiction needs established extents.", nameof(reliesOnAssumedExtent));
        if (result.SeverityLimitedByAssumption && !reliesOnAssumedExtent)
            throw new ArgumentException("No extent is assumed, so nothing limits the severity.", nameof(reliesOnAssumedExtent));
    }

    public SourceId First { get; }

    public SourceId Second { get; }

    /// <summary>At least one of the two extents is only assumed.</summary>
    public bool ReliesOnAssumedExtent { get; }

    /// <summary>First minus second.</summary>
    public ArithmeticResult Result { get; }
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
