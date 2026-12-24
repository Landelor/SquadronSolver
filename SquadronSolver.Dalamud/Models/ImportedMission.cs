namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// A plain managed snapshot of the currently-selected squadron expedition's
/// metadata, taken immediately on the framework thread. Confirmed
/// 2026-12-24: Name/Level/MissionType all match the real in-game panel
/// exactly. Physical/Mental/Tactical requirements and Affinity are
/// intentionally absent — no reliable way to resolve either was found
/// (requirements: SelectedTab doesn't provably index the right
/// ExpeditionParams tier; affinity: no mission-to-bonus-row link found in
/// Excel data) — both stay manual, same as every other ambiguous field in
/// this plugin.
/// </summary>
public sealed record ImportedMission(
    string Name,
    int Level,
    string MissionType,
    int RewardExperience);
