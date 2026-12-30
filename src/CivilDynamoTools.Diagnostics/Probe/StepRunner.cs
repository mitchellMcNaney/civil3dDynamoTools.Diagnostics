using System.Diagnostics;
using AcadException = Autodesk.AutoCAD.Runtime.Exception;

namespace CivilDynamoTools.Diagnostics.Probe;

internal sealed record ProbeFailure(ProbeStep Step, FailureKind Kind, string LocalMessage);

/// <summary>Runs one step at a time, recording its time and any failure so that later steps still run.</summary>
/// <param name="audits">Every audit that should file its events under the running step.</param>
internal sealed class StepRunner(params ChangeAudit[] audits)
{
    public Dictionary<ProbeStep, (int Attempts, int Failures, double Milliseconds)> Stats { get; } = new();

    public static ProbeFailure Describe(ProbeStep step, Exception ex)
        => new(step, FailureKind.From(ex, (ex as AcadException)?.ErrorStatus), ex.Message);

    public T? Run<T>(ProbeStep step, List<ProbeFailure> failures, Func<T> action)
    {
        ProbeStep previous = audits[0].Current;
        SetCurrent(step);
        long start = Stopwatch.GetTimestamp();
        int failed = 0;
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            failed = 1;
            failures.Add(Describe(step, ex));
            return default;
        }
        finally
        {
            var s = Stats.GetValueOrDefault(step);
            Stats[step] = (s.Attempts + 1, s.Failures + failed, s.Milliseconds + Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            SetCurrent(previous);
        }
    }

    /// <returns>False if the step failed.</returns>
    public bool Run(ProbeStep step, List<ProbeFailure> failures, Action action)
        => Run(step, failures, () =>
        {
            action();
            return true;
        });

    public void SetCurrent(ProbeStep step)
    {
        foreach (ChangeAudit audit in audits)
            audit.Current = step;
    }
}
