namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// A plain managed copy of one <c>GcArmyMember</c> slot, taken immediately
/// on the framework thread with no native pointer retained past the read.
/// Raw byte/numeric fields are copied verbatim; resolving them to the
/// solver's canonical strings happens in a later mapping step.
/// </summary>
public sealed record ImportedRecruit(
    int SlotIndex,
    uint ENpcResidentId,
    byte RawRace,
    byte RawClassJob,
    byte Sex,
    byte Level,
    uint Experience,
    ushort BonusPhysical,
    ushort BonusMental,
    ushort BonusTactical,
    bool OnSquadronMission,
    bool InTraining,
    byte ActiveTrait,
    byte ActiveTraitCond,
    byte InactiveTrait,
    byte InactiveTraitCond);
