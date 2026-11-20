using System.Collections.ObjectModel;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// What the progress file holds: how far the player has got, and the best time on each level
/// that has been finished. Read-only once made.
/// </summary>
/// <remarks>
/// Stands in for the model's PlayerProgress until the Model project exists.
/// </remarks>
public sealed class SavedProgress
{
    private readonly SortedDictionary<int, double> _bestTimes = new();

    /// <summary>Creates a record of progress.</summary>
    /// <param name="highestUnlockedLevel">The highest level the player has earned, 1 or more.</param>
    /// <param name="bestTimes">Best time in seconds by level number, for the levels that have been finished.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highestUnlockedLevel"/> is below 1.</exception>
    /// <exception cref="ArgumentException">
    /// A best time is zero, negative or not a finite number, or belongs to a level that is not unlocked.
    /// </exception>
    public SavedProgress(int highestUnlockedLevel, IReadOnlyDictionary<int, double> bestTimes)
    {
        ArgumentNullException.ThrowIfNull(bestTimes);
        if (highestUnlockedLevel < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(highestUnlockedLevel), highestUnlockedLevel, "Level 1 is always unlocked, so this must be at least 1.");
        }

        foreach ((int level, double seconds) in bestTimes)
        {
            if (level < 1 || level > highestUnlockedLevel)
            {
                throw new ArgumentException(
                    $"Level {level} has a best time but only levels 1 to {highestUnlockedLevel} are unlocked.",
                    nameof(bestTimes));
            }

            if (!(double.IsFinite(seconds) && seconds > 0))
            {
                throw new ArgumentException(
                    $"The best time for level {level} must be a finite number above 0 (found {seconds}).",
                    nameof(bestTimes));
            }

            _bestTimes.Add(level, seconds);
        }

        HighestUnlockedLevel = highestUnlockedLevel;
        BestTimes = new ReadOnlyDictionary<int, double>(_bestTimes);
    }

    /// <summary>A new player: level 1 unlocked and nothing finished.</summary>
    public static SavedProgress Fresh { get; } = new(1, new Dictionary<int, double>());

    /// <summary>
    /// The highest level the player has earned by finishing the one before it. Levels 1 to this
    /// number are unlocked.
    /// </summary>
    public int HighestUnlockedLevel { get; }

    /// <summary>Best time in seconds by level number, in level order. A level never finished has no entry.</summary>
    public IReadOnlyDictionary<int, double> BestTimes { get; }

    /// <summary>The best time for a level in seconds, or null if it has never been finished.</summary>
    public double? BestTimeFor(int levelNumber) =>
        _bestTimes.TryGetValue(levelNumber, out double seconds) ? seconds : null;

    /// <summary>The text of a progress file holding this progress.</summary>
    public string ToJson() => ProgressFormat.Write(this);
}
