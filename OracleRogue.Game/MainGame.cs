using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OracleRogue.Core.Gameplay;
using OracleRogue.Core.Generation;

namespace OracleRogue.Game;

/// <summary>
/// Minimal MonoGame host. Renders the current floor's room grid as coloured
/// blocks and advances to the next floor when the player presses Space.
/// Intentionally primitive: this is the scaffolding that proves the Core
/// library is wired correctly. Real rendering, player, enemies etc. come
/// in follow-up passes.
/// </summary>
public class MainGame : Microsoft.Xna.Framework.Game
{
    readonly GraphicsDeviceManager graphics;
    SpriteBatch spriteBatch = null!;
    Texture2D pixel = null!;

    RogueRun run = null!;
    GeneratedDungeon currentFloor = null!;

    KeyboardState previousKb;

    const int TileSize = 64;
    const int GridMargin = 16;

    public MainGame()
    {
        graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 8 * TileSize + GridMargin * 2,
            PreferredBackBufferHeight = 8 * TileSize + GridMargin * 2,
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        run = new RogueRun(masterSeed: Environment.TickCount);
        currentFloor = run.Advance();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        pixel = new Texture2D(GraphicsDevice, 1, 1);
        pixel.SetData(new[] { Color.White });
    }

    protected override void Update(GameTime gameTime)
    {
        var kb = Keyboard.GetState();
        if (kb.IsKeyDown(Keys.Escape))
            Exit();
        if (kb.IsKeyDown(Keys.Space) && previousKb.IsKeyUp(Keys.Space))
            currentFloor = run.Advance();
        previousKb = kb;

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(18, 18, 24));

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        for (int y = 0; y < currentFloor.Height; y++)
        {
            for (int x = 0; x < currentFloor.Width; x++)
            {
                var room = currentFloor.Grid[x, y];
                if (room == null) continue;

                var rect = new Rectangle(
                    GridMargin + x * TileSize,
                    GridMargin + y * TileSize,
                    TileSize - 2,
                    TileSize - 2);

                spriteBatch.Draw(pixel, rect, ColorFor(room.Role));
            }
        }

        spriteBatch.End();
        base.Draw(gameTime);
    }

    static Color ColorFor(RoomRole role) => role switch
    {
        RoomRole.Entrance => new Color(80, 200, 120),
        RoomRole.SmallKey => new Color(240, 200, 80),
        RoomRole.LockedDoor => new Color(140, 100, 40),
        RoomRole.Switch => new Color(100, 180, 240),
        RoomRole.SwitchLock => new Color(60, 120, 180),
        RoomRole.BossKey => new Color(240, 140, 60),
        RoomRole.BossDoor => new Color(140, 60, 60),
        RoomRole.Boss => new Color(220, 40, 40),
        RoomRole.Treasure => new Color(220, 180, 240),
        _ => new Color(80, 80, 100),
    };
}
