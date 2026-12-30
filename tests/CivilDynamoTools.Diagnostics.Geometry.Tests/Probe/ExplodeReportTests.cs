using CivilDynamoTools.Diagnostics.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

public class ExplodeReportTests
{
    private static readonly AuditSnapshot Quiet = new(new Dictionary<(ProbeStep, AuditEvent), int>(), [], false, 0, 0);

    private static readonly ContextFacts Context = new(ProbeHost.Dynamo, true, true, true, true, 0, CommandState.None, ApartmentState.STA, 1);

    private static Dictionary<RuntimeTypeName, int> Types(params (Type Type, int Count)[] types)
        => types.ToDictionary(t => RuntimeTypeName.From(t.Type), t => t.Count);

    private static string Report(params ExplodeVariantReport[] variants)
        => ExplodeReport.Build(2, new Dictionary<VersionOf, Version?>(), Context, variants);

    // ---- The four outcomes must never be confused with each other ----

    [Fact]
    public void Success_with_no_objects_is_not_a_failure()
    {
        var attempt = ExplodeAttempt.Called(1, 0, Types(), 0, null, 0.5);

        Assert.Equal(nameof(ExplodeOutcome.ReturnedNothing), attempt.Outcome.ToString());
        Assert.Equal("level 1: ReturnedNothing, count 0, 0.5 ms", attempt.Describe());
    }

    [Fact]
    public void An_exception_is_a_failure_even_when_objects_had_been_returned()
    {
        var attempt = ExplodeAttempt.Called(1, 2, Types((typeof(string), 2)), 0, FailureKind.From(new InvalidOperationException("secret")), 1);

        Assert.Equal(nameof(ExplodeOutcome.Failed), attempt.Outcome.ToString());
        Assert.Contains("count 2", attempt.Describe());
        Assert.Contains("error InvalidOperationException", attempt.Describe());
        Assert.DoesNotContain("secret", attempt.Describe());
    }

    [Fact]
    public void Returned_objects_are_listed_by_type()
        => Assert.Equal("level 2: ReturnedObjects, count 3, 1.0 ms, types Object 1, String 2",
            ExplodeAttempt.Called(2, 3, Types((typeof(string), 2), (typeof(object), 1)), 0, null, 1).Describe());

    [Fact]
    public void A_call_that_was_never_made_has_no_count()
    {
        var attempt = ExplodeAttempt.NotCalled(2, SkipReason.ChangeObserved);

        Assert.Null(attempt.ReturnedCount);
        Assert.Equal("level 2: NotAttempted (ChangeObserved)", attempt.Describe());
    }

    [Fact]
    public void Count_and_enumeration_disagreeing_is_called_out()
        => Assert.Contains("DISAGREE", ExplodeAttempt.Called(1, 1, Types(), 0, null, 1).Describe());

    [Fact]
    public void Pieces_already_in_the_drawing_are_called_out()
        => Assert.Contains("ALREADY IN DRAWING 1", ExplodeAttempt.Called(1, 1, Types((typeof(string), 1)), 1, null, 1).Describe());

    // ---- Any sign of a change must count as one ----

    [Fact]
    public void A_quiet_run_with_the_same_blocks_is_unchanged()
        => Assert.False(Ran(Quiet, new(5, 2), new(5, 2)).ChangeObserved);

    [Fact]
    public void A_block_left_behind_is_a_change_even_if_no_event_was_seen()
        => Assert.True(Ran(Quiet, new(5, 2), new(6, 3)).ChangeObserved);

    [Fact]
    public void A_moved_handle_seed_is_a_change()
        => Assert.True(Ran(Quiet with { HandleSeedChanged = true }, new(5, 2), new(5, 2)).ChangeObserved);

    [Fact]
    public void A_different_dbmod_is_a_change()
        => Assert.True(Ran(Quiet with { DbmodAfter = 1 }, new(5, 2), new(5, 2)).ChangeObserved);

    [Fact]
    public void Dbmod_that_was_already_set_is_not_a_change()
        => Assert.False(Ran(Quiet with { DbmodBefore = 16, DbmodAfter = 16 }, new(5, 2), new(5, 2)).ChangeObserved);

    [Fact]
    public void An_addition_that_was_undone_is_still_reported()
    {
        var audit = Quiet with
        {
            Observed = new Dictionary<(ProbeStep, AuditEvent), int>
            {
                [(ProbeStep.ExplodeLabel, AuditEvent.ObjectAdded)] = 3,
                [(ProbeStep.Closing, AuditEvent.ObjectAdditionUndone)] = 3,
            },
        };

        string text = Report(Ran(audit, new(5, 2), new(5, 2)));

        Assert.Contains("CHANGE OBSERVED: yes", text);
        Assert.Contains("ObjectAdded during ExplodeLabel: 3", text);
        Assert.Contains("ObjectAdditionUndone during Closing: 3", text);
    }

    // ---- Report text ----

    [Fact]
    public void A_variant_that_was_stopped_says_so()
        => Assert.Contains("NotAttempted: an earlier variant changed something",
            Report(new ExplodeVariantReport { Variant = ExplodeVariant.IsolatedLocked, Run = false }));

    [Fact]
    public void Facts_that_could_not_be_read_are_unknown_rather_than_no()
    {
        ContextFacts unread = Context with { ApplicationContext = null, Command = null, TransactionsAlreadyActive = null };

        string text = ExplodeReport.Build(2, new Dictionary<VersionOf, Version?>(), unread, []);

        Assert.Contains("Application context: unknown", text);
        Assert.Contains("Active command: unknown", text);
        Assert.Contains("Transactions already active: unknown", text);
    }

    [Fact]
    public void Types_from_other_code_are_not_named()
        => Assert.Equal("OtherType", RuntimeTypeName.From(typeof(ExplodeReportTests)).ToString());

    private static ExplodeVariantReport Ran(AuditSnapshot audit, BlockCensus before, BlockCensus after) => new()
    {
        Variant = ExplodeVariant.Isolated,
        Run = true,
        Audit = audit,
        BlocksBefore = before,
        BlocksAfter = after,
    };
}
