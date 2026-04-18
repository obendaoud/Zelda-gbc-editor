using OracleRogue.Core.Generation;
using OracleRogue.Core.Gameplay;

namespace OracleRogue.Core.Tests;

public class GeneratorDeterminismTests
{
    [Fact]
    public void SameSeedProducesIdenticalLayout()
    {
        var gen = new DungeonGenerator();
        var a = gen.Generate(seed: 1234, new Difficulty(), floorNumber: 1);
        var b = gen.Generate(seed: 1234, new Difficulty(), floorNumber: 1);

        Assert.Equal(GridSignature(a), GridSignature(b));
        Assert.Equal(a.Puzzle.Nodes.Count, b.Puzzle.Nodes.Count);
    }

    [Fact]
    public void DifferentSeedsDiverge()
    {
        var gen = new DungeonGenerator();
        var a = gen.Generate(seed: 1, new Difficulty(), floorNumber: 1);
        var b = gen.Generate(seed: 2, new Difficulty(), floorNumber: 1);

        Assert.NotEqual(GridSignature(a), GridSignature(b));
    }

    [Fact]
    public void EveryKeyPrecedesItsLock()
    {
        var gen = new DungeonGenerator();
        var d = gen.Generate(seed: 42, new Difficulty(BaseKeys: 3), floorNumber: 1);

        var topoOrder = d.Puzzle.TopologicalOrder().Select(n => n.Id).ToList();
        foreach (var node in d.Puzzle.Nodes)
        {
            if (node.Type is PuzzleNodeType.LockedDoor or PuzzleNodeType.BossDoor or PuzzleNodeType.SwitchLock)
            {
                Assert.NotNull(node.PairedId);
                int keyPos = topoOrder.IndexOf(node.PairedId!.Value);
                int lockPos = topoOrder.IndexOf(node.Id);
                Assert.True(keyPos < lockPos,
                    $"Key #{node.PairedId} ({keyPos}) must precede lock #{node.Id} ({lockPos})");
            }
        }
    }

    [Fact]
    public void RogueRunFloorsAreAllReachableFromEntrance()
    {
        var run = new RogueRun(masterSeed: 7777);
        for (int i = 0; i < 5; i++)
        {
            var d = run.Advance();
            Assert.True(IsConnected(d), $"Floor {d.FloorNumber} has disconnected rooms");
        }
    }

    [Fact]
    public void DifficultyRampsUpWithFloor()
    {
        var d1 = RogueRun.DifficultyFor(1);
        var d20 = RogueRun.DifficultyFor(20);
        Assert.True(d20.MinRooms > d1.MinRooms);
        Assert.True(d20.BaseKeys > d1.BaseKeys);
    }

    // ------------------------------------------------------------------

    static string GridSignature(GeneratedDungeon d)
    {
        var sb = new System.Text.StringBuilder();
        for (int y = 0; y < d.Height; y++)
            for (int x = 0; x < d.Width; x++)
                sb.Append(d.Grid[x, y] == null ? '.' : (char)('A' + (d.Grid[x, y]!.TemplateRoomIndex % 26)));
        return sb.ToString();
    }

    static bool IsConnected(GeneratedDungeon d)
    {
        var start = d.Rooms().FirstOrDefault();
        if (start == null) return true;

        var seen = new HashSet<(int, int)>();
        var stack = new Stack<(int x, int y)>();
        stack.Push((start.X, start.Y));

        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            if (!seen.Add((x, y))) continue;
            var room = d.Grid[x, y];
            if (room == null) continue;

            if (room.DoorNorth && y > 0) stack.Push((x, y - 1));
            if (room.DoorSouth && y < d.Height - 1) stack.Push((x, y + 1));
            if (room.DoorEast && x < d.Width - 1) stack.Push((x + 1, y));
            if (room.DoorWest && x > 0) stack.Push((x - 1, y));
        }

        return seen.Count == d.Rooms().Count();
    }
}
