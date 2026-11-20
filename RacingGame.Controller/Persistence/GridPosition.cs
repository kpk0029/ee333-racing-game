namespace RacingGame.Controller.Persistence;

/// <summary>A cell of the track grid. Column 0 is the left edge and row 0 is the top edge.</summary>
public readonly record struct GridPosition(int Col, int Row)
{
    /// <inheritdoc />
    public override string ToString() => $"(col {Col}, row {Row})";
}
