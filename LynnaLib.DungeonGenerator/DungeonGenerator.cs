using LynnaLib;

namespace LynnaLib.DungeonGenerator;

/// <summary>
/// Procedural dungeon generator that mimics the style of vanilla Oracle
/// dungeons by sampling an <see cref="ArchetypeLibrary"/> produced by
/// <see cref="DungeonAnalyzer"/>.
///
/// Layout strategy (floor 0 MVP):
///   1. Pick a sample archetype from the library.
///   2. Resize the target dungeon to the archetype's floor count.
///   3. Carve a connected random walk sized to the archetype's room count.
///   4. Assign room templates from the caller-supplied pool.
///   5. Promote cells into Boss / Key / Chest / Dark rooms to roughly match
///      the archetype's puzzle density. Boss is placed on the cell furthest
///      from the entrance to preserve the classic "long walk to the end" feel.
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

    public void Generate(int dungeonIndex, IReadOnlyList<int> roomPool, int? overrideRoomCount = null)
    {
        if (roomPool == null || roomPool.Count == 0)
            throw new ArgumentException("roomPool must contain at least one entry.", nameof(roomPool));

        Dungeon dungeon = project.GetDungeon(dungeonIndex);
        DungeonArchetype? archetype = PickArchetype();

        int targetFloors = archetype?.NumFloors ?? 1;
        int targetRooms = overrideRoomCount
            ?? archetype?.UsedRoomCount
            ?? 16;
        targetRooms = Math.Clamp(targetRooms, 1, 64);

        ResizeFloors(dungeon, targetFloors);

        Dungeon.Floor floor = dungeon.GetFloor(0);
        ClearFloor(floor);

        var carved = CarveConnectedWalk(targetRooms);
        foreach (var (x, y) in carved)
            floor.SetRoom(x, y, PickRoom(roomPool));

        if (archetype != null)
            ApplyPuzzleFlags(floor, carved, archetype);
    }

    // ------------------------------------------------------------------
    // Archetype sampling
    // ------------------------------------------------------------------

    DungeonArchetype? PickArchetype()
    {
        if (library == null || library.Dungeons.Count == 0)
            return null;
        return library.Dungeons[rng.Next(library.Dungeons.Count)];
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
    // Puzzle flag placement
    // ------------------------------------------------------------------

    void ApplyPuzzleFlags(Dungeon.Floor floor, List<(int x, int y)> carved, DungeonArchetype archetype)
    {
        if (carved.Count == 0) return;

        var entrance = carved[0];
        var remaining = new List<(int x, int y)>(carved.Skip(1));

        // Boss is the cell with the largest Manhattan distance from the entrance.
        (int x, int y)? boss = null;
        if (archetype.BossRoomCount > 0 && remaining.Count > 0)
        {
            boss = remaining
                .OrderByDescending(p => Math.Abs(p.x - entrance.x) + Math.Abs(p.y - entrance.y))
                .First();
            TrySetFlag(floor, boss.Value, r => r.DungeonFlagBoss = true);
            remaining.Remove(boss.Value);
        }

        PlaceRandomFlags(floor, remaining, archetype.KeyRoomCount, r => r.DungeonFlagKey = true);
        PlaceRandomFlags(floor, remaining, archetype.ChestRoomCount, r => r.DungeonFlagChest = true);
        PlaceRandomFlags(floor, remaining, archetype.DarkRoomCount, r => r.DungeonFlagDark = true);
    }

    void PlaceRandomFlags(
        Dungeon.Floor floor,
        List<(int x, int y)> candidates,
        int count,
        Action<Room> apply)
    {
        int n = Math.Min(count, candidates.Count);
        for (int i = 0; i < n; i++)
        {
            int idx = rng.Next(candidates.Count);
            var pos = candidates[idx];
            candidates.RemoveAt(idx);
            TrySetFlag(floor, pos, apply);
        }
    }

    static void TrySetFlag(Dungeon.Floor floor, (int x, int y) pos, Action<Room> apply)
    {
        try
        {
            Room room = floor.GetRoom(pos.x, pos.y);
            apply(room);
        }
        catch
        {
            // Group may be outside 4-7 for fringe rooms; skip rather than abort.
        }
    }
}
