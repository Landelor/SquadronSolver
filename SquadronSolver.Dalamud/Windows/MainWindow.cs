using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SquadronSolver.Dalamud.Models;
using Adt = SquadronSolver.Dalamud.Windows.Adt;

namespace SquadronSolver.Dalamud.Windows;

public sealed class MainWindow : Window
{
    private readonly Plugin plugin;
    private System.IDisposable? chrome;
    private Vector2? manualSize;
    private static readonly Vector2 MinSize = new(600, 400);
    private static readonly Vector2 MaxSize = new(float.MaxValue, float.MaxValue);

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private readonly List<EditableRecruit> recruits = new()
    {
        new EditableRecruit(), new EditableRecruit(), new EditableRecruit(), new EditableRecruit(),
    };
    private readonly EditableMission mission = new();
    private int bonusPhysical;
    private int bonusMental;
    private int bonusTactical;
    private int trainingCap = 200;
    private int maxTrainings = 3;
    private SquadronSolver.TrainingPolicy policy = SquadronSolver.TrainingPolicy.BoundedGrowth;
    private bool includePartial;

    private string? validationError;
    private List<string> rosterWarnings = new();
    private string? missionReadStatus;
    private string? bonusStatus;
    private bool rosterTab;
    private readonly SolveCoordinator solveCoordinator = new();
    private SquadronSolver.SolveOutput? latestOutput;
    private bool hasSolved;

    public MainWindow(Plugin plugin) : base(
        "SquadronSolver##MainWindow",
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;
        var config = plugin.Configuration;
        if (config.WindowLocked && config.WindowLockedWidth > 0 && config.WindowLockedHeight > 0)
            manualSize = new Vector2(config.WindowLockedWidth, config.WindowLockedHeight);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = MinSize,
            MaximumSize = MaxSize,
        };
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    public override void PreDraw()
    {
        base.PreDraw();
        Flags |= ImGuiWindowFlags.NoResize;
        // Recomputed each frame: without a title bar the body drags the window unless NoMove is set.
        Flags = plugin.Configuration.WindowLocked
            ? Flags | ImGuiWindowFlags.NoMove
            : Flags & ~ImGuiWindowFlags.NoMove;
        if (manualSize is { } wanted)
        {
            Size = wanted;
            SizeCondition = ImGuiCond.Always;
        }

        chrome = Adt.AdtStyling.PushChrome(Vector2.Zero);
    }

    public override void PostDraw()
    {
        chrome?.Dispose();
        chrome = null;
        base.PostDraw();
    }

    public override void Draw()
    {
        DrawHeaderBar();

        var scale = ImGuiHelpers.GlobalScale;
        var bodyInset = 28f * scale;
        var bodySize = ImGui.GetContentRegionAvail() - new Vector2(bodyInset, bodyInset);
        using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(16f, 12f) * scale))
        using (var body = global::Dalamud.Interface.Utility.Raii.ImRaii.Child("##body", bodySize, false, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (body) DrawBodyContent();
        }

        if (!plugin.Configuration.WindowLocked)
            DrawResizeGrip();
    }

    private void DrawHeaderBar()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var avail = ImGui.GetContentRegionAvail();
        var origin = ImGui.GetCursorScreenPos();
        var height = 40f * scale;
        var end = origin + new Vector2(avail.X, height);
        var dl = ImGui.GetWindowDrawList();
        Adt.AdtPaint.Fill(dl, origin, end, Adt.AdtStyling.Surface1, Adt.AdtStyling.WindowRounding * scale, ImDrawFlags.RoundCornersTop);
        using (Adt.AdtFonts.PushHeadline())
            Adt.AdtTextDraw.At("SquadronSolver", origin + new Vector2(16f * scale, 10f * scale), Adt.AdtStyling.TextStrong);
        DrawHeaderButtons(origin, avail.X, height, scale);
        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(new Vector2(avail.X, height));
    }

    private void DrawHeaderButtons(Vector2 origin, float width, float height, float scale)
    {
        var size = 22f * scale;
        var y = origin.Y + (height - size) * 0.5f;
        var closeX = origin.X + width - 10f * scale - size;

        ImGui.SetCursorScreenPos(new Vector2(closeX, y));
        if (Adt.AdtIconButton.Draw(FontAwesomeIcon.Times, "##close", size, tooltip: "Close"))
            IsOpen = false;

        var config = plugin.Configuration;
        ImGui.SetCursorScreenPos(new Vector2(closeX - 4f * scale - size, y));
        if (!Adt.AdtIconButton.Draw(config.WindowLocked ? FontAwesomeIcon.Lock : FontAwesomeIcon.LockOpen, "##lock", size,
                tooltip: config.WindowLocked ? "Unlock moving and resizing" : "Lock moving and resizing",
                active: config.WindowLocked))
            return;

        config.WindowLocked = !config.WindowLocked;
        if (config.WindowLocked)
        {
            var current = ImGui.GetWindowSize() / scale;
            manualSize = current;
            config.WindowLockedWidth = current.X;
            config.WindowLockedHeight = current.Y;
        }

        Plugin.PluginInterface.SavePluginConfig(config);
    }

    private void DrawBodyContent()
    {
        PollSolve();

        DrawTabs();
        Adt.AdtPaint.Divider();
        if (rosterTab)
        {
            DrawRosterEditor();
            Adt.AdtPaint.Divider();
            DrawSquadronAttributes();
        }
        else
        {
            DrawPresetButtons();
            Adt.AdtPaint.Divider();
            DrawMissionAndTrainingEditor();
            Adt.AdtPaint.Divider();
            DrawSolveControls();
        }

        if (validationError is { } error)
        {
            Adt.AdtPaint.Divider();
            using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.AccentRose))
                ImGui.TextWrapped($"Error: {error}");
        }
    }

    private void DrawTabs()
    {
        if (DrawTab("##tab_mission", "Mission", !rosterTab))
            rosterTab = false;
        ImGui.SameLine();
        if (DrawTab("##tab_roster", "Roster", rosterTab))
            rosterTab = true;
    }

    private static bool DrawTab(string id, string label, bool active) =>
        Adt.AdtPillButton.Draw(id, label, Adt.AdtStyling.AccentTeal,
            active ? Adt.AdtPillButton.Emphasis.Filled : Adt.AdtPillButton.Emphasis.Ghost);

    private void PollSolve()
    {
        if (!solveCoordinator.Poll(out var output, out var error))
            return;

        hasSolved = true;
        if (error is not null)
        {
            latestOutput = null;
            validationError = error.Message;
        }
        else
        {
            latestOutput = output;
            validationError = null;
        }
    }

    private void DrawSolveControls()
    {
        var running = solveCoordinator.IsRunning;
        using (global::Dalamud.Interface.Utility.Raii.ImRaii.Disabled(running))
        {
            if (Adt.AdtPillButton.Draw("##solve", "Solve", Adt.AdtStyling.AccentMint, Adt.AdtPillButton.Emphasis.Filled))
                StartSolve();
        }
        ImGui.SameLine();
        using (global::Dalamud.Interface.Utility.Raii.ImRaii.Disabled(!running))
        {
            if (Adt.AdtPillButton.Draw("##cancel", "Cancel", Adt.AdtStyling.AccentRose))
                solveCoordinator.Cancel();
        }

        if (running)
        {
            ImGui.SameLine();
            ImGui.TextUnformatted("Solving…");
        }

        DrawResults();
    }

    private void StartSolve()
    {
        try
        {
            var input = BuildSolveInput();
            hasSolved = false;
            latestOutput = null;
            validationError = null;
            solveCoordinator.StartSolve(input);
        }
        catch (ArgumentException e)
        {
            validationError = e.Message;
        }
    }

    private void DrawResults()
    {
        if (!hasSolved)
            return;

        Adt.AdtPaint.Divider();
        Adt.AdtStyling.SectionLabel("RESULTS");

        if (latestOutput is null)
        {
            // validationError carries the message in this case (see PollSolve).
            return;
        }

        if (latestOutput.Plans.Count == 0)
        {
            using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.TextDim))
                ImGui.TextWrapped("No matching plan found at this depth/policy — not evidence the mission is impossible.");
            return;
        }

        var plan = latestOutput.Plans[0];
        var fullMatch = plan.RequirementsMet == 3;
        Adt.AdtChip.Draw(fullMatch ? "Full match (3/3)" : "Partial (2/3) — shortfall shown", fullMatch ? Adt.AdtStyling.AccentMint : Adt.AdtStyling.AccentAmber);

        ImGui.TextUnformatted($"Trainings: {(plan.Trainings.Length > 0 ? string.Join(", ", plan.Trainings) : "(none needed)")}");

        var tileWidth = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X * 2f) / 3f;
        var requirements = mission.ToMission().Requirements;
        Adt.AdtStatTile.Draw("PHYSICAL", $"{plan.Projected.Physical}", $"req {requirements.Physical} / short {plan.Shortfall.Physical}", Adt.AdtStyling.AccentTeal, tileWidth);
        ImGui.SameLine();
        Adt.AdtStatTile.Draw("MENTAL", $"{plan.Projected.Mental}", $"req {requirements.Mental} / short {plan.Shortfall.Mental}", Adt.AdtStyling.AccentViolet, tileWidth);
        ImGui.SameLine();
        Adt.AdtStatTile.Draw("TACTICAL", $"{plan.Projected.Tactical}", $"req {requirements.Tactical} / short {plan.Shortfall.Tactical}", Adt.AdtStyling.AccentAmber, tileWidth);

        foreach (var member in plan.Team)
            ImGui.TextUnformatted($"{member.Name ?? member.Id}: {member.Class} / {member.Race}, Lv{member.Level}{(member.ChemistryActive ? " (chemistry active)" : "")}");
    }

    private void DrawPresetButtons()
    {
        if (Adt.AdtPillButton.Draw("##preset_one_drill", "Load one-drill example", Adt.AdtStyling.AccentTeal))
            LoadPreset("one-drill.json");
        ImGui.SameLine();
        if (Adt.AdtPillButton.Draw("##preset_level_up", "Load level-up example", Adt.AdtStyling.AccentTeal))
            LoadPreset("level-up.json");
    }

    private void DrawRosterEditor()
    {
        Adt.AdtStyling.SectionLabel("ROSTER");

        var (freshnessLabel, freshnessColor) = plugin.ImportStatusTracker.Freshness switch
        {
            ImportFreshness.Live => ("Live — imported from barracks", Adt.AdtStyling.AccentMint),
            ImportFreshness.Stale => ("Stale — left the barracks/logged out since import", Adt.AdtStyling.AccentAmber),
            _ => ("Not yet imported", Adt.AdtStyling.TextDim),
        };
        Adt.AdtChip.Draw(freshnessLabel, freshnessColor);
        ImGui.SameLine();
        if (Adt.AdtPillButton.Draw("##import_roster", "Import roster", Adt.AdtStyling.AccentTeal))
            ImportRoster();

        foreach (var warning in rosterWarnings)
        {
            using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.AccentAmber))
                ImGui.TextWrapped(warning);
        }

        for (var i = 0; i < recruits.Count; i++)
        {
            ImGui.PushID(i);
            var recruit = recruits[i];

            ImGui.SetNextItemWidth(60f * ImGuiHelpers.GlobalScale);
            ImGui.InputText("##id", ref recruit.Id, 32);
            ImGui.SameLine();
            ImGui.SetNextItemWidth(120f * ImGuiHelpers.GlobalScale);
            ImGui.InputText("##class", ref recruit.Class, 32);
            if (recruit.UnmappedClassRaw is { } rawClass)
            {
                ImGui.SameLine();
                using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.AccentAmber))
                    ImGui.TextUnformatted($"unmapped class ({rawClass})");
            }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100f * ImGuiHelpers.GlobalScale);
            ImGui.InputText("##race", ref recruit.Race, 32);
            if (recruit.UnmappedRaceRaw is { } rawRace)
            {
                ImGui.SameLine();
                using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.AccentAmber))
                    ImGui.TextUnformatted($"unmapped race ({rawRace})");
            }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(70f * ImGuiHelpers.GlobalScale);
            ImGui.InputInt("##level", ref recruit.Level);
            ImGui.SameLine();
            ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
            ImGui.InputInt("##xp", ref recruit.Xp);
            ImGui.SameLine();
            var used = recruit.Used;
            if (Adt.AdtToggle.Draw("##used", ref used, Adt.AdtStyling.AccentMint, "Used in this solve"))
                recruit.Used = used;

            // SameLine only when the button is drawn, or the next row gets pulled onto this one.
            if (recruits.Count > 4)
            {
                ImGui.SameLine();
                if (Adt.AdtPillButton.Draw("##remove", "Remove", Adt.AdtStyling.AccentRose))
                {
                    recruits.RemoveAt(i);
                    ImGui.PopID();
                    break;
                }
            }

            if (recruit.InactiveTraitRaw is { } inactiveTrait && recruit.InactiveTraitCondRaw is { } inactiveCond && (inactiveTrait != 0 || inactiveCond != 0))
            {
                using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.TextDim))
                    ImGui.TextUnformatted($"Inactive chemistry: trait {inactiveTrait} / cond {inactiveCond} (unmapped)");
            }

            ImGui.PopID();
        }

        if (recruits.Count < 8 && Adt.AdtPillButton.Draw("##add_recruit", "Add recruit", Adt.AdtStyling.AccentTeal))
            recruits.Add(new EditableRecruit());
    }

    private void ImportRoster()
    {
        try
        {
            var result = RosterImporter.Import(plugin.RosterReader, plugin.ClassJobRaceResolver);
            rosterWarnings = result.Warnings.ToList();

            if (result.Context == Native.BarracksContext.Available && result.Recruits.Count > 0)
            {
                recruits.Clear();
                recruits.AddRange(result.Recruits);
                plugin.ImportStatusTracker.MarkImported();
                validationError = null;
                ImportTrainingBonuses();
            }
        }
        catch (Exception e)
        {
            validationError = $"Import failed: {e.Message}";
        }
    }

    private void ImportTrainingBonuses()
    {
        try
        {
            var (context, training) = plugin.RosterReader.ReadTraining();
            if (training is null)
            {
                bonusStatus = RosterImporter.DescribeContext(context);
                return;
            }

            bonusPhysical = training.Physical;
            bonusMental = training.Mental;
            bonusTactical = training.Tactical;
            // A cap below the current total can't be right, so keep the typed value.
            var total = training.Physical + training.Mental + training.Tactical;
            if (training.Cap is { } cap && cap >= total)
            {
                trainingCap = cap;
                bonusStatus = $"Attributes and training cap imported (rank value {training.Progress}, cap {cap}).";
            }
            else
            {
                bonusStatus = $"Attributes imported. Training cap not determined (rank value {training.Progress}); check it manually.";
            }

            Plugin.Log.Information(
                "Squadron import: progress={Progress} cap={Cap} attributes={Physical}/{Mental}/{Tactical}",
                training.Progress, training.Cap?.ToString() ?? "none", training.Physical, training.Mental, training.Tactical);
        }
        catch (Exception e)
        {
            bonusStatus = $"Import failed: {e.Message}";
        }
    }

    private void DrawAffinityPicker()
    {
        var preview = mission.Affinity.Count > 0 ? string.Join(", ", mission.Affinity.Select(DisplayName)) : "None";
        ImGui.SetNextItemWidth(260f * ImGuiHelpers.GlobalScale);
        using var combo = global::Dalamud.Interface.Utility.Raii.ImRaii.Combo("Affinity", preview, ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;

        if (ImGui.Selectable("None", mission.Affinity.Count == 0))
            mission.Affinity.Clear();

        DrawAffinityOptions("Classes", SquadronSolver.Solver.ClassNames);
        DrawAffinityOptions("Races", SquadronSolver.Solver.RaceNames);
    }

    private void DrawAffinityOptions(string heading, IReadOnlyList<string> options)
    {
        ImGui.Separator();
        ImGui.TextDisabled(heading);
        foreach (var option in options)
        {
            var selected = mission.Affinity.Contains(option);
            // Stays open so a class and a race can both be ticked in one go.
            if (!ImGui.Selectable(DisplayName(option), selected, ImGuiSelectableFlags.DontClosePopups))
                continue;

            if (selected)
                mission.Affinity.Remove(option);
            else
                mission.Affinity.Add(option);
        }
    }

    private static string DisplayName(string name) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);

    private void ReadSelectedMission()
    {
        var (result, imported) = plugin.MissionReader.ReadSelectedMission();
        missionReadStatus = result switch
        {
            SquadronSolver.Dalamud.Native.MissionReadResult.Success =>
                $"{imported!.Name} ({imported.MissionType}, Lv{imported.Level}) — physical/mental/tactical requirements and affinity are not auto-filled; enter them manually.",
            SquadronSolver.Dalamud.Native.MissionReadResult.WindowNotOpen =>
                "Open the Squadron Expedition window and select a mission first.",
            SquadronSolver.Dalamud.Native.MissionReadResult.NoSelection =>
                "No mission is selected.",
            SquadronSolver.Dalamud.Native.MissionReadResult.Unresolvable =>
                "Couldn't resolve the selected mission.",
            _ => "Import unavailable.",
        };

        if (result == SquadronSolver.Dalamud.Native.MissionReadResult.Success)
            mission.Level = imported!.Level;
    }

    private void DrawMissionAndTrainingEditor()
    {
        Adt.AdtStyling.SectionLabel("MISSION");

        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Mission level", ref mission.Level);

        if (Adt.AdtPillButton.Draw("##read_mission", "Read selected mission", Adt.AdtStyling.AccentTeal))
            ReadSelectedMission();
        if (missionReadStatus is { } status)
        {
            ImGui.SameLine();
            using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.TextDim))
                ImGui.TextWrapped(status);
        }

        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Physical requirement", ref mission.PhysicalRequirement);
        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Mental requirement", ref mission.MentalRequirement);
        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Tactical requirement", ref mission.TacticalRequirement);

        DrawAffinityPicker();

        Adt.AdtPaint.Divider();
        Adt.AdtStyling.SectionLabel("SOLVE OPTIONS");

        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Max trainings (0-3)", ref maxTrainings);
        maxTrainings = Math.Clamp(maxTrainings, 0, 3);
        var includePartialLocal = includePartial;
        if (Adt.AdtToggle.Draw("##include_partial", ref includePartialLocal, Adt.AdtStyling.AccentMint, "Allow a two-stat fallback"))
            includePartial = includePartialLocal;
        ImGui.SameLine();
        ImGui.TextUnformatted("Include partial (2/3) fallback");

        Adt.AdtPaint.Divider();
        Adt.AdtStyling.SectionLabel("TRAINING POLICY");

        if (Adt.AdtPillButton.Draw("##policy_bounded", "Bounded growth", Adt.AdtStyling.AccentTeal,
                policy == SquadronSolver.TrainingPolicy.BoundedGrowth ? Adt.AdtPillButton.Emphasis.Filled : Adt.AdtPillButton.Emphasis.Ghost))
            policy = SquadronSolver.TrainingPolicy.BoundedGrowth;
        ImGui.SameLine();
        if (Adt.AdtPillButton.Draw("##policy_website", "Website worker", Adt.AdtStyling.AccentTeal,
                policy == SquadronSolver.TrainingPolicy.WebsiteWorker ? Adt.AdtPillButton.Emphasis.Filled : Adt.AdtPillButton.Emphasis.Ghost))
            policy = SquadronSolver.TrainingPolicy.WebsiteWorker;
        ImGui.SameLine();
        using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.TextDim))
            ImGui.TextUnformatted("Provisional — not confirmed against the live game");
    }

    private void DrawSquadronAttributes()
    {
        Adt.AdtStyling.SectionLabel("SQUADRON ATTRIBUTES");

        if (Adt.AdtPillButton.Draw("##import_bonuses", "Import from game", Adt.AdtStyling.AccentTeal))
            ImportTrainingBonuses();
        if (bonusStatus is { } trainingStatus)
        {
            ImGui.SameLine();
            using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushColor(ImGuiCol.Text, Adt.AdtStyling.TextDim))
                ImGui.TextWrapped(trainingStatus);
        }

        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Physical bonus", ref bonusPhysical);
        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Mental bonus", ref bonusMental);
        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Tactical bonus", ref bonusTactical);
        ImGui.SetNextItemWidth(80f * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("Training cap", ref trainingCap);
    }

    /// <summary>Builds a <see cref="SquadronSolver.SolveInput"/> from the current form state.
    /// Throws <see cref="ArgumentException"/> on invalid input (caught by the caller).</summary>
    public SquadronSolver.SolveInput BuildSolveInput()
    {
        var recruitArray = new SquadronSolver.Recruit[recruits.Count];
        for (var i = 0; i < recruits.Count; i++)
            recruitArray[i] = recruits[i].ToRecruit();

        return new SquadronSolver.SolveInput(
            mission.ToMission(),
            recruitArray,
            new SquadronSolver.Stats(bonusPhysical, bonusMental, bonusTactical),
            trainingCap,
            maxTrainings,
            policy,
            includePartial);
    }

    public void SetValidationError(string? message) => validationError = message;

    private void LoadPreset(string fileName)
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(typeof(MainWindow).Assembly.Location) ?? ".", "examples", fileName);
            if (!File.Exists(path))
            {
                // Fall back to the Cli project's examples directory for dev-plugin builds
                // that don't copy the fixtures into the Dalamud output directory.
                path = Path.Combine(Path.GetDirectoryName(typeof(MainWindow).Assembly.Location) ?? ".", "..", "..", "..", "SquadronSolver.Cli", "examples", fileName);
            }

            using var stream = File.OpenRead(path);
            var input = JsonSerializer.Deserialize<SquadronSolver.SolveInput>(stream, JsonOptions)
                ?? throw new InvalidOperationException("Empty preset file.");

            recruits.Clear();
            foreach (var recruit in input.Recruits)
                recruits.Add(EditableRecruit.FromRecruit(recruit));

            var loadedMission = EditableMission.FromMission(input.Mission);
            mission.Level = loadedMission.Level;
            mission.PhysicalRequirement = loadedMission.PhysicalRequirement;
            mission.MentalRequirement = loadedMission.MentalRequirement;
            mission.TacticalRequirement = loadedMission.TacticalRequirement;
            mission.Affinity.Clear();
            mission.Affinity.AddRange(loadedMission.Affinity);

            bonusPhysical = input.TrainingBonuses.Physical;
            bonusMental = input.TrainingBonuses.Mental;
            bonusTactical = input.TrainingBonuses.Tactical;
            trainingCap = input.TrainingCap;
            maxTrainings = input.MaxTrainings;
            policy = input.Policy;
            includePartial = input.IncludePartial;
            bonusStatus = null;
            validationError = null;
        }
        catch (Exception e)
        {
            validationError = $"Could not load preset '{fileName}': {e.Message}";
        }
    }

    private void DrawResizeGrip()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var hit = 22f * scale;
        var windowPos = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        var corner = windowPos + windowSize;

        // Corner grip (diagonal resize)
        ImGui.SetCursorScreenPos(corner - new Vector2(hit, hit));
        ImGui.InvisibleButton("##resize_grip", new Vector2(hit, hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNwse);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            var next = current + ImGui.GetIO().MouseDelta / scale;
            manualSize = Vector2.Clamp(next, MinSize, MaxSize);
        }

        // Right edge (width only)
        const float headerHeight = 40f;
        ImGui.SetCursorScreenPos(new Vector2(corner.X - hit, windowPos.Y + headerHeight * scale));
        ImGui.InvisibleButton("##resize_right", new Vector2(hit, windowSize.Y - headerHeight * scale - hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            manualSize = Vector2.Clamp(current with { X = current.X + ImGui.GetIO().MouseDelta.X / scale }, MinSize, MaxSize);
        }

        // Bottom edge (height only)
        ImGui.SetCursorScreenPos(new Vector2(windowPos.X, corner.Y - hit));
        ImGui.InvisibleButton("##resize_bottom", new Vector2(windowSize.X - hit, hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNs);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            manualSize = Vector2.Clamp(current with { Y = current.Y + ImGui.GetIO().MouseDelta.Y / scale }, MinSize, MaxSize);
        }
    }

    public void Dispose()
    {
        solveCoordinator.Dispose();
    }
}
