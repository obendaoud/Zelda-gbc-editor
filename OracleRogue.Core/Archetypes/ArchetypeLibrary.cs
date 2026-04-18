using System.Text.Json;
using System.Text.Json.Serialization;

namespace OracleRogue.Core.Archetypes;

/// <summary>
/// JSON-serializable statistical fingerprint of vanilla Oracle dungeons.
/// Produced once by the Extractor tool (which depends on LynnaLib) and
/// consumed at runtime by the game to seed procedural generation. The
/// game itself never touches LynnaLib — it just reads this JSON.
/// </summary>
public class ArchetypeLibrary
{
    public string Game { get; set; } = "";
    public List<DungeonArchetype> Dungeons { get; set; } = new();

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static ArchetypeLibrary Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<ArchetypeLibrary>(stream, JsonOpts)
            ?? throw new InvalidDataException($"Empty archetype file: {path}");
    }

    public void Save(string path)
    {
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonOpts);
    }
}

public class DungeonArchetype
{
    public int Index { get; set; }
    public int MainGroup { get; set; }
    public int NumFloors { get; set; }
    public int UsedRoomCount { get; set; }
    public int KeyRoomCount { get; set; }
    public int ChestRoomCount { get; set; }
    public int BossRoomCount { get; set; }
    public int DarkRoomCount { get; set; }
    public int? BossDistanceFromEntrance { get; set; }
    public List<FloorArchetype> Floors { get; set; } = new();
}

public class FloorArchetype
{
    public int Level { get; set; }

    /// <summary>Flat 64-element array (y*8 + x) of low-byte room indices.</summary>
    public int[] RoomGrid { get; set; } = new int[64];

    public List<RoomArchetype> Rooms { get; set; } = new();
}

public class RoomArchetype
{
    public int X { get; set; }
    public int Y { get; set; }
    public int RoomIndex { get; set; }
    public byte DungeonFlags { get; set; }
    public bool IsBoss { get; set; }
    public bool IsKey { get; set; }
    public bool IsChest { get; set; }
    public bool IsDark { get; set; }
    public bool DoorUp { get; set; }
    public bool DoorRight { get; set; }
    public bool DoorDown { get; set; }
    public bool DoorLeft { get; set; }
    public int? TreasureID { get; set; }
    public int WarpCount { get; set; }
}
