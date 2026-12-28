using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using SquadronSolver.Dalamud.Native;
using SquadronSolver.Dalamud.Windows;
using Adt = SquadronSolver.Dalamud.Windows.Adt;

namespace SquadronSolver.Dalamud;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;

    private const string CommandName = "/squad";

    /// <summary>The game's "Squadron Missions" window.</summary>
    private const string MissionsAddonName = "GcArmyExpedition";

    public Configuration Configuration { get; init; }

    public readonly WindowSystem WindowSystem = new("SquadronSolver");
    private MainWindow MainWindow { get; init; }
    internal GcArmyRosterReader RosterReader { get; init; }
    internal ClassJobRaceResolver ClassJobRaceResolver { get; init; }
    internal ImportStatusTracker ImportStatusTracker { get; init; }
    internal MissionReader MissionReader { get; init; }

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Adt.AdtFonts.Initialize(PluginInterface.UiBuilder);

        RosterReader = new GcArmyRosterReader(ClientState, DataManager, Framework);
        ClassJobRaceResolver = new ClassJobRaceResolver(DataManager);
        ImportStatusTracker = new ImportStatusTracker(ClientState);
        MissionReader = new MissionReader(DataManager, Framework);

        MainWindow = new MainWindow(this);
        WindowSystem.AddWindow(MainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open or close the SquadronSolver window."
        });

        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, MissionsAddonName, OnMissionsOpened);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, MissionsAddonName, OnMissionsClosed);
    }

    public void Dispose()
    {
        AddonLifecycle.UnregisterListener(OnMissionsOpened, OnMissionsClosed);

        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        WindowSystem.RemoveAllWindows();
        MainWindow.Dispose();
        ImportStatusTracker.Dispose();

        CommandManager.RemoveHandler(CommandName);

        Adt.AdtFonts.Dispose();
    }

    private void OnMissionsOpened(AddonEvent type, AddonArgs args) => MainWindow.IsOpen = true;

    private void OnMissionsClosed(AddonEvent type, AddonArgs args) => MainWindow.IsOpen = false;

    private void OnCommand(string command, string args) => MainWindow.Toggle();

    public void ToggleMainUi() => MainWindow.Toggle();
}
