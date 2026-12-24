using System;
using System.Collections.Generic;
using System.Linq;
using SquadronSolver.Dalamud.Native;

namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// Result of one "Import roster" action: the context that produced it, the
/// mapped recruits (possibly empty), and any human-readable warnings that
/// must be shown rather than silently swallowed.
/// </summary>
public sealed record RosterImportResult(
    BarracksContext Context,
    IReadOnlyList<EditableRecruit> Recruits,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Maps live <see cref="ImportedRecruit"/> snapshots to the manual-entry
/// form's <see cref="EditableRecruit"/> model. Never guesses a class/race
/// when unmapped, never silently drops the inactive-chemistry fields, and
/// never maps Active chemistry into a full <see cref="SquadronSolver.Chemistry"/>
/// record in v1 (that mapping — GcArmyExpeditionTrait/Cond row IDs to
/// Core's trigger/effect vocabulary — is explicitly out of this task's
/// scope; only the raw Active row IDs are available on ImportedRecruit for
/// a future phase to use).
/// </summary>
public static class RosterImporter
{
    public static EditableRecruit Map(ImportedRecruit member, ClassJobRaceResolver resolver)
    {
        var cls = resolver.ResolveClass(member.RawClassJob);
        var race = resolver.ResolveRace(member.RawRace, member.Sex);

        return new EditableRecruit
        {
            Id = member.SlotIndex.ToString(),
            Class = cls ?? "",
            Race = race ?? "",
            Level = member.Level,
            Xp = (int)member.Experience,
            Used = !(member.OnSquadronMission || member.InTraining),
            IsLiveImport = true,
            UnmappedClassRaw = cls is null ? member.RawClassJob : null,
            UnmappedRaceRaw = race is null ? member.RawRace : null,
            InactiveTraitRaw = member.InactiveTrait,
            InactiveTraitCondRaw = member.InactiveTraitCond,
            ActiveTraitRaw = member.ActiveTrait,
            ActiveTraitCondRaw = member.ActiveTraitCond,
        };
    }

    public static RosterImportResult Import(IBarracksRosterReader reader, ClassJobRaceResolver resolver)
    {
        var (context, members) = reader.ReadRoster();
        var warnings = new List<string>();

        if (context != BarracksContext.Available)
        {
            warnings.Add(DescribeContext(context));
            return new RosterImportResult(context, Array.Empty<EditableRecruit>(), warnings);
        }

        var recruits = members.Select(m => Map(m, resolver)).ToList();

        if (recruits.Count == 0)
        {
            // More specific than the generic <4-eligible warning below —
            // avoid showing both for the same root cause.
            warnings.Add("No squadron data loaded yet — open the Squadron menu once, then try Import again.");
            return new RosterImportResult(context, recruits, warnings);
        }

        foreach (var r in recruits)
        {
            if (r.UnmappedClassRaw is not null || r.UnmappedRaceRaw is not null)
                warnings.Add($"Recruit slot {r.Id}: couldn't resolve " +
                    (r.UnmappedClassRaw is not null ? $"class (raw {r.UnmappedClassRaw}) " : "") +
                    (r.UnmappedRaceRaw is not null ? $"race (raw {r.UnmappedRaceRaw})" : ""));
        }

        if (recruits.Count(r => r.Used) < 4)
            warnings.Add($"Only {recruits.Count(r => r.Used)} recruit(s) available (not on a mission or in training) — at least 4 are needed to solve.");

        return new RosterImportResult(context, recruits, warnings);
    }

    private static string DescribeContext(BarracksContext context) => context switch
    {
        BarracksContext.NoCharacterLoggedIn => "No character is logged in.",
        BarracksContext.NotInBarracks => "Not currently in a Grand Company barracks.",
        BarracksContext.ManagerUnavailable => "Squadron data isn't available right now.",
        BarracksContext.DataUnavailable => "Squadron data isn't loaded yet — open the Squadron menu once, then try Import again.",
        _ => "Import unavailable.",
    };
}
