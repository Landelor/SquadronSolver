namespace SquadronSolver.Dalamud.Native;

/// <summary>
/// Result of checking whether a live barracks roster read can be trusted.
/// Only <see cref="Available"/> means <c>GcArmyManager.Instance()-&gt;Data</c>
/// is safe to dereference.
/// </summary>
public enum BarracksContext
{
    Available,
    NoCharacterLoggedIn,
    NotInBarracks,
    ManagerUnavailable,
    DataUnavailable,
}
