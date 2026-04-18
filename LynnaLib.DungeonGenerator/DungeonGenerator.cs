using LynnaLib;

namespace LynnaLib.DungeonGenerator;

/// <summary>
/// Procedural dungeon generator that mimics the style of vanilla Oracle
/// dungeons by sampling an <see cref="ArchetypeLibrary"/> produced by
/// <see cref="DungeonAnalyzer"/>, and always overlays a logical
/// key/lock/switch/boss puzzle chain (see <see cref="PuzzleGraph"/>).
///
/// Pipeline:
///   1. Pick a sample archetype (if available) to size the dungeon.
///   2. Build a PuzzleGraph derived from archetype stats (or defaults).
///   3. Resize the target dungeon to the archetype's floor count.
///   4. Carve a connected random walk sized to max(archetype rooms, graph nodes).
///   5. Walk the graph in topological order and pin each node to a carved cell.
///      Because the carve is walk-ordered from the entrance, this guarantees
///      each key/switch appears before its lock.
///   6. Stamp DungeonFlag bits for Key / BossKey / Boss / Chest rooms.
///      (Locked-door *tiles* are not painted yet; the plan is reported so the
///      next pass can wire them into the actual room layouts.)
/// </summary>
public class DungeonGenerator
{
    readonly Project project;
    readonly Random rng;
    readonly ArchetypeLibrary? library;

    public DungeonGenerator(Project project, int seed, ArchetypeLibrary? library = null)
    {
        this.project = project;
        this.rng = new Random(seed);
        this.library = library;
        this.Seed = seed;
    }

    public int Seed { get; }

    /// <summary>Plan produced by the last <see cref="Generate"/> call; useful for reporting.</summary>
    public GenerationPlan? LastPlan { get; private set; }

    public void Generate(int dungeonIndex, IReadOnlyList<int> roomPool, int? overrideRoomCount = null)
    {
        if (roomPool == null || roomPool.Count == 0)
            throw new ArgumentException("roomPool must contain at least one entry.", nameof(roomPool));

        Dungeon dungeon = project.GetDungeon(dungeonIndex);
        DungeonArchetype? archetype = PickArchetype();

        PuzzleGraph graph = BuildPuzzleGraph(archetype);

        int targetFloors = archetype?.NumFloors ?? 1;
        int targetRooms = overrideRoomCount ?? archetype?.UsedRoomCount ?? 16;
        targetRooms = Math.Max(targetRooms, graph.Nodes.Count);
        targetRooms = Math.Clamp(targetRooms, 1, 64);

        ResizeFloors(dungeon, targetFloors);

        Dungeon.Floor floor = dungeon.GetFloor(0);
        ClearFloor(floor);

        var carved = CarveConnectedWalk(targetRooms);
        foreach (var (x, y) in carved)
            floor.SetRoom(x, y, PickRoom(roomPool));

        AssignGraphToGrid(graph, carved);
        ApplyPuzzleFlags(floor, graph);

        LastPlan = new GenerationPlan(dungeonIndex, Seed, archetype?.Index, graph);
    }

    // ------------------------------------------------------------------
    // Sampling
    // ------------------------------------------------------------------

    DungeonArchetype? PickArchetype()
    {
        if (library == null || library.Dungeons.Count == 0)
            return null;
        return library.Dungeons[rng.Next(library.Dungeons.Count)];
    }

    PuzzleGraph BuildPuzzleGraph(DungeonArchetype? archetype)
    {
        var cfg = archetype != null
            ? PuzzleGraphBuilder.FromArchetype(archetype)
            : new PuzzleGraphBuilder.Config();
        return PuzzleGraphBuilder.Build(rng, cfg);
    }

    // ------------------------------------------------------------------
    // Floor resizing
    // ------------------------------------------------------------------

    static void ResizeFloors(Dungeon dungeon, int target)
    {
        while (dungeon.NumFloors < target)
            dungeon.InsertFloor(dungeon.NumFloors);
        while (dungeon.NumFloors > target && dungeon.NumFloors > 1)
            dungeon.RemoveFloor(dungeon.NumFloors - 1);
    }

    // ------------------------------------------------------------------
    // Layout carving
    // ------------------------------------------------------------------

    static void ClearFloor(Dungeon.Floor floor)
    {
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                floor.SetRoom(x, y, 0);
    }

    List<(int x, int y)> CarveConnectedWalk(int count)
    {
        var visited = new HashSet<(int, int)>();
        var order = new List<(int x, int y)>();

        (int x, int y) cursor = (rng.Next(8), rng.Next(8));
        visited.Add(cursor);
        order.Add(cursor);

        (int dx, int dy)[] dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        while (order.Count < count)
        {
            var (dx, dy) = dirs[rng.Next(dirs.Length)];
            var next = (x: cursor.x + dx, y: cursor.y + dy);
            if (next.x < 0 || next.x >= 8 || next.y < 0 || next.y >= 8)
                continue;

            cursor = next;
            if (visited.Add(cursor))
                order.Add(cursor);
        }

        return order;
    }

    int PickRoom(IReadOnlyList<int> pool) => pool[rng.Next(pool.Count)];

    // ------------------------------------------------------------------
    // Graph -> grid binding
    // ------------------------------------------------------------------

    /// <summary>
    /// Bind each puzzle node to a carved cell. Topological order over the
    /// graph ensures every dependency precedes its dependents; the carve
    /// order is itself breadth-from-entrance so the two orders compose.
    /// </summary>
    static void AssignGraphToGrid(PuzzleGraph graph, List<(int x, int y)> carved)
    {
        int i = 0;
        foreach (var node in graph.TopologicalOrder())
        {
            if (i >= carved.Count) break;
            node.X = carved[i].x;
            node.Y = carved[i].y;
            i++;
        }
    }

    // ------------------------------------------------------------------
    // Flag application
    // ------------------------------------------------------------------

    void ApplyPuzzleFlags(Dungeon.Floor floor, PuzzleGraph graph)
    {
        foreach (var node in graph.Nodes)
        {
            if (node.X < 0) continue;
            switch (node.Type)
            {
                case PuzzleNodeType.SmallKey:
                case PuzzleNodeType.BossKey:
                    TrySetFlag(floor, node, r => r.DungeonFlagKey = true);
                    break;
                case PuzzleNodeType.Boss:
                    TrySetFlag(floor, node, r => r.DungeonFlagBoss = true);
                    break;
                case PuzzleNodeType.Treasure:
                    TrySetFlag(floor, node, r => r.DungeonFlagChest = true);
                    break;
                // LockedDoor / BossDoor / Switch / SwitchLock intentionally
                // leave dungeon flags alone: the "door" is a tile-level
                // concept that a follow-up tile pass must paint.
            }
        }
    }

    static void TrySetFlag(Dungeon.Floor floor, PuzzleNode node, Action<Room> apply)
    {
        try
        {
            Room room = floor.GetRoom(node.X, node.Y);
            apply(room);
        }
        catch
        {
            // Room may be outside groups 4-7 (e.g. sidescroll fakes); skip.
        }
    }
}

/// <summary>
/// Record of what was generated, so the CLI can print / export a human
/// readable puzzle plan next to the modified disassembly.
/// </summary>
public record GenerationPlan(int DungeonIndex, int Seed, int? ArchetypeIndex, PuzzleGraph Graph);
