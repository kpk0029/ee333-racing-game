using System.Text;
using System.Text.Json;
using RacingGame.Controller.Tracks;

namespace RacingGame.Controller.Persistence;

/// <summary>
/// Reads a track file and checks it before the game uses it. Every problem is reported as a
/// <see cref="TrackValidationException"/> naming the file, the field and the reason. The first
/// problem found is the one reported.
/// </summary>
/// <remarks>
/// The checks, in order:
/// <list type="number">
/// <item>The file exists, is not oversized, can be read and is valid JSON.</item>
/// <item>The required fields are present and sensible: cell size above 0, at least 1 lap, time limit above 0.</item>
/// <item>The grid is rectangular and uses only the legal characters.</item>
/// <item>There is one straight start/finish line, and the start cell is inside the grid and not a wall.</item>
/// <item>Checkpoints are numbered 1 to n with no gaps, and each is one straight line.</item>
/// <item>The start/finish line and every checkpoint can be reached from the start cell.</item>
/// <item>The start/finish line and every checkpoint reach across the road, so none can be driven around.</item>
/// <item>No tunneling: the distance the car covers in one step at top speed is less than one cell.</item>
/// <item>A background image that is not found is a warning, not an error.</item>
/// </list>
/// A loader holds no state between calls.
/// </remarks>
public sealed class TrackLoader
{
    /// <summary>The <see cref="TrackValidationException.Field"/> used when the file itself is the problem.</summary>
    public const string FileField = FileProblems.FileField;

    /// <summary>
    /// The <see cref="TrackValidationException.Field"/> used when the text is not a JSON object,
    /// or holds text that cannot be read.
    /// </summary>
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

    // Not allowed in a background image path on any system, so the rule does not depend on where the game runs.
    private const string ForbiddenPathCharacters = "<>:\"|?*";

    // Track files are written by hand, so comments and a trailing comma are allowed.
    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly TrackLoaderOptions _options;

    /// <summary>Creates a loader.</summary>
    /// <param name="options">Top speed, step length and file size limit. Null uses the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option is zero, negative or not a finite number.</exception>
    public TrackLoader(TrackLoaderOptions? options = null)
    {
        _options = options ?? new TrackLoaderOptions();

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
    /// <param name="path">The file to read. A background image is looked for relative to its folder.</param>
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
    /// <param name="json">The text of a track file.</param>
    /// <param name="fileName">The name to report in errors.</param>
    /// <param name="baseDirectory">
    /// The folder a background image is looked for in. Null skips that check and keeps the name as written.
    /// </param>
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
                // The text parsed as JSON but a name or a value in it could not be read.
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

        // Check 2: required fields. (Check 1, reading the file and the JSON, is done by Load and Parse.)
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

        // A background image that is not there is only a warning: the view draws the grid instead.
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

    /// <summary>Check 3: every row is the same length and every character is legal.</summary>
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

    /// <summary>Check 4, first half: there is a start/finish line and it is one straight line.</summary>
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

    /// <summary>Check 4, second half: the start cell is inside the grid and is not a wall.</summary>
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

    /// <summary>Check 5: checkpoints are numbered 1 to n with no gaps and each is one straight line.</summary>
    /// <returns>The cells of each checkpoint; index 0 is checkpoint 1.</returns>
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

    /// <summary>Check 6: the start/finish line and every checkpoint can be driven to from the start cell.</summary>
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

    /// <summary>
    /// Check 7: the start/finish line and every checkpoint reach across the road, so the car
    /// cannot get past one without touching it.
    /// </summary>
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
    /// Looks at the ring of cells around one line. Road that arrives at the line on one side
    /// must not join, within that ring, road that arrives on the opposite side.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A line is straight, so the cells around it form a closed loop, and each unbroken run of
    /// road along that loop is one way of arriving at the line. A line that crosses the road
    /// has a run on each side. A line that stops short of the wall has one run that goes round
    /// its end and touches it on two opposite sides. A line tucked into the corner of a wider
    /// road has one run that touches it on two sides and nothing else. A line at a dead end is
    /// touched on one side only, and that is allowed.
    /// </para>
    /// <para>
    /// Only the cells next to the line are looked at. A line that ends against a lone block of
    /// wall, with road going round the far side of that block, is not caught.
    /// </para>
    /// </remarks>
    private static void CheckCrossesTheRoad(
        string[] grid, IReadOnlyList<GridPosition> line, string name, string fileName)
    {
        // The cells come in reading order, so these are the two ends.
        GridPosition first = line[0];
        GridPosition last = line[line.Count - 1];

        // The ring, clockwise from its top-left corner. Side 0 is above the line, 1 to its
        // right, 2 below and 3 to its left, so the opposite of side s is (s + 2) % 4. A corner
        // of the ring touches the line only diagonally and belongs to no side.
        const int Corner = -1;
        var ring = new List<(GridPosition Cell, int Side)>();
        for (int col = first.Col - 1; col <= last.Col + 1; col++)
        {
            ring.Add((new GridPosition(col, first.Row - 1), col >= first.Col && col <= last.Col ? 0 : Corner));
        }

        for (int row = first.Row; row <= last.Row; row++)
        {
            ring.Add((new GridPosition(last.Col + 1, row), 1));
        }

        for (int col = last.Col + 1; col >= first.Col - 1; col--)
        {
            ring.Add((new GridPosition(col, last.Row + 1), col >= first.Col && col <= last.Col ? 2 : Corner));
        }

        for (int row = last.Row; row >= first.Row; row--)
        {
            ring.Add((new GridPosition(first.Col - 1, row), 3));
        }

        // Start the walk just after a wall, so no run of road is split by the end of the list.
        int firstWall = ring.FindIndex(entry => !IsRoad(grid, entry.Cell));
        int start = firstWall < 0 ? 0 : firstWall + 1;

        // For each run of road along the ring, the cells of it that touch the line.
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
            // The same road on two opposite sides: it goes round the end of the line.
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
            // One road that touches the line on two neighbouring sides, and no road anywhere
            // else: the line sits in the corner of a wider road and need not be touched at all.
            (GridPosition cell, int side) = runs[0][0];
            int aroundTheCorner = runs[0].FindIndex(other => other.Side != side);
            if (aroundTheCorner >= 0)
            {
                throw DrivenAround(fileName, name, cell, runs[0][aroundTheCorner].Cell);
            }
        }
    }

    private static TrackValidationException DrivenAround(
        string fileName, string name, GridPosition oneSide, GridPosition otherSide) =>
        new(
            fileName,
            GridField,
            $"{name} can be driven around: the road at {oneSide} and the road at {otherSide} join up without crossing it. "
            + "A line must reach across the road from wall to wall.");

    /// <summary>True for any cell inside the grid that is not a wall. Another line's cell is road too.</summary>
    private static bool IsRoad(string[] grid, GridPosition cell) =>
        cell.Row >= 0 && cell.Row < grid.Length
        && cell.Col >= 0 && cell.Col < grid[cell.Row].Length
        && grid[cell.Row][cell.Col] != TrackSymbols.Wall;

    /// <summary>Check 8: at top speed the car moves less than one cell per step, so it cannot skip over a wall.</summary>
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

        string text = (value.GetString() ?? string.Empty).Trim();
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

        string text = (value.GetString() ?? string.Empty).Trim();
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

            string row = element.GetString() ?? string.Empty;
            if (row.Length == 0)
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

    /// <summary>Every cell holding the character, in reading order: top row first, left to right.</summary>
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

    /// <summary>True when the cells, given in reading order, are side by side in one row or one column.</summary>
    private static bool IsStraightUnbrokenLine(IReadOnlyList<GridPosition> cells) => FirstCellOffLineIndex(cells) < 0;

    private static GridPosition FirstCellOffLine(IReadOnlyList<GridPosition> cells) =>
        cells[FirstCellOffLineIndex(cells)];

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
            GridPosition expected = alongRow
                ? new GridPosition(first.Col + index, first.Row)
                : new GridPosition(first.Col, first.Row + index);
            if (cells[index] != expected)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Marks every cell that can be driven to from the start cell, moving up, down, left or right.</summary>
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
    /// True for "track1.png" or "images/track1.png"; false for rooted paths, drive letters and "..".
    /// The rule is the same on every operating system, so a track file that loads on a Mac loads on Windows.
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

    /// <summary>The full path, which is what the operating system's messages name, or the path as given if that fails.</summary>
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

    private static string ToPlatformPath(string relativePath) =>
        string.Join(Path.DirectorySeparatorChar, relativePath.Split('/', '\\'));

    private static string Show(char symbol) =>
        char.IsControl(symbol) || (char.IsWhiteSpace(symbol) && symbol != ' ')
            ? $"U+{(int)symbol:X4}"
            : $"'{symbol}'";
}
