using System;
using System.Threading;
using System.Threading.Tasks;

namespace SquadronSolver.Dalamud;

/// <summary>
/// Runs <see cref="SquadronSolver.Solver.Solve"/> off the calling (framework) thread with
/// cancellation. Each <see cref="StartSolve"/> call is tagged with a monotonically increasing
/// generation; a background run's completion is only published if no newer call has superseded
/// it, so a stale/cancelled result can never overwrite a fresher one. The callbacks passed to
/// <see cref="StartSolve"/> only ever run on the calling thread, via <see cref="Poll"/> — never
/// directly from the background task's continuation — so callers may safely touch ImGui from
/// them as long as <see cref="Poll"/> itself is only called from the window's own Draw tick.
/// </summary>
public sealed class SolveCoordinator : IDisposable
{
    private readonly object sync = new();
    private CancellationTokenSource? cts;
    private int generation;
    private int publishedGeneration = -1;
    private PendingResult? pending;

    private sealed record PendingResult(int Generation, SquadronSolver.SolveOutput? Output, Exception? Error);

    public bool IsRunning { get; private set; }

    public void StartSolve(SquadronSolver.SolveInput input)
    {
        Cancel();

        var newCts = new CancellationTokenSource();
        int myGeneration;
        lock (sync)
        {
            generation++;
            myGeneration = generation;
            cts = newCts;
        }

        IsRunning = true;

        Task.Run(() =>
        {
            try
            {
                var result = SquadronSolver.Solver.Solve(input, newCts.Token);
                Publish(myGeneration, result, null);
            }
            catch (OperationCanceledException)
            {
                // Cancelled runs are simply dropped — never published, by design.
            }
            catch (Exception e)
            {
                Publish(myGeneration, null, e);
            }
        });
    }

    public void Cancel()
    {
        lock (sync)
        {
            cts?.Cancel();
            cts?.Dispose();
            cts = null;

            // Advance past whatever generation was in flight so a cancelled run's result
            // (whether it throws OperationCanceledException or narrowly completes first)
            // can never be mistaken for current, and reset IsRunning since a genuinely
            // cancelled run is never going to call Publish.
            generation++;
            pending = null;
            IsRunning = false;
        }
    }

    private void Publish(int runGeneration, SquadronSolver.SolveOutput? output, Exception? error)
    {
        lock (sync)
        {
            if (runGeneration != generation)
                return; // Superseded by a newer StartSolve call — drop it.

            pending = new PendingResult(runGeneration, output, error);
        }
    }

    /// <summary>
    /// Called once per Draw tick on the calling (framework) thread. Returns true exactly once
    /// per completed run, with the latest non-superseded result, then clears it.
    /// </summary>
    public bool Poll(out SquadronSolver.SolveOutput? output, out Exception? error)
    {
        PendingResult? result;
        lock (sync)
        {
            result = pending;
            if (result is null || result.Generation == publishedGeneration)
            {
                output = null;
                error = null;
                return false;
            }

            pending = null;
            publishedGeneration = result.Generation;
        }

        IsRunning = false;
        output = result.Output;
        error = result.Error;
        return true;
    }

    public void Dispose() => Cancel();
}
