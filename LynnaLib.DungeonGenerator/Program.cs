using LynnaLib;

namespace LynnaLib.DungeonGenerator;

internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        return args[0] switch
        {
            "analyze" => RunAnalyze(args.AsSpan(1)),
            "generate" => RunGenerate(args.AsSpan(1)),
            _ => Unknown(args[0]),
        };
    }

    static int Unknown(string cmd)
    {
        Console.Error.WriteLine($"Unknown command '{cmd}'.");
        PrintUsage();
        return 1;
    }

    static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  analyze  <disasm-path> <ages|seasons> <output.json>");
        Console.Error.WriteLine("  generate <disasm-path> <ages|seasons> <dungeon-index> [seed] [archetype-json] [room-count]");
    }

    // --------------------------------------------------------------
    // analyze
    // --------------------------------------------------------------

    static int RunAnalyze(ReadOnlySpan<string> args)
    {
        if (args.Length < 3)
        {
            PrintUsage();
            return 1;
        }

        string disasmPath = args[0];
        if (!Enum.TryParse<Game>(args[1], ignoreCase: true, out var game))
        {
            Console.Error.WriteLine($"Unknown game '{args[1]}'. Expected 'ages' or 'seasons'.");
            return 1;
        }
        string outputPath = args[2];

        var project = LoadProject(disasmPath, game);
        var library = new DungeonAnalyzer(project).Analyze();
        library.Save(outputPath);

        Console.WriteLine(
            $"Analyzed {library.Dungeons.Count} dungeons from {game}, wrote {outputPath}.");
        return 0;
    }

    // --------------------------------------------------------------
    // generate
    // --------------------------------------------------------------

    static int RunGenerate(ReadOnlySpan<string> args)
    {
        if (args.Length < 3)
        {
            PrintUsage();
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
        ArchetypeLibrary? library = args.Length > 4 ? ArchetypeLibrary.Load(args[4]) : null;
        int? roomCount = args.Length > 5 ? int.Parse(args[5]) : null;

        var project = LoadProject(disasmPath, game);

        // Placeholder pool: the caller is expected to curate this. Low-byte ids
        // 0x00..0x3f are usually valid but may include blank template rooms.
        var roomPool = Enumerable.Range(0, 0x40).ToList();

        var generator = new DungeonGenerator(project, seed, library);
        generator.Generate(dungeonIndex, roomPool, roomCount);

        project.Save();

        Console.WriteLine(
            $"Generated dungeon {dungeonIndex} ({game}) seed={seed} archetype={(library == null ? "none" : "yes")}.");

        if (generator.LastPlan is { } plan)
            PrintPlan(plan);

        return 0;
    }

    static void PrintPlan(GenerationPlan plan)
    {
        Console.WriteLine();
        Console.WriteLine($"Puzzle plan (archetype={plan.ArchetypeIndex?.ToString() ?? "none"}):");
        foreach (var node in plan.Graph.Nodes)
        {
            string pos = node.X >= 0 ? $"({node.X},{node.Y})" : "(unplaced)";
            string pair = node.PairedId is int p ? $" -> pairs with #{p}" : "";
            Console.WriteLine($"  #{node.Id,2} {node.Type,-11} {pos}{pair}");
        }
    }

    // --------------------------------------------------------------
    // Shared
    // --------------------------------------------------------------

    static Project LoadProject(string disasmPath, Game game)
    {
        var config = ProjectConfig.Load(disasmPath);
        return new Project(disasmPath, game, config);
    }
}
