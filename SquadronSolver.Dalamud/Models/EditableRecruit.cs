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
