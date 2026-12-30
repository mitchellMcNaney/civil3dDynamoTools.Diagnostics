using CivilDynamoTools.Development.Probe;

namespace CivilDynamoTools.Diagnostics.Geometry.Tests.Probe;

/// <summary>The four outcomes of exploding must never be confused with each other.</summary>
public class ExplodeAttemptTests
{
    private static Dictionary<RuntimeTypeName, int> Types(params (Type Type, int Count)[] types)
        => types.ToDictionary(t => RuntimeTypeName.From(t.Type), t => t.Count);

    [Fact]
    public void Success_with_no_objects_is_not_a_failure()
    {
        var attempt = ExplodeAttempt.Called(0, Types(), 0, null, 0.5);

        Assert.Equal(nameof(ExplodeOutcome.ReturnedNothing), attempt.Outcome.ToString());
        Assert.Equal("ReturnedNothing, count 0, 0.5 ms", attempt.Describe());
    }

    [Fact]
    public void An_exception_is_a_failure_even_when_objects_had_been_returned()
    {
        var attempt = ExplodeAttempt.Called(2, Types((typeof(string), 2)), 0, FailureKind.From(new InvalidOperationException("secret")), 1);

        Assert.Equal(nameof(ExplodeOutcome.Failed), attempt.Outcome.ToString());
        Assert.Contains("count 2", attempt.Describe());
        Assert.Contains("error InvalidOperationException", attempt.Describe());
        Assert.DoesNotContain("secret", attempt.Describe());
    }

    [Fact]
    public void Returned_objects_are_listed_by_type()
        => Assert.Equal("ReturnedObjects, count 3, 1.0 ms, types Object 1, String 2",
            ExplodeAttempt.Called(3, Types((typeof(string), 2), (typeof(object), 1)), 0, null, 1).Describe());

    [Fact]
    public void A_call_that_was_never_made_has_no_count()
    {
        Assert.Null(ExplodeAttempt.NotCalled.ReturnedCount);
        Assert.StartsWith("NotAttempted", ExplodeAttempt.NotCalled.Describe());
    }

    [Fact]
    public void Count_and_enumeration_disagreeing_is_called_out()
        => Assert.Contains("DISAGREE", ExplodeAttempt.Called(1, Types(), 0, null, 1).Describe());

    [Fact]
    public void Pieces_already_in_the_drawing_are_called_out()
        => Assert.Contains("ALREADY IN DRAWING 1", ExplodeAttempt.Called(1, Types((typeof(string), 1)), 1, null, 1).Describe());

    [Fact]
    public void Types_from_other_code_are_not_named()
        => Assert.Equal("OtherType", RuntimeTypeName.From(typeof(ExplodeAttemptTests)).ToString());
}
