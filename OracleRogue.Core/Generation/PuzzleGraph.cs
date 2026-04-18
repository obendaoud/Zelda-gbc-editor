namespace OracleRogue.Core.Generation;

public enum PuzzleNodeType
{
    Start,
    Filler,
    SmallKey,
    LockedDoor,
    Switch,
    SwitchLock,
    BossKey,
    BossDoor,
    Boss,
    Treasure,
}

public class PuzzleNode
{
    public int Id { get; set; }
    public PuzzleNodeType Type { get; set; }
    public int? PairedId { get; set; }
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
}

/// <summary>
/// Directed puzzle dependency graph. Edges are "must-reach-before":
/// a key before its lock, a switch before its gate, the boss key before
/// the boss door.
/// </summary>
public class PuzzleGraph
{
    public List<PuzzleNode> Nodes { get; } = new();
    public List<(int from, int to)> Edges { get; } = new();

    public PuzzleNode Add(PuzzleNodeType type, int? pairedId = null)
    {
        var node = new PuzzleNode
        {
            Id = Nodes.Count,
            Type = type,
            PairedId = pairedId,
        };
        Nodes.Add(node);
        return node;
    }

    public IEnumerable<PuzzleNode> TopologicalOrder()
    {
        var incoming = Nodes.ToDictionary(n => n.Id, _ => 0);
        foreach (var (_, to) in Edges)
            incoming[to]++;

        var ready = new Queue<int>(incoming.Where(kv => kv.Value == 0).Select(kv => kv.Key));
        int emitted = 0;

        while (ready.Count > 0)
        {
            int id = ready.Dequeue();
            yield return Nodes[id];
            emitted++;

            foreach (var (from, to) in Edges)
            {
                if (from != id) continue;
                if (--incoming[to] == 0)
                    ready.Enqueue(to);
            }
        }

        if (emitted != Nodes.Count)
            throw new InvalidOperationException("Puzzle graph has a cycle.");
    }
}

public static class PuzzleGraphBuilder
{
    public class Config
    {
        public int SmallKeys { get; set; } = 2;
        public int SwitchPuzzles { get; set; } = 1;
        public int Treasures { get; set; } = 2;
        public bool IncludeBoss { get; set; } = true;
    }

    public static PuzzleGraph Build(Random rng, Config cfg)
    {
        var g = new PuzzleGraph();
        var start = g.Add(PuzzleNodeType.Start);
        int cursor = start.Id;

        for (int i = 0; i < cfg.SmallKeys; i++)
        {
            var key = g.Add(PuzzleNodeType.SmallKey);
            var door = g.Add(PuzzleNodeType.LockedDoor, pairedId: key.Id);
            g.Edges.Add((cursor, key.Id));
            g.Edges.Add((key.Id, door.Id));
            cursor = door.Id;
        }

        for (int i = 0; i < cfg.SwitchPuzzles; i++)
        {
            var sw = g.Add(PuzzleNodeType.Switch);
            var gate = g.Add(PuzzleNodeType.SwitchLock, pairedId: sw.Id);
            g.Edges.Add((cursor, sw.Id));
            g.Edges.Add((sw.Id, gate.Id));
            cursor = gate.Id;
        }

        var spineSoFar = g.Nodes.Select(n => n.Id).ToList();
        for (int i = 0; i < cfg.Treasures; i++)
        {
            var treasure = g.Add(PuzzleNodeType.Treasure);
            int parent = spineSoFar[rng.Next(spineSoFar.Count)];
            g.Edges.Add((parent, treasure.Id));
        }

        if (cfg.IncludeBoss)
        {
            var bossKey = g.Add(PuzzleNodeType.BossKey);
            var bossDoor = g.Add(PuzzleNodeType.BossDoor, pairedId: bossKey.Id);
            var boss = g.Add(PuzzleNodeType.Boss);
            g.Edges.Add((cursor, bossKey.Id));
            g.Edges.Add((bossKey.Id, bossDoor.Id));
            g.Edges.Add((bossDoor.Id, boss.Id));
        }

        return g;
    }
}
