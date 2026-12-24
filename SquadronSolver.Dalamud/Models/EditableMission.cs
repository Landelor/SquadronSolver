using System.Linq;

namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// Mutable, ImGui-bindable editor state for the mission's level/requirements/
/// affinity. Converts to the immutable <see cref="SquadronSolver.Mission"/>
/// record the solver core consumes.
/// </summary>
public sealed class EditableMission
{
    public int Level = 1;
    public int PhysicalRequirement;
    public int MentalRequirement;
    public int TacticalRequirement;

    /// <summary>Comma-separated class/race names, edited as free text.</summary>
    public string AffinityText = "";

    public SquadronSolver.Mission ToMission()
    {
        var affinity = AffinityText
            .Split(',')
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToArray();

        return new SquadronSolver.Mission(
            Level,
            new SquadronSolver.Stats(PhysicalRequirement, MentalRequirement, TacticalRequirement),
            affinity.Length > 0 ? affinity : null);
    }

    public static EditableMission FromMission(SquadronSolver.Mission mission) => new()
    {
        Level = mission.Level,
        PhysicalRequirement = mission.Requirements.Physical,
        MentalRequirement = mission.Requirements.Mental,
        TacticalRequirement = mission.Requirements.Tactical,
        AffinityText = mission.Affinity is { Length: > 0 } affinity ? string.Join(", ", affinity) : "",
    };
}
