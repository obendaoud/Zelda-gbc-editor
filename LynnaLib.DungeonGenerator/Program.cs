using LynnaLib;

namespace LynnaLib.DungeonGenerator;

internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine(
                "Usage: LynnaLib.DungeonGenerator <disasm-path> <ages|seasons> <dungeon-index> [seed] [room-count]");
            return 1;
        }

        string disasmPath = args[0];
        if (!Enum.TryParse<Game>(args[1], ignoreCase: true, out var game))
        {
            Console.Error.WriteLine($"Unknown game '{args[1]}'. Expected 'ages' or 'seasons'.");
            return 1;
        }

        int dungeonIndex = int.Parse(args[2]);
        int seed = args.Length > 3 ? int.Parse(args[3]) : Environment.TickCount;
        int roomCount = args.Length > 4 ? int.Parse(args[4]) : 16;

        var config = ProjectConfig.Load(disasmPath);
        var project = new Project(disasmPath, game, config);

        // Placeholder pool: low byte room ids 0x00..0x3f. Real callers should
        // supply a curated list of template rooms (with tiles/objects already
        // authored) rather than arbitrary indices.
        var roomPool = Enumerable.Range(0, 0x40).ToList();

        var generator = new DungeonGenerator(project, seed);
        generator.Generate(dungeonIndex, roomPool, roomCount);

        project.Save();

        Console.WriteLine(
            $"Generated dungeon {dungeonIndex} ({game}) with seed {seed}, {roomCount} rooms.");
        return 0;
    }
}
