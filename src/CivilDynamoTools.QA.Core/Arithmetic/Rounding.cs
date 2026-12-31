using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Arithmetic;

/// <summary>
/// What rounding every label to its nearest last place could explain. That Civil 3D rounds this way is an
/// assumption: it has not been verified, and label styles may be able to round differently.
/// </summary>
internal static class Rounding
{
    /// <summary>
    /// How far a value can be from its true length: 0.005 for two decimals. Needs one decimal more than the value.
    /// </summary>
    public static decimal HalfOfLastPlace(int decimalPlaces) => new(5, 0, 0, isNegative: false, (byte)(decimalPlaces + 1));

    /// <remarks>
    /// Exactly at the limit is a separate answer. It is possible only if a value halfway between two places can be
    /// rounded in either direction. There is no tolerance: all three numbers are exact.
    /// </remarks>
    public static ArithmeticOutcome Classify(decimal signedDifference, decimal limit) =>
        Math.Abs(signedDifference).CompareTo(limit) switch
        {
            _ when signedDifference == 0 => ArithmeticOutcome.Agrees,
            < 0 => ArithmeticOutcome.CompatibleWithRounding,
            0 => ArithmeticOutcome.MidpointUncertain,
            > 0 => ArithmeticOutcome.NotExplainedByRounding,
        };
}
