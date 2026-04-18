using System.Text.Json;
using System.Text.Json.Serialization;

namespace LynnaLib.DungeonGenerator;

/// <summary>
/// JSON-serializable statistical fingerprint of the dungeons that ship with
/// Oracle of Seasons / Ages. The generator samples from this library to
/// reproduce the feel of vanilla dungeons (floor count, used-room density,
/// key/chest/boss placement, door patterns).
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
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ArchetypeLibrary>(json, JsonOpts)
            ?? throw new InvalidDataException($"Empty archetype file: {path}");
    }

    public void Save(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOpts));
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

    /// <summary>Manhattan distance from the entrance (first warp-in) to the boss room, if any.</summary>
    public int? BossDistanceFromEntrance { get; set; }

    public List<FloorArchetype> Floors { get; set; } = new();
}

public class FloorArchetype
{
    public int Level { get; set; }

    /// <summary>Flat 64-element array (y * 8 + x) of low-byte room indices.</summary>
    public int[] RoomGrid { get; set; } = new int[64];

    public List<RoomArchetype> Rooms { get; set; } = new();
}

public class RoomArchetype
{
    public int X { get; set; }
    public int Y { get; set; }
    public int RoomIndex { get; set; } // full 12-bit id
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
