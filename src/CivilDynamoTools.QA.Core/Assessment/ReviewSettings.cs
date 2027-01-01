namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>What the caller can choose for a review. Nothing here changes a comparison.</summary>
public sealed record ReviewSettings
{
    /// <param name="closePointDistance">See <see cref="ClosePointDistance"/>.</param>
    public ReviewSettings(double closePointDistance = 0.05)
    {
        // Written so that NaN fails as well.
        if (!(closePointDistance >= 0 && double.IsFinite(closePointDistance)))
            throw new ArgumentOutOfRangeException(nameof(closePointDistance), closePointDistance, "A distance must be a finite number, and not negative.");
        ClosePointDistance = closePointDistance;
    }

    public static ReviewSettings Default { get; } = new();

    /// <summary>Two neighboring points at most this far apart are reported as suspiciously close.</summary>
    /// <remarks>
    /// In the unit of the stations, whatever unit the labels show. Nothing is converted. The default is meant for stations in
    /// feet, so a caller with other stations has to supply its own value.
    /// </remarks>
    public double ClosePointDistance { get; }
}
