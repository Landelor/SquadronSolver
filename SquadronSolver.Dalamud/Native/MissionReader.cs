using System;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using SquadronSolver.Dalamud.Models;

namespace SquadronSolver.Dalamud.Native;

/// <summary>Outcome of one "Read selected mission" attempt.</summary>
public enum MissionReadResult
{
    Success,
    WindowNotOpen,
    NoSelection,
    Unresolvable,
}

/// <summary>
/// Reads the mission currently selected in the real Squadron Expedition
/// UI (<c>AgentGcArmyExpedition</c>) on explicit request only — never
/// polled, never a callback. <c>MissionInfo</c> carries no sheet row ID,
/// so the selected mission is resolved by matching its displayed Name
/// against the live <c>GcArmyExpedition</c> sheet rather than assuming
/// index alignment. Only Name/Level/MissionType are imported — confirmed
/// correct against the real UI; Physical/Mental/Tactical requirements are
/// deliberately NOT imported (SelectedTab was live-verified not to
/// reliably index the right ExpeditionParams tier — see this plan's
/// Task 1 recon), and stay manual, same as Affinity.
/// </summary>
public sealed unsafe class MissionReader
{
    private readonly IDataManager dataManager;
    private readonly IFramework framework;

    public MissionReader(IDataManager dataManager, IFramework framework)
    {
        this.dataManager = dataManager;
        this.framework = framework;
    }

    private void AssertFrameworkThread()
    {
        if (!framework.IsInFrameworkUpdateThread)
            throw new InvalidOperationException(
                $"{nameof(MissionReader)} native reads must run on the framework thread.");
    }

    public (MissionReadResult Result, ImportedMission? Mission) ReadSelectedMission()
    {
        AssertFrameworkThread();

        var agent = AgentGcArmyExpedition.Instance();
        if (agent is null || !agent->AgentInterface.IsAgentActive() || agent->ExpeditionData is null)
            return (MissionReadResult.WindowNotOpen, null);

        var data = agent->ExpeditionData;
        var selectedRow = agent->SelectedRow;

        if (selectedRow < 0 || selectedRow >= data->NumEntries || selectedRow >= 50)
            return (MissionReadResult.NoSelection, null);

        var missionInfo = data->MissionInfo[selectedRow];
        var selectedName = missionInfo.Name.ToString();
        if (string.IsNullOrEmpty(selectedName))
            return (MissionReadResult.NoSelection, null);

        var sheet = dataManager.GetExcelSheet<GcArmyExpedition>();
        if (sheet is null)
            return (MissionReadResult.Unresolvable, null);

        GcArmyExpedition? matched = null;
        foreach (var row in sheet)
        {
            if (string.Equals(row.Name.ExtractText(), selectedName, StringComparison.Ordinal))
            {
                matched = row;
                break;
            }
        }

        if (matched is not { } mission)
            return (MissionReadResult.Unresolvable, null);

        var typeName = mission.GcArmyExpeditionType.ValueNullable?.Name.ExtractText() ?? "";

        return (MissionReadResult.Success, new ImportedMission(
            Name: selectedName,
            Level: mission.RequiredLevel,
            MissionType: typeName,
            RewardExperience: (int)mission.RewardExperience));
    }
}
