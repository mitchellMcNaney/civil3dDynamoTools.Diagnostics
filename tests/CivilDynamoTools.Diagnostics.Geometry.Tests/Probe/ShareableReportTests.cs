using CivilDynamoTools.Development.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

public class ShareableReportTests
{
    private sealed class ClientSecretException : Exception
    {
        public ClientSecretException() : base("C:\\Client\\Plat.dwg") { }
    }

    [Fact]
    public void Exception_messages_are_never_included()
    {
        var report = new ShareableReport();
        report.Failures[(ProbeStep.ExplodeLabel, FailureKind.From(new InvalidOperationException("Handle 2A7F in C:\\Client\\Plat.dwg")))] = 2;

        string text = report.Build();

        Assert.Contains("ExplodeLabel InvalidOperationException: 2", text);
        Assert.DoesNotContain("2A7F", text);
        Assert.DoesNotContain("Client", text);
    }

    [Fact]
    public void Exception_types_from_other_code_are_not_named()
        => Assert.Equal("OtherException", FailureKind.From(new ClientSecretException()).Name);

    [Fact]
    public void Defined_status_codes_are_added_and_undefined_ones_ignored()
    {
        var exception = new InvalidOperationException("secret");

        Assert.Equal("InvalidOperationException:Friday", FailureKind.From(exception, DayOfWeek.Friday).Name);
        Assert.Equal("InvalidOperationException", FailureKind.From(exception, (DayOfWeek)99).Name);
    }

    [Fact]
    public void Shapes_appear_only_when_requested()
    {
        var withoutShapes = new ShareableReport();
        var withShapes = new ShareableReport { Shapes = new() };
        withShapes.Shapes![(AnnotationCategory.MText, CandidateSource.MTextPlainText, TextMask.Mask("Smith 125.00' (M)"))] = 3;

        Assert.DoesNotContain("SHAPES", withoutShapes.Build());
        Assert.Contains("MText/MTextPlainText 3: A 999.99' (M)", withShapes.Build());
        Assert.DoesNotContain("Smith", withShapes.Build());
    }

    [Fact]
    public void Observed_changes_are_reported_without_naming_a_cause()
    {
        var report = new ShareableReport { DbmodBefore = 0, DbmodAfter = 1, HandleSeedChanged = true };
        report.ObservedChanges[(ProbeStep.ExplodeLabel, AuditEvent.ObjectAdded)] = 4;

        string text = report.Build();

        Assert.Contains("cause not established", text);
        Assert.Contains("ObjectAdded during ExplodeLabel: 4", text);
        Assert.Contains("Handle seed changed: yes", text);
        Assert.Contains("DBMOD before/after: 0 / 1", text);
    }

    [Fact]
    public void Found_processed_and_readable_counts_are_all_shown()
    {
        var report = new ShareableReport();
        report.Categories[AnnotationCategory.ParcelSegmentLabel] = new(120, 25, 20);

        Assert.Contains("ParcelSegmentLabel: 120 / 25 / 20", report.Build());
    }
}
