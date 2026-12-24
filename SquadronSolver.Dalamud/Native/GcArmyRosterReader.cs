using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace SquadronSolver.Dalamud.Native;

/// <summary>
/// Reads the player's live Grand Company squadron (<c>GcArmyManager</c>)
/// into managed snapshots. Context validation only in this task; the real
/// member read is added in Task 2.
/// </summary>
public sealed unsafe class GcArmyRosterReader : IBarracksRosterReader
{
    private readonly IClientState clientState;
    private readonly IDataManager dataManager;

    /// <summary>
    /// Confirmed live (2026-12-24, this plan's Task 1 recon): all three
    /// Grand Company barracks territories (Twin Adder Barracks 534, Flame
    /// Barracks 535, Maelstrom Barracks 536) share TerritoryIntendedUse 30.
    /// </summary>
    private const ushort GrandCompanyBarracksIntendedUse = 30;

    public GcArmyRosterReader(IClientState clientState, IDataManager dataManager)
    {
        this.clientState = clientState;
        this.dataManager = dataManager;
    }

    public BarracksContext CheckContext()
    {
        if (!clientState.IsLoggedIn)
            return BarracksContext.NoCharacterLoggedIn;

        var territoryRow = dataManager.GetExcelSheet<TerritoryType>()?.GetRowOrDefault(clientState.TerritoryType);
        if (territoryRow is null || territoryRow.Value.TerritoryIntendedUse.RowId != GrandCompanyBarracksIntendedUse)
            return BarracksContext.NotInBarracks;

        var manager = GcArmyManager.Instance();
        if (manager is null)
            return BarracksContext.ManagerUnavailable;

        if (manager->Data is null)
            return BarracksContext.DataUnavailable;

        return BarracksContext.Available;
    }
}
