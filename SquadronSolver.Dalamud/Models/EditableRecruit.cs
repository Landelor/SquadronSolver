namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// Mutable, ImGui-bindable editor state for one roster slot. Converts to the
/// immutable <see cref="SquadronSolver.Recruit"/> record the solver core consumes.
/// </summary>
public sealed class EditableRecruit
{
    public string Id = "";
    public string? Name;
    public string Class = "";
    public string Race = "";
    public int Level = 1;
    public int Xp;
    public bool Used = true;

    public bool HasChemistry;
    public string ChemistryTrigger = "";
    public string ChemistryEffect = "";
    public int ChemistryBonusPercent;
    public bool ChemistryAppliesToAll;
    public int ChemistryPriority;

    /// <summary>True when this row came from a live barracks import.</summary>
    public bool IsLiveImport;
    /// <summary>Raw ClassJob byte when the live import couldn't resolve a class name.</summary>
    public byte? UnmappedClassRaw;
    /// <summary>Raw Race byte when the live import couldn't resolve a race name.</summary>
    public byte? UnmappedRaceRaw;
    /// <summary>Raw InactiveTrait row ID from a live import (not mapped to Chemistry).</summary>
    public byte? InactiveTraitRaw;
    /// <summary>Raw InactiveTraitCond row ID from a live import (not mapped to Chemistry).</summary>
    public byte? InactiveTraitCondRaw;
    /// <summary>Raw ActiveTrait row ID from a live import (not yet mapped into a Chemistry record — for a future phase).</summary>
    public byte? ActiveTraitRaw;
    /// <summary>Raw ActiveTraitCond row ID from a live import (not yet mapped into a Chemistry record — for a future phase).</summary>
    public byte? ActiveTraitCondRaw;

    public SquadronSolver.Recruit ToRecruit() => new(
        Id,
        Class,
        Race,
        Level,
        Xp,
        Used,
        Name,
        HasChemistry
            ? new SquadronSolver.Chemistry(ChemistryTrigger, ChemistryEffect, ChemistryBonusPercent, ChemistryAppliesToAll, ChemistryPriority)
            : null);

    public static EditableRecruit FromRecruit(SquadronSolver.Recruit recruit) => new()
    {
        Id = recruit.Id,
        Name = recruit.Name,
        Class = recruit.Class,
        Race = recruit.Race,
        Level = recruit.Level,
        Xp = recruit.Xp,
        Used = recruit.Used,
        HasChemistry = recruit.Chemistry is not null,
        ChemistryTrigger = recruit.Chemistry?.Trigger ?? "",
        ChemistryEffect = recruit.Chemistry?.Effect ?? "",
        ChemistryBonusPercent = recruit.Chemistry?.BonusPercent ?? 0,
        ChemistryAppliesToAll = recruit.Chemistry?.AppliesToAll ?? false,
        ChemistryPriority = recruit.Chemistry?.Priority ?? 0,
    };
}
