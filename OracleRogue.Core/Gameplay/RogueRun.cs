using OracleRogue.Core.Archetypes;
using OracleRogue.Core.Generation;

namespace OracleRogue.Core.Gameplay;

/// <summary>
/// Endless-run state. Holds the master seed plus a per-floor counter;
/// each <see cref="Advance"/> returns a brand new <see cref="GeneratedDungeon"/>
/// with difficulty scaled by the current floor. A full run is reproducible
/// from its seed alone, which is what we want for daily challenges and
/// leaderboard replays.
/// </summary>
public class RogueRun
{
    readonly int masterSeed;
    readonly DungeonGenerator generator;

    public int CurrentFloor { get; private set; }

    public RogueRun(int masterSeed, ArchetypeLibrary? library = null)
    {
        this.masterSeed = masterSeed;
        this.generator = new DungeonGenerator(library);
        this.CurrentFloor = 0;
    }

    public GeneratedDungeon Advance()
    {
        CurrentFloor++;
        int floorSeed = FloorSeed(masterSeed, CurrentFloor);
        return generator.Generate(floorSeed, DifficultyFor(CurrentFloor), CurrentFloor);
    }

    /// <summary>Splitmix-style mix of master seed + floor so adjacent floors don't share low bits.</summary>
    static int FloorSeed(int master, int floor)
    {
        unchecked
        {
            uint z = (uint)master + (uint)(0x9E3779B1 * floor);
            z = (z ^ (z >> 15)) * 0x85EBCA6B;
            z = (z ^ (z >> 13)) * 0xC2B2AE35;
            z ^= z >> 16;
            return (int)z;
        }
    }

    /// <summary>
    /// Difficulty curve. Keys and switches ramp sublinearly so floor 50 is
    /// tough but still solvable; room count saturates at 48 to leave breathing
    /// room on the 8x8 grid.
    /// </summary>
    public static Difficulty DifficultyFor(int floor)
    {
        int rooms = Math.Min(12 + floor, 48);
        int keys = 1 + floor / 3;
        int switches = Math.Min(floor / 5, 3);
        int treasures = 1 + floor / 4;
        return new Difficulty(rooms, keys, treasures, switches);
    }
}
