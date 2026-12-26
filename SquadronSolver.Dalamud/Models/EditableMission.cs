using System.Collections.Generic;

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

    /// <summary>Lower-case class/race names, picked from a dropdown.</summary>
    public readonly List<string> Affinity = new();

    public SquadronSolver.Mission ToMission()
    {
        return new SquadronSolver.Mission(
            Level,
            new SquadronSolver.Stats(PhysicalRequirement, MentalRequirement, TacticalRequirement),
            Affinity.Count > 0 ? Affinity.ToArray() : null);
    }

    public static EditableMission FromMission(SquadronSolver.Mission mission)
    {
        var editable = new EditableMission
        {
            Level = mission.Level,
            PhysicalRequirement = mission.Requirements.Physical,
            MentalRequirement = mission.Requirements.Mental,
            TacticalRequirement = mission.Requirements.Tactical,
        };
        editable.Affinity.AddRange(mission.Affinity ?? []);
        return editable;
    }
}
