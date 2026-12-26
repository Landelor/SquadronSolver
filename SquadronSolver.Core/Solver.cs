using System.Text.Json;
using System.Text.Json.Serialization;

namespace SquadronSolver;

public readonly record struct Stats(int Physical, int Mental, int Tactical)
{
    [JsonIgnore] public long Sum => (long)Physical + Mental + Tactical;
    public static Stats operator +(Stats a, Stats b) => new(a.Physical + b.Physical, a.Mental + b.Mental, a.Tactical + b.Tactical);
    public Stats Positive() => new(Math.Max(0, Physical), Math.Max(0, Mental), Math.Max(0, Tactical));
    public bool Within(int cap) => Physical >= 0 && Physical <= cap && Mental >= 0 && Mental <= cap && Tactical >= 0 && Tactical <= cap;
    public int Meets(Stats t) => (Physical >= t.Physical ? 1 : 0) + (Mental >= t.Mental ? 1 : 0) + (Tactical >= t.Tactical ? 1 : 0);
    public Stats Shortfall(Stats t) => new(Math.Max(0, t.Physical - Physical), Math.Max(0, t.Mental - Mental), Math.Max(0, t.Tactical - Tactical));
}

public enum Drill { Physical, Mental, Tactical, PhysicalMental, PhysicalTactical, MentalTactical, General }
public enum TrainingPolicy { BoundedGrowth, WebsiteWorker }
public sealed record Chemistry(string Trigger, string Effect, int BonusPercent, bool AppliesToAll = false, int Priority = 0);
public sealed record Recruit(string Id, string Class, string Race, int Level, int Xp = 0, bool Used = true, string? Name = null, Chemistry? Chemistry = null);
public sealed record Mission(int Level, Stats Requirements, string[]? Affinity = null);
public sealed record SolveInput(Mission Mission, Recruit[] Recruits, Stats TrainingBonuses, int TrainingCap,
    int MaxTrainings = 3, TrainingPolicy Policy = TrainingPolicy.BoundedGrowth, bool IncludePartial = false);
public sealed record Member(string Id, string? Name, string Class, string Race, int InitialLevel, int Level, int Xp, bool ChemistryActive);
public sealed record Plan(Member[] Team, Drill[] Trainings, Stats TrainingBonuses, Stats Projected, Stats Shortfall, int RequirementsMet, int ChemistryPriority);
public sealed record SolveOutput(int TeamsChecked, TrainingPolicy Policy, int MaxTrainings, IReadOnlyList<Plan> Plans);

public static class Solver
{
    private sealed record Tables(Dictionary<string, int[][]> Stats, int[] Xp);
    private sealed record State(Recruit[] Team, Stats Bonuses, Drill[] Path);
    private static readonly Tables Data = LoadTables();
    private static readonly HashSet<string> Races = new() { "au ra", "elezen", "hyur", "lalafell", "miqo'te", "roegadyn" };
    private static readonly HashSet<string> Triggers = new() { "same_class", "same_race", "no_same_class", "no_same_race", "3+_class", "3+_race", "diff_class", "diff_race", "all_diff_class", "all_diff_race", "m_level", "above_50", "in_squadron" };
    private static readonly Drill[] Drills = Enum.GetValues<Drill>();
    /// <summary>Class names accepted in a roster or mission affinity.</summary>
    public static IReadOnlyList<string> ClassNames { get; } = Data.Stats.Keys.Order().ToArray();
    /// <summary>Race names accepted in a roster or mission affinity.</summary>
    public static IReadOnlyList<string> RaceNames { get; } = Races.Order().ToArray();

    private static Tables LoadTables()
    {
        using var stream = typeof(Solver).Assembly.GetManifestResourceStream("SquadronSolver.GameData.json")
            ?? throw new InvalidOperationException("Missing embedded game data.");
        var data = JsonSerializer.Deserialize<Tables>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Empty game data.");
        if (data.Stats.Count != 9 || data.Xp.Length != 59 || data.Xp.Any(x => x <= 0) ||
            data.Stats.Values.Any(rows => rows.Length != 60 || rows.Any(row => row.Length != 3)))
            throw new InvalidOperationException("Invalid game data dimensions.");
        return data;
    }

    public static bool TryApplyTraining(Stats current, int cap, Drill drill, TrainingPolicy policy, out Stats next)
    {
        next = current;
        if (cap is < 0 or > 10000 || !current.Within(cap)) return false;
        Stats delta = drill switch
        {
            Drill.Physical => current.Mental == 0 ? new(40, 0, -40) : current.Tactical == 0 ? new(40, -40, 0) : new(40, -20, -20),
            Drill.Mental => current.Physical == 0 ? new(0, 40, -40) : current.Tactical == 0 ? new(-40, 40, 0) : new(-20, 40, -20),
            Drill.Tactical => current.Physical == 0 ? new(0, -40, 40) : current.Mental == 0 ? new(-40, 0, 40) : new(-20, -20, 40),
            Drill.PhysicalMental => new(20, 20, -40),
            Drill.PhysicalTactical => new(20, -40, 20),
            Drill.MentalTactical => new(-40, 20, 20),
            Drill.General => default,
            _ => throw new ArgumentOutOfRangeException(nameof(drill))
        };
        var raw = current + delta;
        var proposed = current.Sum < cap ? current + delta.Positive() : raw;
        bool legal = policy switch
        {
            TrainingPolicy.WebsiteWorker => raw.Within(cap),
            TrainingPolicy.BoundedGrowth => proposed.Within(cap) && proposed.Sum <= cap,
            _ => throw new ArgumentOutOfRangeException(nameof(policy))
        };
        if (legal) next = proposed;
        return legal;
    }

    public static Recruit ApplyXp(Recruit r, int award)
    {
        if (r.Level is < 1 or > 60 || r.Xp < 0 || award < 0) throw new ArgumentException("Invalid level or XP.");
        int level = r.Level;
        long xp = (long)r.Xp + award;
        while (level < 60 && xp >= Data.Xp[level - 1]) { xp -= Data.Xp[level - 1]; level++; }
        return r with { Level = level, Xp = level == 60 ? 0 : (int)xp };
    }

    private static string Norm(string? s) => (s ?? "").Trim().ToLowerInvariant();
    private static bool HasAffinity(Recruit r, HashSet<string> affinity) => affinity.Contains(r.Class) || affinity.Contains(r.Race);
    private static bool Active(Recruit r, Dictionary<string, int> classes, Dictionary<string, int> races, int missionLevel, HashSet<string> affinity)
    {
        if (r.Chemistry is not { } c) return false;
        if (HasAffinity(r, affinity)) return true;
        return c.Trigger switch
        {
            "same_class" => classes[r.Class] >= 2, "same_race" => races[r.Race] >= 2,
            "no_same_class" => classes[r.Class] == 1, "no_same_race" => races[r.Race] == 1,
            "3+_class" => classes.Values.Any(n => n >= 3), "3+_race" => races.Values.Any(n => n >= 3),
            "diff_class" => classes.Count > 1, "diff_race" => races.Count > 1,
            "all_diff_class" => classes.Count == 4, "all_diff_race" => races.Count == 4,
            "m_level" => r.Level >= missionLevel, "above_50" => r.Level >= 50,
            "in_squadron" => false, // Website planning context, not mission reward XP.
            _ when Data.Stats.ContainsKey(c.Trigger) => classes.GetValueOrDefault(c.Trigger) > (r.Class == c.Trigger ? 1 : 0),
            _ when Races.Contains(c.Trigger) => races.GetValueOrDefault(c.Trigger) > (r.Race == c.Trigger ? 1 : 0),
            _ => false
        };
    }

    private static Plan Evaluate(State state, Recruit[] initial, Mission mission, HashSet<string> affinity,
        Dictionary<string, int> classes, Dictionary<string, int> races)
    {
        var total = state.Bonuses;
        var members = new Member[4];
        int priority = 0;
        var bases = state.Team.Select(r => Data.Stats[r.Class][r.Level - 1]).ToArray();
        for (int i = 0; i < 4; i++)
        {
            var r = state.Team[i];
            bool active = Active(r, classes, races, mission.Level, affinity);
            members[i] = new(r.Id, r.Name, r.Class, r.Race, initial[i].Level, r.Level, r.Xp, active);
            total += new Stats(bases[i][0], bases[i][1], bases[i][2]);
            if (!active || r.Chemistry is not { } c) continue;
            int stat = c.Effect switch { "phy" => 0, "men" => 1, "tac" => 2, _ => -1 };
            if (stat < 0) { priority += c.Priority; continue; }
            int percent = c.BonusPercent * (HasAffinity(r, affinity) ? 2 : 1);
            int bonus = c.AppliesToAll ? bases.Sum(row => row[stat] * percent / 100) : bases[i][stat] * percent / 100;
            total += stat switch { 0 => new Stats(bonus, 0, 0), 1 => new Stats(0, bonus, 0), _ => new Stats(0, 0, bonus) };
        }
        return new(members, state.Path, state.Bonuses, total, total.Shortfall(mission.Requirements), total.Meets(mission.Requirements), priority);
    }

    private static IEnumerable<Recruit[]> Teams(Recruit[] r)
    {
        for (int a = 0; a < r.Length - 3; a++)
        for (int b = a + 1; b < r.Length - 2; b++)
        for (int c = b + 1; c < r.Length - 1; c++)
        for (int d = c + 1; d < r.Length; d++)
            yield return new[] { r[a], r[b], r[c], r[d] };
    }
    private static int GeneralCount(Plan p) => p.Trainings.Count(t => t == Drill.General);
    private static bool BetterAtSameDepth(Plan a, Plan b) => a.Shortfall.Sum < b.Shortfall.Sum ||
        (a.Shortfall.Sum == b.Shortfall.Sum && GeneralCount(a) > GeneralCount(b));

    public static SolveOutput Solve(SolveInput input, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Mission is null || input.Mission.Level is < 1 or > 60 || !input.Mission.Requirements.Within(1000000))
            throw new ArgumentException("Provide a mission level of 1-60 and non-negative requirements.");
        if (input.TrainingCap is < 0 or > 10000 || !input.TrainingBonuses.Within(input.TrainingCap) || input.TrainingBonuses.Sum > input.TrainingCap)
            throw new ArgumentException("Starting bonuses must be non-negative and their sum must not exceed the cap (0-10,000).");
        if (input.MaxTrainings is < 0 or > 3 || !Enum.IsDefined(input.Policy))
            throw new ArgumentException("MaxTrainings must be 0-3 and Policy must be valid.");
        if (input.Recruits is null || input.Recruits.Length is < 4 or > 8 || input.Recruits.Any(r => r is null))
            throw new ArgumentException("Provide 4-8 non-null roster entries.");
        var roster = input.Recruits.Where(r => r.Used).Select(r => r with
        {
            Id = (r.Id ?? "").Trim(), Class = Norm(r.Class), Race = Norm(r.Race),
            Chemistry = r.Chemistry is { } c ? c with { Trigger = Norm(c.Trigger), Effect = Norm(c.Effect) } : null
        }).ToArray();
        if (roster.Length < 4 || roster.Any(r => r.Id.Length == 0) || roster.Select(r => r.Id).Distinct().Count() != roster.Length)
            throw new ArgumentException("Select at least four recruits with unique, non-empty IDs.");
        foreach (var r in roster)
        {
            if (!Data.Stats.ContainsKey(r.Class) || !Races.Contains(r.Race) || r.Level is < 1 or > 60 || r.Xp < 0 ||
                (r.Level == 60 ? r.Xp != 0 : r.Xp >= Data.Xp[r.Level - 1]))
                throw new ArgumentException($"Recruit {r.Id}: invalid class, race, level or current-level XP.");
            if (r.Chemistry is { } c && ((!Triggers.Contains(c.Trigger) && !Data.Stats.ContainsKey(c.Trigger) && !Races.Contains(c.Trigger)) ||
                c.Effect.Length == 0 || c.BonusPercent is < 0 or > 100 || c.Priority is < 0 or > 5))
                throw new ArgumentException($"Recruit {r.Id}: invalid chemistry trigger, effect, bonus or priority.");
        }
        var affinity = (input.Mission.Affinity ?? Array.Empty<string>()).Select(Norm).Where(s => s.Length > 0).ToHashSet();
        if (affinity.Any(s => !Data.Stats.ContainsKey(s) && !Races.Contains(s)))
            throw new ArgumentException("Affinity entries must be supported classes or races.");
        var plans = new List<Plan>();
        int checkedTeams = 0;
        foreach (var team in Teams(roster))
        {
            token.ThrowIfCancellationRequested();
            checkedTeams++;
            var classes = team.GroupBy(r => r.Class).ToDictionary(g => g.Key, g => g.Count());
            var races = team.GroupBy(r => r.Race).ToDictionary(g => g.Key, g => g.Count());
            var frontier = new List<State> { new(team, input.TrainingBonuses, Array.Empty<Drill>()) };
            Plan? full = null, partial = null;
            for (int depth = 0; depth <= input.MaxTrainings && frontier.Count > 0; depth++)
            {
                foreach (var state in frontier)
                {
                    token.ThrowIfCancellationRequested();
                    var plan = Evaluate(state, team, input.Mission, affinity, classes, races);
                    if (plan.RequirementsMet == 3 && (full is null || BetterAtSameDepth(plan, full))) full = plan;
                    if (input.IncludePartial && plan.RequirementsMet == 2 &&
                        (partial is null || (partial.Trainings.Length == depth && BetterAtSameDepth(plan, partial)))) partial = plan;
                }
                if (full is not null || depth == input.MaxTrainings) break;
                var next = new List<State>();
                foreach (var state in frontier)
                foreach (var drill in Drills)
                {
                    token.ThrowIfCancellationRequested();
                    if (drill == Drill.General && state.Team.All(r => r.Level == 60)) continue;
                    if (!TryApplyTraining(state.Bonuses, input.TrainingCap, drill, input.Policy, out var bonuses)) continue;
                    var trained = state.Team.Select(r => ApplyXp(r, drill == Drill.General ? 3000 : 2000)).ToArray();
                    next.Add(new(trained, bonuses, state.Path.Append(drill).ToArray()));
                }
                frontier = next;
            }
            if ((full ?? partial) is { } result) plans.Add(result);
        }
        return new(checkedTeams, input.Policy, input.MaxTrainings, plans
            .OrderByDescending(p => p.RequirementsMet).ThenBy(p => p.Trainings.Length).ThenBy(p => p.Shortfall.Sum)
            .ThenBy(p => p.Team.Sum(r => r.Level)).ThenByDescending(GeneralCount).ThenByDescending(p => p.ChemistryPriority)
            .ThenByDescending(p => p.Team.Count(r => r.ChemistryActive)).ToArray());
    }
}
