using System;
using Dalamud.Plugin.Services;

namespace SquadronSolver.Dalamud;

/// <summary>How fresh the current roster import is.</summary>
public enum ImportFreshness
{
    NeverImported,
    Live,
    Stale,
}

/// <summary>
/// Tracks whether the last barracks import is still trustworthy. Never
/// touches the roster/mission form fields itself — only its own
/// <see cref="Freshness"/> state, which the UI reads to decide what to show.
/// </summary>
public sealed class ImportStatusTracker : IDisposable
{
    private readonly IClientState clientState;

    public ImportFreshness Freshness { get; private set; } = ImportFreshness.NeverImported;

    public ImportStatusTracker(IClientState clientState)
    {
        this.clientState = clientState;
        clientState.TerritoryChanged += OnTerritoryChanged;
        clientState.Logout += OnLogout;
    }

    public void MarkImported() => Freshness = ImportFreshness.Live;

    private void OnTerritoryChanged(uint territoryType)
    {
        if (Freshness == ImportFreshness.Live)
            Freshness = ImportFreshness.Stale;
    }

    private void OnLogout(int type, int code)
    {
        if (Freshness == ImportFreshness.Live)
            Freshness = ImportFreshness.Stale;
    }

    public void Dispose()
    {
        clientState.TerritoryChanged -= OnTerritoryChanged;
        clientState.Logout -= OnLogout;
    }
}
