namespace SquadronSolver;

internal static class SelfTests
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException($"FAIL: {name}");
        Console.WriteLine($"PASS: {name}");
    }

    public static void Run()
    {
        Recruit[] team = { new("1", "marauder", "hyur", 60), new("2", "gladiator", "elezen", 60),
            new("3", "archer", "lalafell", 60), new("4", "conjurer", "roegadyn", 60) };
        var input = new SolveInput(new(50, new(400, 290, 350)), team, new(40, 80, 80), 200);
        var p = Solver.Solve(input).Plans.Single();
        Check(p.Trainings.SequenceEqual(new[] { Drill.Physical }) && p.Projected == new Stats(410, 295, 351), "one physical drill");
        var now = Solver.Solve(input with { Mission = new(50, new(370, 315, 371)) }).Plans.Single();
        Check(now.Trainings.Length == 0 && now.Projected == new Stats(370, 315, 371), "zero-training match");
        var partial = Solver.Solve(input with { MaxTrainings = 0, IncludePartial = true }).Plans.Single();
        Check(partial.RequirementsMet == 2 && partial.Shortfall == new Stats(30, 0, 0), "two-stat fallback");
        Check(Solver.TryApplyTraining(default, 200, Drill.Physical, TrainingPolicy.BoundedGrowth, out var growth) && growth == new Stats(40, 0, 0)
            && !Solver.TryApplyTraining(default, 200, Drill.Physical, TrainingPolicy.WebsiteWorker, out _), "below-cap policies differ");
        Check(!Solver.TryApplyTraining(new(60, 60, 60), 200, Drill.Physical, TrainingPolicy.BoundedGrowth, out _)
            && Solver.TryApplyTraining(new(60, 60, 60), 200, Drill.Physical, TrainingPolicy.WebsiteWorker, out var over) && over.Sum == 220,
            "combined cap is enforced only by bounded growth");
        var learner = team[0] with { Level = 49, Xp = 23000, Chemistry = new("above_50", "phy", 10) };
        Check(Solver.ApplyXp(learner, 2000).Level == 49 && Solver.ApplyXp(learner, 2000).Xp == 25000 &&
            Solver.ApplyXp(learner, 3000).Level == 50 && Solver.ApplyXp(learner, 3000).Xp == 0, "general training crosses level 50");
        var chemistryInput = new SolveInput(new(50, new(325, 230, 285)), new[] { learner, team[1], team[2], team[3] }, default, 0, 1);
        var levelPlan = Solver.Solve(chemistryInput).Plans.Single();
        Check(levelPlan.Trainings.SequenceEqual(new[] { Drill.General }) && levelPlan.Team[0].ChemistryActive &&
            levelPlan.Projected == new Stats(328, 232, 287), "level-up reactivates stat chemistry");
        var affinityTeam = new[] { team[0] with { Chemistry = new("same_class", "phy", 10, true) }, team[1], team[2], team[3] };
        var affinityPlan = Solver.Solve(new(new(50, default, new[] { "marauder", "hyur" }), affinityTeam, default, 0, 0)).Plans.Single();
        Check(affinityPlan.Projected == new Stats(395, 235, 291), "affinity doubles once and floors each recipient");
        var eight = team.Concat(team.Select(r => r with { Id = r.Id + "b" })).ToArray();
        Check(Solver.Solve(input with { Recruits = eight, MaxTrainings = 0 }).TeamsChecked == 70, "eight recruits produce 70 teams");
        var options = Solver.ClassNames.Concat(Solver.RaceNames).ToArray();
        Check(Solver.ClassNames.Count == 9 && Solver.RaceNames.Count == 6 && options.All(option =>
            Solver.Solve(input with { Mission = input.Mission with { Affinity = new[] { option } } }).TeamsChecked == 1),
            "every affinity dropdown option is accepted");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try { Solver.Solve(input, cancelled.Token); }
        catch (OperationCanceledException) { Check(true, "cancellation"); return; }
        Check(false, "cancellation");
    }
}
