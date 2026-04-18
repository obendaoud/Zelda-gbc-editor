namespace OracleRogue.Core.Generation;

/// <summary>
/// In-memory result of a generation pass. Pure data, no engine dependency —
/// the MonoGame client reads this to render/populate a floor, the headless
/// tests read it to assert invariants.
/// </summary>
public class GeneratedDungeon
{
    public int Seed { get; init; }
    public int FloorNumber { get; init; }
    public int Width { get; init; } = 8;
    public int Height { get; init; } = 8;
    public GeneratedRoom?[,] Grid { get; init; } = new GeneratedRoom?[8, 8];
    public PuzzleGraph Puzzle { get; init; } = new();

    public IEnumerable<GeneratedRoom> Rooms()
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (Grid[x, y] != null)
                    yield return Grid[x, y]!;
    }
}

public class GeneratedRoom
{
    public int X { get; init; }
    public int Y { get; init; }
    public RoomRole Role { get; set; } = RoomRole.Filler;

    /// <summary>Archetype room id copied from the library, for later theming/rendering.</summary>
    public int TemplateRoomIndex { get; set; }

    public bool DoorNorth { get; set; }
    public bool DoorSouth { get; set; }
    public bool DoorEast { get; set; }
    public bool DoorWest { get; set; }

    /// <summary>
    /// If non-null, the corresponding door requires the matching key id to
    /// open. Key ids are the PuzzleNode.Id of the key/switch they depend on.
    /// </summary>
    public int? LockedByKeyId { get; set; }
    public int? LockedBySwitchId { get; set; }

    /// <summary>PuzzleNode.Id that was placed here, for cross-reference.</summary>
    public int? PuzzleNodeId { get; set; }
}

public enum RoomRole
{
    Filler,
    Entrance,
    SmallKey,
    LockedDoor,
    Switch,
    SwitchLock,
    BossKey,
    BossDoor,
    Boss,
    Treasure,
}
