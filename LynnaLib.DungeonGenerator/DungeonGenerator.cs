using LynnaLib;

namespace LynnaLib.DungeonGenerator;

/// <summary>
/// Skeleton random dungeon generator driving LynnaLib's Dungeon API.
///
/// Fills an 8x8 floor grid with room indices drawn from a caller-supplied pool
/// using a simple connected walk. This is a scaffolding layer: the real layout
/// algorithm, room templating, warp stitching, boss/key placement, etc. are
/// intentionally left as extension points.
/// </summary>
public class DungeonGenerator
{
    readonly Project project;
    readonly Random rng;

    public DungeonGenerator(Project project, int seed)
    {
        this.project = project;
        this.rng = new Random(seed);
    }

    public int Seed { get; }

    /// <summary>
    /// Generate a layout for the dungeon at <paramref name="dungeonIndex"/>.
    /// Rooms are picked from <paramref name="roomPool"/> (low byte of room id,
    /// the group byte comes from the dungeon itself).
    /// </summary>
    /// <param name="dungeonIndex">Target dungeon index.</param>
    /// <param name="roomPool">Candidate room indices (byte values).</param>
    /// <param name="roomCount">How many rooms to carve on the floor (1..64).</param>
    public void Generate(int dungeonIndex, IReadOnlyList<int> roomPool, int roomCount)
    {
        if (roomPool == null || roomPool.Count == 0)
            throw new ArgumentException("roomPool must contain at least one entry.", nameof(roomPool));
        if (roomCount < 1 || roomCount > 64)
            throw new ArgumentOutOfRangeException(nameof(roomCount), "roomCount must be in [1, 64].");

        Dungeon dungeon = project.GetDungeon(dungeonIndex);
        Dungeon.Floor floor = dungeon.GetFloor(0);

        ClearFloor(floor);

        var carved = CarveConnectedWalk(roomCount);
        foreach (var (x, y) in carved)
            floor.SetRoom(x, y, PickRoom(roomPool));
    }

    /// <summary>
    /// Overwrite the whole 8x8 floor with room index 0 (blank).
    /// </summary>
    static void ClearFloor(Dungeon.Floor floor)
    {
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                floor.SetRoom(x, y, 0);
    }

    /// <summary>
    /// Random walk that produces a connected set of grid cells. Guarantees the
    /// resulting layout is reachable from the entrance cell.
    /// </summary>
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
}
