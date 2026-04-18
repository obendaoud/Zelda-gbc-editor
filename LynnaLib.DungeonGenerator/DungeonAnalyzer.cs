using LynnaLib;

namespace LynnaLib.DungeonGenerator;

/// <summary>
/// Scans every dungeon in a loaded Oracle project and produces an
/// <see cref="ArchetypeLibrary"/> capturing layout and puzzle statistics.
/// </summary>
public class DungeonAnalyzer
{
    readonly Project project;

    public DungeonAnalyzer(Project project)
    {
        this.project = project;
    }

    public ArchetypeLibrary Analyze()
    {
        var lib = new ArchetypeLibrary { Game = project.GameString };

        for (int i = 0; i < project.NumDungeons; i++)
        {
            Dungeon d = project.GetDungeon(i);
            lib.Dungeons.Add(BuildDungeon(d));
        }

        return lib;
    }

    static DungeonArchetype BuildDungeon(Dungeon d)
    {
        var arch = new DungeonArchetype
        {
            Index = d.Index,
            MainGroup = d.MainGroup,
            NumFloors = d.NumFloors,
        };

        int floorIndex = 0;
        (int x, int y, int level)? bossPos = null;
        (int x, int y, int level)? entrancePos = null;

        foreach (var floor in d.FloorPlans)
        {
            var fArch = new FloorArchetype { Level = floorIndex };

            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    Room room = floor.GetRoom(x, y);
                    int lowByte = room.Index & 0xff;
                    fArch.RoomGrid[y * 8 + x] = lowByte;

                    // Skip rooms we consider "blank" for aggregated stats, but still keep the grid.
                    if (lowByte == 0)
                        continue;

                    var rArch = ExtractRoom(room, x, y);
                    fArch.Rooms.Add(rArch);

                    arch.UsedRoomCount++;
                    if (rArch.IsKey) arch.KeyRoomCount++;
                    if (rArch.IsChest) arch.ChestRoomCount++;
                    if (rArch.IsBoss) { arch.BossRoomCount++; bossPos ??= (x, y, floorIndex); }
                    if (rArch.IsDark) arch.DarkRoomCount++;

                    if (entrancePos == null && HasIncomingWarp(room))
                        entrancePos = (x, y, floorIndex);
                }
            }

            arch.Floors.Add(fArch);
            floorIndex++;
        }

        if (bossPos is { } b && entrancePos is { } e)
            arch.BossDistanceFromEntrance = Math.Abs(b.x - e.x) + Math.Abs(b.y - e.y) + Math.Abs(b.level - e.level) * 8;

        return arch;
    }

    static RoomArchetype ExtractRoom(Room room, int x, int y)
    {
        var r = new RoomArchetype
        {
            X = x,
            Y = y,
            RoomIndex = room.Index,
        };

        try
        {
            r.DungeonFlags = room.DungeonFlags;
            r.IsBoss = room.DungeonFlagBoss;
            r.IsKey = room.DungeonFlagKey;
            r.IsChest = room.DungeonFlagChest;
            r.IsDark = room.DungeonFlagDark;
            r.DoorUp = room.DungeonFlagUp;
            r.DoorRight = room.DungeonFlagRight;
            r.DoorDown = room.DungeonFlagDown;
            r.DoorLeft = room.DungeonFlagLeft;
        }
        catch
        {
            // Rooms outside groups 4-7 don't expose dungeon flags; leave defaults.
        }

        Chest? chest = room.Chest;
        if (chest != null)
            r.TreasureID = chest.TreasureID;

        WarpGroup warps = room.GetWarpGroup();
        r.WarpCount = warps.Count;

        return r;
    }

    /// <summary>
    /// Heuristic: a room has an "incoming" warp if at least one warp source
    /// exists inside it. The dungeon entrance is typically the first such
    /// room encountered in row-major order on the lowest floor.
    /// </summary>
    static bool HasIncomingWarp(Room room)
    {
        try
        {
            return room.GetWarpGroup().Count > 0;
        }
        catch
        {
            return false;
        }
    }
}
