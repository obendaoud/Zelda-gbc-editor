using OracleRogue.Core.Archetypes;

namespace OracleRogue.Core.Generation;

/// <summary>
/// Pure, deterministic dungeon generator. Given a seed and (optionally) an
/// archetype library, produces a <see cref="GeneratedDungeon"/>. The game
/// client is responsible for rendering and populating it with entities.
///
/// Deterministic contract: same (seed, difficulty, library) always produces
/// the same dungeon. Verified in OracleRogue.Core.Tests.
/// </summary>
public class DungeonGenerator
{
    readonly ArchetypeLibrary? library;

    public DungeonGenerator(ArchetypeLibrary? library = null)
    {
        this.library = library;
    }

    public GeneratedDungeon Generate(int seed, Difficulty difficulty, int floorNumber = 1)
    {
        var rng = new Random(seed);
        var dungeon = new GeneratedDungeon
        {
            Seed = seed,
            FloorNumber = floorNumber,
        };

        var archetype = PickArchetype(rng);
        var puzzle = BuildPuzzle(rng, archetype, difficulty);
        dungeon.Puzzle.Nodes.AddRange(puzzle.Nodes);
        dungeon.Puzzle.Edges.AddRange(puzzle.Edges);

        int roomCount = Math.Max(difficulty.MinRooms, puzzle.Nodes.Count);
        roomCount = Math.Min(roomCount, dungeon.Width * dungeon.Height);

        var carved = CarveConnectedWalk(rng, dungeon.Width, dungeon.Height, roomCount);

        foreach (var (x, y) in carved)
            dungeon.Grid[x, y] = new GeneratedRoom
            {
                X = x,
                Y = y,
                TemplateRoomIndex = PickTemplateRoomIndex(rng, archetype),
            };

        AssignPuzzleToGrid(puzzle, carved, dungeon);
        WireDoors(dungeon);

        return dungeon;
    }

    // --------------------------------------------------------------

    DungeonArchetype? PickArchetype(Random rng)
    {
        if (library == null || library.Dungeons.Count == 0)
            return null;
        return library.Dungeons[rng.Next(library.Dungeons.Count)];
    }

    static PuzzleGraph BuildPuzzle(Random rng, DungeonArchetype? arch, Difficulty d)
    {
        var cfg = new PuzzleGraphBuilder.Config
        {
            SmallKeys = Math.Max(d.BaseKeys, arch?.KeyRoomCount ?? 0),
            SwitchPuzzles = d.SwitchPuzzles,
            Treasures = Math.Max(d.BaseTreasures, arch?.ChestRoomCount ?? 0),
            IncludeBoss = true,
        };
        return PuzzleGraphBuilder.Build(rng, cfg);
    }

    static int PickTemplateRoomIndex(Random rng, DungeonArchetype? arch)
    {
        if (arch == null || arch.Floors.Count == 0)
            return 0;
        var floor = arch.Floors[0];
        if (floor.Rooms.Count == 0)
            return 0;
        return floor.Rooms[rng.Next(floor.Rooms.Count)].RoomIndex;
    }

    // --------------------------------------------------------------

    static List<(int x, int y)> CarveConnectedWalk(Random rng, int w, int h, int count)
    {
        var visited = new HashSet<(int, int)>();
        var order = new List<(int x, int y)>();

        (int x, int y) cursor = (rng.Next(w), rng.Next(h));
        visited.Add(cursor);
        order.Add(cursor);

        (int dx, int dy)[] dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        while (order.Count < count)
        {
            var (dx, dy) = dirs[rng.Next(dirs.Length)];
            var next = (x: cursor.x + dx, y: cursor.y + dy);
            if (next.x < 0 || next.x >= w || next.y < 0 || next.y >= h)
                continue;

            cursor = next;
            if (visited.Add(cursor))
                order.Add(cursor);
        }

        return order;
    }

    // --------------------------------------------------------------

    static void AssignPuzzleToGrid(PuzzleGraph puzzle, List<(int x, int y)> carved, GeneratedDungeon dungeon)
    {
        int i = 0;
        foreach (var node in puzzle.TopologicalOrder())
        {
            if (i >= carved.Count) break;
            var (x, y) = carved[i++];
            node.X = x;
            node.Y = y;

            var room = dungeon.Grid[x, y]!;
            room.PuzzleNodeId = node.Id;
            room.Role = MapRole(node.Type);

            if (node.Type == PuzzleNodeType.LockedDoor)
                room.LockedByKeyId = node.PairedId;
            if (node.Type == PuzzleNodeType.BossDoor)
                room.LockedByKeyId = node.PairedId;
            if (node.Type == PuzzleNodeType.SwitchLock)
                room.LockedBySwitchId = node.PairedId;
        }
    }

    static RoomRole MapRole(PuzzleNodeType t) => t switch
    {
        PuzzleNodeType.Start => RoomRole.Entrance,
        PuzzleNodeType.SmallKey => RoomRole.SmallKey,
        PuzzleNodeType.LockedDoor => RoomRole.LockedDoor,
        PuzzleNodeType.Switch => RoomRole.Switch,
        PuzzleNodeType.SwitchLock => RoomRole.SwitchLock,
        PuzzleNodeType.BossKey => RoomRole.BossKey,
        PuzzleNodeType.BossDoor => RoomRole.BossDoor,
        PuzzleNodeType.Boss => RoomRole.Boss,
        PuzzleNodeType.Treasure => RoomRole.Treasure,
        _ => RoomRole.Filler,
    };

    /// <summary>
    /// Open doors between every pair of adjacent carved rooms. Locked doors
    /// (from puzzle nodes) keep their metadata on the destination room; the
    /// gameplay layer decides which side enforces the lock.
    /// </summary>
    static void WireDoors(GeneratedDungeon dungeon)
    {
        for (int y = 0; y < dungeon.Height; y++)
        {
            for (int x = 0; x < dungeon.Width; x++)
            {
                var room = dungeon.Grid[x, y];
                if (room == null) continue;

                if (y > 0 && dungeon.Grid[x, y - 1] != null) room.DoorNorth = true;
                if (y < dungeon.Height - 1 && dungeon.Grid[x, y + 1] != null) room.DoorSouth = true;
                if (x < dungeon.Width - 1 && dungeon.Grid[x + 1, y] != null) room.DoorEast = true;
                if (x > 0 && dungeon.Grid[x - 1, y] != null) room.DoorWest = true;
            }
        }
    }
}

/// <summary>
/// Difficulty knobs exposed by the run manager. The generator applies
/// these as floors <c>max(floor-value, archetype-value)</c> so vanilla-sized
/// dungeons still come out at archetype scale even on floor 1.
/// </summary>
public record Difficulty(
    int MinRooms = 12,
    int BaseKeys = 1,
    int BaseTreasures = 1,
    int SwitchPuzzles = 0
);
