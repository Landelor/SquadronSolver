using Dalamud.Configuration;
using System;

namespace SquadronSolver.Dalamud;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>Whether the main window is locked against moving and resizing.</summary>
    public bool WindowLocked { get; set; }

    /// <summary>Window size captured when it was locked, in unscaled units.</summary>
    public float WindowLockedWidth { get; set; }
    public float WindowLockedHeight { get; set; }
}
