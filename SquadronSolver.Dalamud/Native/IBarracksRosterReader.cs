using System.Collections.Generic;

namespace SquadronSolver.Dalamud.Native;

/// <summary>
/// Adapter over the game's live Grand Company squadron data. Every
/// implementation must read only in response to an explicit user action,
/// on the framework thread, and must never retain a native pointer past
/// the call that produced the managed snapshot it returns.
/// </summary>
public interface IBarracksRosterReader
{
    /// <summary>
    /// Checks whether a roster read can currently be trusted, without
    /// reading any member data. Call this before <c>ReadRoster()</c>
    /// and before dereferencing any native pointer.
    /// </summary>
    BarracksContext CheckContext();

    /// <summary>
    /// Reads every squadron member into managed snapshots. Returns the
    /// context check result alongside whatever was read; if the context
    /// isn't <see cref="BarracksContext.Available"/>, the member list is
    /// always empty. Must be called on the framework thread.
    /// </summary>
    (BarracksContext Context, IReadOnlyList<Models.ImportedRecruit> Members) ReadRoster();

    /// <summary>
    /// Reads the current training bonuses and cap. The state is null unless the
    /// context is <see cref="BarracksContext.Available"/>. Must be called on the
    /// framework thread.
    /// </summary>
    (BarracksContext Context, Models.TrainingState? Training) ReadTraining();
}
