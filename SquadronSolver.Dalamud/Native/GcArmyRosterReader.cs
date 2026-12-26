using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using SquadronSolver.Dalamud.Models;

namespace SquadronSolver.Dalamud.Native;

/// <summary>
/// Reads the player's live Grand Company squadron (<c>GcArmyManager</c>)
/// into managed snapshots. Every read method must be called on the
/// framework thread.
/// </summary>
public sealed unsafe class GcArmyRosterReader : IBarracksRosterReader
{
    private readonly IClientState clientState;
    private readonly IDataManager dataManager;
    private readonly IFramework framework;

    /// <summary>
    /// Confirmed live (2026-12-24, this plan's Task 1 recon): all three
    /// Grand Company barracks territories (Twin Adder Barracks 534, Flame
    /// Barracks 535, Maelstrom Barracks 536) share TerritoryIntendedUse 30.
    /// </summary>
    private const ushort GrandCompanyBarracksIntendedUse = 30;

    public GcArmyRosterReader(IClientState clientState, IDataManager dataManager, IFramework framework)
    {
        this.clientState = clientState;
        this.dataManager = dataManager;
        this.framework = framework;
    }

    private void AssertFrameworkThread()
    {
        if (!framework.IsInFrameworkUpdateThread)
            throw new InvalidOperationException(
                $"{nameof(GcArmyRosterReader)} native reads must run on the framework thread.");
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

    /// <summary>
    /// Must be called on the framework thread. Re-checks context first and
    /// never dereferences <c>Data</c> unless it's <see cref="BarracksContext.Available"/>.
    /// Copies every field into a managed <see cref="ImportedRecruit"/>
    /// immediately — no <c>GcArmyMember*</c>/<c>GcArmyData*</c> pointer is
    /// retained past this call.
    /// </summary>
    public (BarracksContext Context, IReadOnlyList<ImportedRecruit> Members) ReadRoster()
    {
        AssertFrameworkThread();

        var context = CheckContext();
        if (context != BarracksContext.Available)
            return (context, Array.Empty<ImportedRecruit>());

        var manager = GcArmyManager.Instance();
        var data = manager->Data;
        var members = new List<ImportedRecruit>(data->MemberCount);

        for (uint i = 0; i < data->MemberCount; i++)
        {
            var member = manager->GetMember(i);
            if (member is null)
                continue;

            members.Add(new ImportedRecruit(
                SlotIndex: (int)i,
                ENpcResidentId: member->ENpcResidentId,
                RawRace: member->Race,
                RawClassJob: member->ClassJob,
                Sex: member->Sex,
                Level: member->Level,
                Experience: member->Experience,
                BonusPhysical: data->BonusPhysical,
                BonusMental: data->BonusMental,
                BonusTactical: data->BonusTactical,
                OnSquadronMission: member->Flags.HasFlag(GcArmyMemberFlag.OnSquadronMission),
                InTraining: member->Flags.HasFlag(GcArmyMemberFlag.InTraining),
                ActiveTrait: member->ActiveTrait,
                ActiveTraitCond: member->ActiveTraitCond,
                InactiveTrait: member->InactiveTrait,
                InactiveTraitCond: member->InactiveTraitCond));
        }

        return (context, members);
    }

    public (BarracksContext Context, TrainingState? Training) ReadTraining()
    {
        AssertFrameworkThread();

        var context = CheckContext();
        if (context != BarracksContext.Available)
            return (context, null);

        var data = GcArmyManager.Instance()->Data;

        // Zero members means the game hasn't filled the struct yet, so the
        // zero bonuses in it would be meaningless.
        if (data->MemberCount == 0)
            return (BarracksContext.DataUnavailable, null);

        // GcArmyProgress (one row per squadron rank) Unknown1 is the combined
        // training cap: 120, 200, 280 or 400.
        var cap = dataManager.GetExcelSheet<GcArmyProgress>()?.GetRowOrDefault(data->Progress)?.Unknown1;

        return (context, new TrainingState(
            data->BonusPhysical,
            data->BonusMental,
            data->BonusTactical,
            cap is > 0 ? cap.Value : null,
            data->Progress));
    }
}
