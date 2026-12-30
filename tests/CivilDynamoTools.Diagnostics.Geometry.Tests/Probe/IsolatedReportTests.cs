using CivilDynamoTools.Development.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

public class IsolatedReportTests
{
    private static readonly AuditSnapshot Quiet = new(new Dictionary<(ProbeStep, AuditEvent), int>(), [], false, 0, 0);

    private static readonly IsolatedReport Clean = new()
    {
        Stop = IsolatedStop.None,
        Context = new(ApplicationContext: true, CommandActive: false, TransactionsAlreadyActive: 0, WorkingDatabaseIsActiveDrawing: true),
        ActiveAudit = Quiet,
        ActiveBlocksBefore = new(13, 2),
        ActiveBlocksAfter = new(13, 2),
    };

    // ---- Is the drawing saved? DBMOD bits: 1 objects, 2 symbol table, 4 variables, 8 window, 16 view, 32 fields ----

    [Theory]
    [InlineData(0, nameof(SaveState.Saved))]
    [InlineData(16, nameof(SaveState.ViewChangedOnly))]
    [InlineData(8, nameof(SaveState.ViewChangedOnly))]
    [InlineData(24, nameof(SaveState.ViewChangedOnly))]
    [InlineData(1, nameof(SaveState.UnsavedChanges))]
    [InlineData(4, nameof(SaveState.UnsavedChanges))]
    [InlineData(21, nameof(SaveState.UnsavedChanges))]
    [InlineData(32, nameof(SaveState.UnsavedChanges))]
    [InlineData(1024, nameof(SaveState.UnsavedChanges))]
    public void Only_view_and_window_changes_are_ignored(int dbmod, string expected)
        => Assert.Equal(expected, DrawingChecks.FromDbmod(dbmod).ToString());

    // ---- Is the file local? ----

    [Theory]
    [InlineData(@"C:\Example\Scratch.dwg", true)]
    [InlineData(@"c:/Example/Scratch.dwg", true)]
    [InlineData(@"N:\Example\Scratch.dwg", false)]
    [InlineData(@"\\server\share\Scratch.dwg", false)]
    [InlineData(@"\\?\UNC\server\share\Scratch.dwg", false)]
    [InlineData(@"\\?\C:\Example\Scratch.dwg", false)]
    [InlineData("Scratch.dwg", false)]
    [InlineData("C:Scratch.dwg", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_full_paths_on_a_fixed_drive_are_local(string? path, bool expected)
        => Assert.Equal(expected, DrawingChecks.IsLocalFile(path, root => root == @"C:\" ? DriveType.Fixed : DriveType.Network));

    // ---- Has the active drawing changed? ----

    [Fact]
    public void A_quiet_active_drawing_is_unchanged()
        => Assert.False(Clean.ActiveDrawingChanged);

    [Fact]
    public void Without_an_audit_the_answer_is_unknown_not_unchanged()
    {
        IsolatedReport report = Clean with { ActiveAudit = null };

        Assert.Null(report.ActiveDrawingChanged);
        Assert.Contains("ACTIVE DRAWING CHANGED: unknown", report.Build(3));
    }

    [Fact]
    public void Without_a_block_count_a_quiet_audit_is_not_enough()
        => Assert.Null((Clean with { ActiveBlocksAfter = null }).ActiveDrawingChanged);

    [Fact]
    public void An_event_counts_as_a_change_even_without_a_block_count()
        => Assert.True((Clean with { ActiveAudit = Quiet with { HandleSeedChanged = true }, ActiveBlocksAfter = null }).ActiveDrawingChanged);

    [Fact]
    public void A_different_dbmod_is_a_change()
        => Assert.True((Clean with { ActiveAudit = Quiet with { DbmodAfter = 1 } }).ActiveDrawingChanged);

    [Fact]
    public void Dbmod_that_was_already_set_is_not_a_change()
        => Assert.False((Clean with { ActiveAudit = Quiet with { DbmodBefore = 16, DbmodAfter = 16 } }).ActiveDrawingChanged);

    [Fact]
    public void An_addition_that_was_undone_is_still_a_change()
    {
        IsolatedReport report = Clean with
        {
            ActiveAudit = Quiet with
            {
                Observed = new Dictionary<(ProbeStep, AuditEvent), int>
                {
                    [(ProbeStep.ExplodeLabel, AuditEvent.ObjectAdded)] = 3,
                    [(ProbeStep.Closing, AuditEvent.ObjectAdditionUndone)] = 3,
                },
            },
        };

        string text = report.Build(3);

        Assert.Contains("ACTIVE DRAWING CHANGED: yes", text);
        Assert.Contains("ObjectAdded during ExplodeLabel: 3", text);
        Assert.Contains("ObjectAdditionUndone during Closing: 3", text);
    }

    [Fact]
    public void An_extra_block_counts_as_a_change()
        => Assert.True((Clean with { ActiveBlocksAfter = new(14, 3) }).ActiveDrawingChanged);

    [Fact]
    public void Changes_in_the_isolated_database_are_not_changes_to_the_active_drawing()
    {
        IsolatedReport report = Clean with
        {
            IsolatedAudit = Quiet with
            {
                HandleSeedChanged = true,
                Observed = new Dictionary<(ProbeStep, AuditEvent), int> { [(ProbeStep.ExplodeLabel, AuditEvent.ObjectAdded)] = 4 },
            },
            IsolatedBlocksBefore = new(13, 2),
            IsolatedBlocksAfter = new(14, 3),
        };

        Assert.False(report.ActiveDrawingChanged);
        string text = report.Build(3);
        Assert.True(text.IndexOf("ObjectAdded during ExplodeLabel: 4") > text.LastIndexOf("ISOLATED DATABASE"), "Listed under the active drawing.");
    }

    // ---- Report text ----

    [Fact]
    public void Labels_without_text_stay_visible_in_the_counts()
        => Assert.Contains("Selected: 15; attempted: 15; with text: 12",
            (Clean with { LabelsSelected = 15, LabelsAttempted = 15, LabelsWithText = 12 }).Build(3));

    [Fact]
    public void An_early_stop_names_its_reason()
        => Assert.Contains("STOPPED EARLY: UnsavedChanges", (Clean with { Stop = IsolatedStop.UnsavedChanges }).Build(3));

    [Fact]
    public void Facts_that_could_not_be_read_are_unknown_rather_than_no()
    {
        string text = (Clean with { Context = new(null, null, null, null) }).Build(3);

        Assert.Contains("Application context: unknown; command active: unknown", text);
        Assert.Contains("Transactions already active: unknown; working database is the active drawing: unknown", text);
    }

    [Fact]
    public void Geometry_that_was_not_requested_is_reported_as_not_read()
        => Assert.Contains("not read", Clean.Build(3));

    [Fact]
    public void Com_objects_from_the_active_drawing_are_called_out()
    {
        IsolatedReport report = Clean with
        {
            Geometry = new GeometryFacts
            {
                OwnerTestWorksOnActiveDrawing = true,
                ParcelOwners = new Dictionary<ComOwner, int> { [ComOwner.ActiveDrawing] = 5 },
                SegmentOwners = new Dictionary<ComOwner, int>(),
                ActiveParcels = 5,
                IsolatedParcels = 5,
                IsolatedElements = 20,
                SameTopologyAsActive = true,
            },
        };

        Assert.Contains("isolated parcels whose COM object belongs to ActiveDrawing: 5", report.Build(3));
    }

    // ---- Timing: the first label is kept apart ----

    [Fact]
    public void The_first_time_does_not_affect_the_median_of_the_rest()
    {
        TimingSummary? t = TimingSummary.From([50, 3, 1, 2, 10]);

        Assert.Equal(new TimingSummary(5, 50, 2.5, 10, 66), t);
    }

    [Fact]
    public void One_label_has_no_later_times()
        => Assert.Equal(new TimingSummary(1, 44.7, null, null, 44.7), TimingSummary.From([44.7]));

    [Fact]
    public void A_single_label_is_not_reported_as_having_others()
        => Assert.Contains("Roll back, per label: 44.7 for 1 label", (Clean with { RollbackTimes = TimingSummary.From([44.7]) }).Build(3));

    [Fact]
    public void No_labels_give_no_summary()
        => Assert.Null(TimingSummary.From([]));
}
