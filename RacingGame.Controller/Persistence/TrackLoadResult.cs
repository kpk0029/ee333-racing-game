using RacingGame.Controller.Tracks;

namespace RacingGame.Controller.Persistence;

/// <summary>A track that passed validation, plus anything worth telling the player that did not stop it loading.</summary>
/// <param name="Track">The validated track.</param>
/// <param name="Warnings">Zero or more sentences, such as a background image that was not found.</param>
public sealed record TrackLoadResult(TrackDefinition Track, IReadOnlyList<string> Warnings);
