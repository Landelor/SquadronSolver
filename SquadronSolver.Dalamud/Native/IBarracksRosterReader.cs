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
    /// (added in a later task) and before dereferencing any native pointer.
    /// </summary>
    BarracksContext CheckContext();
}
