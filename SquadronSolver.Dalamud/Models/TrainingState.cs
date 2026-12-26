namespace SquadronSolver.Dalamud.Models;

/// <summary>
/// The squadron's live training bonuses. <see cref="Cap"/> is null when the
/// squadron rank couldn't be resolved to a cap.
/// </summary>
public sealed record TrainingState(int Physical, int Mental, int Tactical, int? Cap);
