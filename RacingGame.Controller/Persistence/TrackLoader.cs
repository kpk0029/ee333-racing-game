using System.Text;
using System.Text.Json;
using RacingGame.Controller.Tracks;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Loads and validates a track file. Throws a <see cref="TrackValidationException"/> for the
/// first problem found (file, field, reason).
/// </summary>
/// <remarks>
/// The checks, in order:
/// <list type="number">
/// <item>File exists, isn't too big, is valid JSON.</item>
/// <item>Required fields present: cell size &gt; 0, laps &gt;= 1, time limit &gt; 0.</item>
/// <item>Grid is rectangular with legal characters only.</item>
/// <item>One straight start/finish line; start cell in bounds and not a wall.</item>
/// <item>Checkpoints numbered 1..n, each a straight line.</item>
/// <item>Finish line and checkpoints reachable from the start.</item>
/// <item>Finish line and checkpoints span the road (can't drive around them).</item>
/// <item>No tunneling: max distance per step &lt; one cell.</item>
/// <item>Missing background image is only a warning.</item>
/// </list>
/// Stateless.
/// </remarks>
public sealed class TrackLoader
{
    /// <summary>Field name used when the problem is the file itself.</summary>
    public const string FileField = FileProblems.FileField;

    /// <summary>Field name used when the JSON is malformed.</summary>
    public const string JsonField = JsonText.JsonField;

    private const string NameField = "name";
    private const string CellSizeField = "cellSize";
    private const string LapsField = "laps";
    private const string TimeLimitField = "timeLimitSeconds";
    private const string CrashPolicyField = "crashPolicy";
    private const string BackgroundField = "background";
    private const string StartField = "start";
    private const string StartColField = "col";
    private const string StartRowField = "row";
    private const string StartHeadingField = "headingDegrees";
    private const string GridField = "grid";

    private static readonly string[] RootFields =
    {
        NameField, CellSizeField, LapsField, TimeLimitField, CrashPolicyField, BackgroundField, StartField, GridField,
    };

    private static readonly string[] StartFields = { StartColField, StartRowField, StartHeadingField };

    // Invalid on any OS, so paths behave the same on Mac and Windows.
    private const string ForbiddenPathCharacters = "<>:\"|?*";

    // Hand-written files, so allow comments and trailing commas.
    private static readonly JsonDocumentOptions JsonOptions = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly TrackLoaderOptions _options;

    /// <summary>Creates a loader.</summary>
    /// <param name="options">Top speed, step length, max file size. Null for defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option isn't positive and finite.</exception>
    public TrackLoader(TrackLoaderOptions? options = null)
    {
        if (options is null)
        {
            _options = new TrackLoaderOptions();
        }
        else
        {
            _options = options;
        }

        if (!(double.IsFinite(_options.MaxCarSpeed) && _options.MaxCarSpeed > 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), _options.MaxCarSpeed, "MaxCarSpeed must be a finite number above 0.");
        }

        if (!(double.IsFinite(_options.StepSeconds) && _options.StepSeconds > 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), _options.StepSeconds, "StepSeconds must be a finite number above 0.");
        }

        if (_options.MaxFileBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), _options.MaxFileBytes, "MaxFileBytes must be above 0.");
        }
    }

    /// <summary>Reads and validates a track file.</summary>
    /// <param name="path">Track file. Background image is resolved relative to it.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is null or blank.</exception>
    /// <exception cref="TrackValidationException">The file is missing, unreadable or fails a rule.</exception>
    public TrackLoadResult Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fileName = Path.GetFileName(path);
        if (fileName.Length == 0)
        {
            fileName = path;
        }

        string json;
        string? folder;
        try
        {
            if (!File.Exists(path))
            {
                throw new TrackValidationException(fileName, FileField, "The file was not found.");
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > _options.MaxFileBytes)
            {
                throw new TrackValidationException(
                    fileName,
                    FileField,
                    $"The file is {stream.Length} bytes; a track file can be at most {_options.MaxFileBytes} bytes.");
            }

            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            json = reader.ReadToEnd();
            folder = Path.GetDirectoryName(Path.GetFullPath(path));
        }
        catch (Exception ex) when (FileProblems.IsFileProblem(ex))
        {
            throw new TrackValidationException(
                fileName, FileField, "The file could not be read. " + FileProblems.Describe(ex, FullPathOf(path)), ex);
        }

        return Parse(json, fileName, folder);
    }

    /// <summary>Validates track JSON that is already in memory.</summary>
    /// <param name="json">Track file contents.</param>
    /// <param name="fileName">Name used in error messages.</param>
    /// <param name="baseDirectory">Folder for the background image, or null to skip that check.</param>
    /// <exception cref="TrackValidationException">The text fails a rule.</exception>
    public TrackLoadResult Parse(string json, string fileName, string? baseDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new TrackValidationException(fileName, JsonField, "The file is not valid JSON. " + ex.Message, ex);
        }

        using (document)
        {
            try
            {
                return Build(document.RootElement, fileName, baseDirectory);
            }
            catch (InvalidOperationException ex)
            {
                // Valid JSON but a value couldn't be read.
                throw new TrackValidationException(fileName, JsonField, JsonText.UnreadableText(ex), ex);
            }
        }
    }

    private TrackLoadResult Build(JsonElement root, string fileName, string? baseDirectory)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new TrackValidationException(
                fileName, JsonField, $"The top level must be a JSON object, but it is {JsonText.Describe(root)}.");
        }

        var warnings = new List<string>();
        Dictionary<string, JsonElement> fields = TrackFields.ReadFields(root, fileName, prefix: string.Empty, RootFields, warnings);

        // Check 2: required fields (check 1 is in Load/Parse).
        string name = TrackFields.RequireText(fields, fileName, NameField);
        double cellSize = TrackFields.RequirePositive(fields, fileName, CellSizeField, CellSizeField);
        int laps = TrackFields.RequireWhole(fields, fileName, LapsField, LapsField, minimum: 1);
        double timeLimitSeconds = TrackFields.RequirePositive(fields, fileName, TimeLimitField, TimeLimitField);
        CrashRule crashRule = RequireCrashRule(fields, fileName);
        string? background = OptionalBackground(fields, fileName);

        JsonElement start = TrackFields.Require(fields, fileName, StartField, StartField);
        if (start.ValueKind != JsonValueKind.Object)
        {
            throw new TrackValidationException(
                fileName, StartField, $"Must be an object with col, row and headingDegrees, but it is {JsonText.Describe(start)}.");
        }

        Dictionary<string, JsonElement> startFields = TrackFields.ReadFields(start, fileName, StartField + ".", StartFields, warnings);
        int startCol = TrackFields.RequireWhole(startFields, fileName, StartColField, StartField + "." + StartColField, minimum: 0);
        int startRow = TrackFields.RequireWhole(startFields, fileName, StartRowField, StartField + "." + StartRowField, minimum: 0);
        double startHeading = TrackFields.RequireNumber(
            startFields, fileName, StartHeadingField, StartField + "." + StartHeadingField);

        string[] grid = RequireGrid(fields, fileName);

        CheckGridShape(grid, fileName);
        var startCell = new GridPosition(startCol, startRow);
        List<GridPosition> startLine = FindStartLine(grid, fileName);
        CheckStartCell(grid, startCell, fileName);
        IReadOnlyList<GridPosition>[] checkpoints = FindCheckpoints(grid, fileName);
        CheckReachable(grid, startCell, startLine, checkpoints, fileName);
        CheckLinesCrossTheRoad(grid, startLine, checkpoints, fileName);
        CheckNoTunneling(cellSize, fileName);

        // Missing image is just a warning; the view falls back to drawing the grid.
        if (background is not null && baseDirectory is not null
            && !File.Exists(Path.Combine(baseDirectory, ToPlatformPath(background))))
        {
            warnings.Add($"Background image \"{background}\" was not found. The track will be drawn from its grid.");
            background = null;
        }

        var track = new TrackDefinition(
            name,
            cellSize,
            laps,
            timeLimitSeconds,
            crashRule,
            background,
            startCell,
            startHeading,
            grid,
            startLine.AsReadOnly(),
            checkpoints);
        return new TrackLoadResult(track, warnings.AsReadOnly());
    }

    /// <summary>Check 3: rows are equal length and characters are legal.</summary>
    private static void CheckGridShape(string[] grid, string fileName)
    {
        int columns = grid[0].Length;
        for (int row = 0; row < grid.Length; row++)
        {
            string field = $"{GridField}[{row}]";
            if (grid[row].Length != columns)
            {
                throw new TrackValidationException(
                    fileName,
                    field,
                    $"The row has {grid[row].Length} characters but row 0 has {columns}. Every row must be the same length.");
            }

            for (int col = 0; col < columns; col++)
            {
                char symbol = grid[row][col];
                if (!TrackSymbols.IsLegal(symbol))
                {
                    throw new TrackValidationException(
                        fileName,
                        field,
                        $"Illegal character {Show(symbol)} at column {col}. Use {TrackSymbols.Legend}.");
                }
            }
        }
    }

    /// <summary>Check 4a: start/finish line exists and is straight.</summary>
    private static List<GridPosition> FindStartLine(string[] grid, string fileName)
    {
        List<GridPosition> startLine = CellsMarked(grid, TrackSymbols.StartLine);
        if (startLine.Count == 0)
        {
            throw new TrackValidationException(
                fileName, GridField, "There is no start/finish line. Mark it with S.");
        }

        if (!IsStraightUnbrokenLine(startLine))
        {
            throw new TrackValidationException(
                fileName,
                GridField,
                "The start/finish line cells (S) must form one straight, unbroken row or column. "
                + $"Found S at {startLine[0]} and at {FirstCellOffLine(startLine)}.");
        }

        return startLine;
    }

    /// <summary>Check 4b: start cell is in bounds and not a wall.</summary>
    private static void CheckStartCell(string[] grid, GridPosition startCell, string fileName)
    {
        int rows = grid.Length;
        int columns = grid[0].Length;
        if (startCell.Col >= columns)
        {
            throw new TrackValidationException(
                fileName,
                StartField + "." + StartColField,
                $"Must be between 0 and {columns - 1}, the last column of the grid (found {startCell.Col}).");
        }

        if (startCell.Row >= rows)
        {
            throw new TrackValidationException(
                fileName,
                StartField + "." + StartRowField,
                $"Must be between 0 and {rows - 1}, the last row of the grid (found {startCell.Row}).");
        }

        if (grid[startCell.Row][startCell.Col] == TrackSymbols.Wall)
        {
            throw new TrackValidationException(
                fileName, StartField, $"The start cell {startCell} is a wall. The car must start on the road.");
        }
    }

    /// <summary>Check 5: checkpoints are 1..n with no gaps, each straight.</summary>
    /// <returns>Cells per checkpoint (index 0 = checkpoint 1).</returns>
    private static IReadOnlyList<GridPosition>[] FindCheckpoints(string[] grid, string fileName)
    {
        var found = new List<IReadOnlyList<GridPosition>>();
        int highest = 0;
        for (char symbol = TrackSymbols.FirstCheckpoint; symbol <= TrackSymbols.LastCheckpoint; symbol++)
        {
            List<GridPosition> cells = CellsMarked(grid, symbol);
            found.Add(cells.AsReadOnly());
            if (cells.Count > 0)
            {
                highest = TrackSymbols.CheckpointNumber(symbol);
            }
        }

        if (highest == 0)
        {
            throw new TrackValidationException(
                fileName,
                GridField,
                "There are no checkpoints. Add at least checkpoint 1 so a lap cannot be counted by reversing over the line.");
        }

        for (int number = 1; number <= highest; number++)
        {
            IReadOnlyList<GridPosition> cells = found[number - 1];
            if (cells.Count == 0)
            {
                throw new TrackValidationException(
                    fileName,
                    GridField,
                    $"Checkpoint {number} is missing. Checkpoints must be numbered 1 to {highest} with no gaps.");
            }

            if (!IsStraightUnbrokenLine(cells))
            {
                throw new TrackValidationException(
                    fileName,
                    GridField,
                    $"The cells of checkpoint {number} must form one straight, unbroken row or column. "
                    + $"Found {number} at {cells[0]} and at {FirstCellOffLine(cells)}.");
            }
        }

        return found.GetRange(0, highest).ToArray();
    }

    /// <summary>Check 6: finish line and checkpoints are reachable from the start.</summary>
    private static void CheckReachable(
        string[] grid,
        GridPosition startCell,
        List<GridPosition> startLine,
        IReadOnlyList<GridPosition>[] checkpoints,
        string fileName)
    {
        bool[,] reachable = FloodFromStart(grid, startCell);
        foreach (GridPosition cell in startLine)
        {
            if (!reachable[cell.Row, cell.Col])
            {
                throw new TrackValidationException(
                    fileName,
                    GridField,
                    $"The start/finish line cell at {cell} cannot be reached by road from the start cell {startCell}.");
            }
        }

        for (int index = 0; index < checkpoints.Length; index++)
        {
            foreach (GridPosition cell in checkpoints[index])
            {
                if (!reachable[cell.Row, cell.Col])
                {
                    throw new TrackValidationException(
                        fileName,
                        GridField,
                        $"Checkpoint {index + 1} at {cell} cannot be reached by road from the start cell {startCell}.");
                }
            }
        }
    }

    /// <summary>Check 7: finish line and checkpoints span the road.</summary>
    private static void CheckLinesCrossTheRoad(
        string[] grid, List<GridPosition> startLine, IReadOnlyList<GridPosition>[] checkpoints, string fileName)
    {
        CheckCrossesTheRoad(grid, startLine, "The start/finish line (S)", fileName);
        for (int index = 0; index < checkpoints.Length; index++)
        {
            CheckCrossesTheRoad(grid, checkpoints[index], $"Checkpoint {index + 1}", fileName);
        }
    }

    /// <summary>
    /// Walks the ring of cells around a line. If one run of road touches opposite sides of
    /// the line, the car can drive around it.
    /// </summary>
    /// <remarks>
    /// Corner-of-a-wide-road and dead-end cases are allowed. Limitation: only checks adjacent
    /// cells, so a gap behind an isolated wall block isn't caught.
    /// </remarks>
    private static void CheckCrossesTheRoad(
        string[] grid, IReadOnlyList<GridPosition> line, string name, string fileName)
    {
        // Cells are in reading order, so first/last are the ends.
        GridPosition first = line[0];
        GridPosition last = line[line.Count - 1];

        // Ring goes clockwise from top-left. Sides: 0=top, 1=right, 2=bottom, 3=left,
        // opposite = (s + 2) % 4. Corners are diagonal and have no side.
        const int Corner = -1;
        var ring = new List<(GridPosition Cell, int Side)>();
        for (int col = first.Col - 1; col <= last.Col + 1; col++)
        {
            int side;
            if (col >= first.Col && col <= last.Col)
            {
                side = 0;
            }
            else
            {
                side = Corner;
            }

            ring.Add((new GridPosition(col, first.Row - 1), side));
        }

        for (int row = first.Row; row <= last.Row; row++)
        {
            ring.Add((new GridPosition(last.Col + 1, row), 1));
        }

        for (int col = last.Col + 1; col >= first.Col - 1; col--)
        {
            int side;
            if (col >= first.Col && col <= last.Col)
            {
                side = 2;
            }
            else
            {
                side = Corner;
            }

            ring.Add((new GridPosition(col, last.Row + 1), side));
        }

        for (int row = last.Row; row >= first.Row; row--)
        {
            ring.Add((new GridPosition(first.Col - 1, row), 3));
        }

        // Start after a wall so a run doesn't wrap around the list end.
        int firstWall = ring.FindIndex(entry => !IsRoad(grid, entry.Cell));
        int start;
        if (firstWall < 0)
        {
            start = 0;
        }
        else
        {
            start = firstWall + 1;
        }

        // Sides touched by each run of road.
        var runs = new List<List<(GridPosition Cell, int Side)>>();
        List<(GridPosition Cell, int Side)>? run = null;
        for (int step = 0; step < ring.Count; step++)
        {
            (GridPosition Cell, int Side) entry = ring[(start + step) % ring.Count];
            if (!IsRoad(grid, entry.Cell))
            {
                run = null;
                continue;
            }

            if (run is null)
            {
                run = new List<(GridPosition Cell, int Side)>();
                runs.Add(run);
            }

            if (entry.Side != Corner)
            {
                run.Add(entry);
            }
        }

        runs.RemoveAll(touching => touching.Count == 0);

        foreach (List<(GridPosition Cell, int Side)> touching in runs)
        {
            // Same run on opposite sides = road goes around the line.
            foreach ((GridPosition cell, int side) in touching)
            {
                int across = touching.FindIndex(other => other.Side == (side + 2) % 4);
                if (across >= 0)
                {
                    throw DrivenAround(fileName, name, cell, touching[across].Cell);
                }
            }
        }

        if (runs.Count == 1)
        {
            // Only one run touching two adjacent sides: line is in a corner, that's fine.
            (GridPosition cell, int side) = runs[0][0];
            int aroundTheCorner = runs[0].FindIndex(other => other.Side != side);
            if (aroundTheCorner >= 0)
            {
                throw DrivenAround(fileName, name, cell, runs[0][aroundTheCorner].Cell);
            }
        }
    }

    private static TrackValidationException DrivenAround(
        string fileName, string name, GridPosition oneSide, GridPosition otherSide)
    {
        return new TrackValidationException(
            fileName,
            GridField,
            $"{name} can be driven around: the road at {oneSide} and the road at {otherSide} join up without crossing it. "
            + "A line must reach across the road from wall to wall.");
    }

    /// <summary>In bounds and not a wall (line cells count as road).</summary>
    private static bool IsRoad(string[] grid, GridPosition cell)
    {
        return cell.Row >= 0 && cell.Row < grid.Length
            && cell.Col >= 0 && cell.Col < grid[cell.Row].Length
            && grid[cell.Row][cell.Col] != TrackSymbols.Wall;
    }

    /// <summary>Check 8: car moves less than one cell per step at top speed.</summary>
    private void CheckNoTunneling(double cellSize, string fileName)
    {
        double stepDistance = _options.MaxCarSpeed * _options.StepSeconds;
        if (!(stepDistance < cellSize))
        {
            throw new TrackValidationException(
                fileName,
                CellSizeField,
                $"Must be greater than {JsonText.Format(stepDistance)}, the distance the car covers in one step at top speed, "
                + $"or the car could pass through a wall (found {JsonText.Format(cellSize)}).");
        }
    }

    private static CrashRule RequireCrashRule(Dictionary<string, JsonElement> fields, string fileName)
    {
        JsonElement value = TrackFields.Require(fields, fileName, CrashPolicyField, CrashPolicyField);
        const string choices = "Must be \"RestartOnCrash\" or \"StopAtWall\"";
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new TrackValidationException(fileName, CrashPolicyField, $"{choices}, but it is {JsonText.Describe(value)}.");
        }

        string? text = value.GetString();
        if (text is null)
        {
            text = string.Empty;
        }

        text = text.Trim();
        if (string.Equals(text, nameof(CrashRule.RestartOnCrash), StringComparison.OrdinalIgnoreCase))
        {
            return CrashRule.RestartOnCrash;
        }

        if (string.Equals(text, nameof(CrashRule.StopAtWall), StringComparison.OrdinalIgnoreCase))
        {
            return CrashRule.StopAtWall;
        }

        throw new TrackValidationException(fileName, CrashPolicyField, $"{choices} (found \"{text}\").");
    }

    private static string? OptionalBackground(Dictionary<string, JsonElement> fields, string fileName)
    {
        if (!fields.TryGetValue(BackgroundField, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new TrackValidationException(
                fileName, BackgroundField, $"Must be an image file name in quotes, but it is {JsonText.Describe(value)}.");
        }

        string? text = value.GetString();
        if (text is null)
        {
            text = string.Empty;
        }

        text = text.Trim();
        if (text.Length == 0)
        {
            throw new TrackValidationException(
                fileName, BackgroundField, "Must not be empty. Remove the field if the track has no image.");
        }

        if (!IsPlainRelativePath(text))
        {
            throw new TrackValidationException(
                fileName,
                BackgroundField,
                $"Must be a file name or a path inside the track's own folder (found \"{text}\").");
        }

        return text;
    }

    private static string[] RequireGrid(Dictionary<string, JsonElement> fields, string fileName)
    {
        JsonElement value = TrackFields.Require(fields, fileName, GridField, GridField);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new TrackValidationException(
                fileName, GridField, $"Must be a list of text rows, but it is {JsonText.Describe(value)}.");
        }

        var rows = new List<string>();
        foreach (JsonElement element in value.EnumerateArray())
        {
            string field = $"{GridField}[{rows.Count}]";
            if (element.ValueKind != JsonValueKind.String)
            {
                throw new TrackValidationException(
                    fileName, field, $"Every row must be text in quotes, but this one is {JsonText.Describe(element)}.");
            }

            string? row = element.GetString();
            if (string.IsNullOrEmpty(row))
            {
                throw new TrackValidationException(fileName, field, "The row is empty.");
            }

            rows.Add(row);
        }

        if (rows.Count == 0)
        {
            throw new TrackValidationException(fileName, GridField, "The grid has no rows.");
        }

        return rows.ToArray();
    }

    /// <summary>All cells with this character, in reading order.</summary>
    private static List<GridPosition> CellsMarked(string[] grid, char symbol)
    {
        var cells = new List<GridPosition>();
        for (int row = 0; row < grid.Length; row++)
        {
            for (int col = 0; col < grid[row].Length; col++)
            {
                if (grid[row][col] == symbol)
                {
                    cells.Add(new GridPosition(col, row));
                }
            }
        }

        return cells;
    }

    /// <summary>True if the cells form one contiguous row or column.</summary>
    private static bool IsStraightUnbrokenLine(IReadOnlyList<GridPosition> cells)
    {
        return FirstCellOffLineIndex(cells) < 0;
    }

    private static GridPosition FirstCellOffLine(IReadOnlyList<GridPosition> cells)
    {
        return cells[FirstCellOffLineIndex(cells)];
    }

    private static int FirstCellOffLineIndex(IReadOnlyList<GridPosition> cells)
    {
        if (cells.Count < 2)
        {
            return -1;
        }

        GridPosition first = cells[0];
        bool alongRow = cells[1].Row == first.Row;
        for (int index = 1; index < cells.Count; index++)
        {
            GridPosition expected;
            if (alongRow)
            {
                expected = new GridPosition(first.Col + index, first.Row);
            }
            else
            {
                expected = new GridPosition(first.Col, first.Row + index);
            }

            if (cells[index] != expected)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Flood fill (4-way) from the start cell.</summary>
    private static bool[,] FloodFromStart(string[] grid, GridPosition start)
    {
        int rows = grid.Length;
        int columns = grid[0].Length;
        var reachable = new bool[rows, columns];
        var pending = new Queue<GridPosition>();
        reachable[start.Row, start.Col] = true;
        pending.Enqueue(start);

        while (pending.Count > 0)
        {
            GridPosition cell = pending.Dequeue();
            Visit(cell.Col + 1, cell.Row);
            Visit(cell.Col - 1, cell.Row);
            Visit(cell.Col, cell.Row + 1);
            Visit(cell.Col, cell.Row - 1);
        }

        return reachable;

        void Visit(int col, int row)
        {
            if (row < 0 || row >= rows || col < 0 || col >= columns
                || reachable[row, col] || grid[row][col] == TrackSymbols.Wall)
            {
                return;
            }

            reachable[row, col] = true;
            pending.Enqueue(new GridPosition(col, row));
        }
    }

    /// <summary>
    /// Allows relative paths like "images/track1.png". Rejects rooted paths, drive letters
    /// and "..". Same rule on every OS.
    /// </summary>
    private static bool IsPlainRelativePath(string path)
    {
        foreach (string segment in path.Split('/', '\\'))
        {
            if (segment.Length == 0 || segment == "." || segment == ".." || segment.Trim().Length != segment.Length)
            {
                return false;
            }

            foreach (char symbol in segment)
            {
                if (char.IsControl(symbol) || ForbiddenPathCharacters.Contains(symbol))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Full path if it resolves, otherwise the original.</summary>
    private static string FullPathOf(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException || FileProblems.IsFileProblem(ex))
        {
            return path;
        }
    }

    private static string ToPlatformPath(string relativePath)
    {
        return string.Join(Path.DirectorySeparatorChar, relativePath.Split('/', '\\'));
    }

    private static string Show(char symbol)
    {
        if (char.IsControl(symbol) || (char.IsWhiteSpace(symbol) && symbol != ' '))
        {
            return $"U+{(int)symbol:X4}";
        }
        else
        {
            return $"'{symbol}'";
        }
    }
}
