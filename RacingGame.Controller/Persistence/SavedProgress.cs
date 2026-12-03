using System.Collections.ObjectModel;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Saved progress: highest level earned and best times. Immutable.
/// </summary>
/// <remarks>
/// Placeholder for the model's PlayerProgress.
/// </remarks>
public sealed class SavedProgress
{
    private readonly SortedDictionary<int, double> _bestTimes = new SortedDictionary<int, double>();

    /// <param name="highestEarnedLevel">Highest level earned (&gt;= 1).</param>
    /// <param name="bestTimes">Best time in seconds, keyed by level number.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highestEarnedLevel"/> is below 1.</exception>
    /// <exception cref="ArgumentException">
    /// A best time isn't positive/finite, or is for a level past the highest earned.
    /// </exception>
    public SavedProgress(int highestEarnedLevel, IReadOnlyDictionary<int, double> bestTimes)
    {
        ArgumentNullException.ThrowIfNull(bestTimes);
        if (highestEarnedLevel < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(highestEarnedLevel), highestEarnedLevel, "Level 1 is always unlocked, so this must be at least 1.");
        }

        foreach ((int level, double seconds) in bestTimes)
        {
            if (level < 1 || level > highestEarnedLevel)
            {
                throw new ArgumentException(
                    $"Level {level} has a best time but only levels 1 to {highestEarnedLevel} have been earned.",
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

        HighestEarnedLevel = highestEarnedLevel;
        BestTimes = new ReadOnlyDictionary<int, double>(_bestTimes);
    }

    /// <summary>New player: only level 1 unlocked.</summary>
    public static SavedProgress Fresh { get; } = new SavedProgress(1, new Dictionary<int, double>());

    /// <summary>
    /// Highest level earned; levels 1..n are unlocked. Skip-unlocks past broken tracks
    /// aren't saved.
    /// </summary>
    public int HighestEarnedLevel { get; }

    /// <summary>Best times by level number. Unfinished levels have no entry.</summary>
    public IReadOnlyDictionary<int, double> BestTimes { get; }

    /// <summary>Best time for a level, or null.</summary>
    public double? BestTimeFor(int levelNumber)
    {
        if (_bestTimes.TryGetValue(levelNumber, out double seconds))
        {
            return seconds;
        }
        else
        {
            return null;
        }
    }

    /// <summary>Serializes to progress file JSON.</summary>
    public string ToJson()
    {
        return ProgressFormat.Write(this);
    }
}
