using LynnaLib;
using OracleRogue.Core.Archetypes;

namespace OracleRogue.Extractor;

internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: OracleRogue.Extractor <disasm-path> <ages|seasons> <output.json>");
            return 1;
        }

        string disasmPath = args[0];
        if (!Enum.TryParse<Game>(args[1], ignoreCase: true, out var game))
        {
            Console.Error.WriteLine($"Unknown game '{args[1]}'. Expected 'ages' or 'seasons'.");
            return 1;
        }
        string outputPath = args[2];

        var config = ProjectConfig.Load(disasmPath);
        var project = new Project(disasmPath, game, config);

        var library = new LynnaArchetypeExtractor(project).Extract();
        library.Save(outputPath);

        Console.WriteLine(
            $"Extracted {library.Dungeons.Count} {game} dungeons -> {outputPath}");
        return 0;
    }
}
