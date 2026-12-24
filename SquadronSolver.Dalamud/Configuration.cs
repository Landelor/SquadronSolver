using Dalamud.Configuration;
using System;

namespace SquadronSolver.Dalamud;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;
}
