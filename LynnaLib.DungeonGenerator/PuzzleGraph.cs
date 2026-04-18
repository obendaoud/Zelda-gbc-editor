namespace LynnaLib.DungeonGenerator;

public enum PuzzleNodeType
{
    Start,
    Filler,
    SmallKey,
    LockedDoor,    // unlocked by a SmallKey
    Switch,        // activates a SwitchLock
    SwitchLock,    // opened by a Switch
    BossKey,       // "big key"
    BossDoor,      // opened by a BossKey
    Boss,
    Treasure,
}

public class PuzzleNode
{
    public int Id { get; set; }
    public PuzzleNodeType Type { get; set; }

    /// <summary>
    /// For a LockedDoor -&gt; its SmallKey. For a SwitchLock -&gt; its Switch.
    /// For a BossDoor -&gt; its BossKey. Null otherwise.
    /// </summary>
    public int? PairedId { get; set; }

    /// <summary>Grid position assigned by the generator. (-1,-1) if not yet placed.</summary>
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
}

/// <summary>
/// Directed puzzle dependency graph. Edges capture "must-be-reached-before"
/// ordering so that the layout assigner can topo-walk and place keys before
/// their locks, switches before their gates, etc.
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

    /// <summary>
    /// Topological order of nodes: a node appears after every dependency
    /// that points into it. Cycles throw.
    /// </summary>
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

/// <summary>
/// Builds a linear-with-branches key/lock/switch/boss chain. The main spine is
/// Start -&gt; (Key -&gt; Lock)* -&gt; (Switch -&gt; SwitchLock)* -&gt; BossKey -&gt; BossDoor -&gt; Boss.
/// Treasure rooms hang off the spine as optional side-branches.
/// </summary>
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
        int cursorId = start.Id;

        for (int i = 0; i < cfg.SmallKeys; i++)
        {
            var key = g.Add(PuzzleNodeType.SmallKey);
            var door = g.Add(PuzzleNodeType.LockedDoor, pairedId: key.Id);
            g.Edges.Add((cursorId, key.Id));
            g.Edges.Add((key.Id, door.Id));
            cursorId = door.Id;
        }

        for (int i = 0; i < cfg.SwitchPuzzles; i++)
        {
            var sw = g.Add(PuzzleNodeType.Switch);
            var gate = g.Add(PuzzleNodeType.SwitchLock, pairedId: sw.Id);
            g.Edges.Add((cursorId, sw.Id));
            g.Edges.Add((sw.Id, gate.Id));
            cursorId = gate.Id;
        }

        // Treasures as side branches hanging off a random earlier node (but
        // always reachable from Start).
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
            g.Edges.Add((cursorId, bossKey.Id));
            g.Edges.Add((bossKey.Id, bossDoor.Id));
            g.Edges.Add((bossDoor.Id, boss.Id));
        }

        return g;
    }

    /// <summary>
    /// Sensible defaults from an archetype: vanilla key count, a pinch of
    /// switch puzzles, treasures scaled to chest count.
    /// </summary>
    public static Config FromArchetype(DungeonArchetype a) => new()
    {
        SmallKeys = Math.Max(1, a.KeyRoomCount),
        SwitchPuzzles = Math.Clamp(a.UsedRoomCount / 8, 0, 3),
        Treasures = Math.Max(1, a.ChestRoomCount),
        IncludeBoss = a.BossRoomCount > 0,
    };
}
