using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace SquadronSolver.Dalamud.Native;

/// <summary>
/// Resolves raw byte IDs from <see cref="Models.ImportedRecruit"/> to
/// Core's canonical, lowercased class/race strings via live Lumina sheet
/// reads — never a hardcoded table, so this self-corrects across patches.
/// Confirmed live (2026-12-24, this plan's Task 2 verification):
/// <c>GcArmyMember.ClassJob</c> is the real <c>ClassJob</c> sheet's row ID
/// directly (observed value 29 resolved to the real Rogue row), and
/// <c>GcArmyMember.Race</c> is the real <c>Race</c> sheet's row ID directly.
/// </summary>
public sealed class ClassJobRaceResolver
{
    private readonly IDataManager dataManager;

    public ClassJobRaceResolver(IDataManager dataManager)
    {
        this.dataManager = dataManager;
    }

    /// <summary>Returns the canonical class name, or null if unmapped.</summary>
    public string? ResolveClass(byte rawClassJob)
    {
        var sheet = dataManager.GetExcelSheet<ClassJob>();
        var row = sheet?.GetRowOrDefault(rawClassJob);
        if (row is null)
            return null;

        var name = row.Value.Name.ExtractText();
        return string.IsNullOrWhiteSpace(name) ? null : name.Trim().ToLowerInvariant();
    }

    /// <summary>Returns the canonical race name, or null if unmapped.</summary>
    public string? ResolveRace(byte rawRace, byte sex)
    {
        var sheet = dataManager.GetExcelSheet<Race>();
        var row = sheet?.GetRowOrDefault(rawRace);
        if (row is null)
            return null;

        // sex: 0 = male, 1 = female, matching GcArmyMember.Sex's observed
        // values (0 and 1 seen live during Task 2 verification).
        var name = sex == 1 ? row.Value.Feminine.ExtractText() : row.Value.Masculine.ExtractText();
        return string.IsNullOrWhiteSpace(name) ? null : name.Trim().ToLowerInvariant();
    }
}
