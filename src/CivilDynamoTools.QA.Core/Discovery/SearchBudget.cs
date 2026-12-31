namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>
/// Limits that protect the computer from an unusual line. No realistic line comes near them. Reaching one is reported and
/// never looks like a finished search.
/// </summary>
/// <param name="Comparisons">Considered, including those that turn out to be known.</param>
/// <param name="Labels">In all chains together. It limits memory, because every chain is kept as evidence.</param>
/// <param name="Points">On the line. The search keeps one bit for every pair of points.</param>
internal sealed record SearchLimits(int Comparisons, long Labels, int Points)
{
    public static SearchLimits Default { get; } = new(Comparisons: 100_000, Labels: 10_000_000, Points: 20_000);
}

/// <summary>What is left of the limits for one line.</summary>
internal sealed class SearchBudget(SearchLimits limits)
{
    private int _comparisons = limits.Comparisons;
    private long _labels = limits.Labels;

    /// <returns>False if this comparison would exceed a limit.</returns>
    public bool TryUse(int labels)
    {
        if (_comparisons < 1 || _labels < labels) return false;
        _comparisons--;
        _labels -= labels;
        return true;
    }
}
