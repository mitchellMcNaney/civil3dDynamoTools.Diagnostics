namespace CivilDynamoTools.Development.Probe;

internal enum SaveState
{
    Saved,

    /// <summary>Only the view or window changed, for example by panning.</summary>
    ViewChangedOnly,
    UnsavedChanges,
}

/// <summary>Decides whether a drawing's saved file may be loaded.</summary>
internal static class DrawingChecks
{
    private const int WindowModified = 8;
    private const int ViewModified = 16;

    /// <summary>
    /// Every DBMOD bit other than window and view counts as unsaved, including any this code does not know.
    /// A clean DBMOD is necessary but does not prove that the file and the open drawing match.
    /// </summary>
    public static SaveState FromDbmod(int dbmod)
        => dbmod == 0 ? SaveState.Saved
            : (dbmod & ~(WindowModified | ViewModified)) == 0 ? SaveState.ViewChangedOnly
            : SaveState.UnsavedChanges;

    /// <summary>True only for a full path on a fixed local drive. Network shares and mapped drives are not local.</summary>
    /// <param name="driveType">Looks up a drive root such as C:\.</param>
    public static bool IsLocalFile(string? path, Func<string, DriveType> driveType)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] is not ('\\' or '/'))
            return false; // also rejects \\server\share and \\?\ paths
        return driveType(char.ToUpperInvariant(path[0]) + ":\\") == DriveType.Fixed;
    }
}

/// <summary>The first label is kept apart because it can include one-time start-up work.</summary>
internal sealed record TimingSummary(int Count, double First, double? RestMedian, double? RestMax, double Total)
{
    public static TimingSummary? From(IReadOnlyList<double> milliseconds)
    {
        if (milliseconds.Count == 0)
            return null;

        List<double> rest = milliseconds.Skip(1).Order().ToList();
        double? median = rest.Count == 0 ? null
            : rest.Count % 2 == 1 ? rest[rest.Count / 2]
            : (rest[rest.Count / 2 - 1] + rest[rest.Count / 2]) / 2;
        return new TimingSummary(milliseconds.Count, milliseconds[0], median, rest.Count == 0 ? null : rest[^1], milliseconds.Sum());
    }
}
