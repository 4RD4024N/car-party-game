using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>Dev Mutfak: a giant chocolate bar on a counter; every 15 s the oven melts a row or column. Models: ArtSource/Maps/_build/SpleefKitchenModels.py (tray, board, counter, tiles, window: SpleefGiantKitchen.py), moving parts: <see cref="SpleefKitchenRig"/></summary>
        sealed class GiantKitchenMap : HeatLineMap
        {
            // soft at the top: a little slip, a soft hold on the tyres, brown tracks and flakes
            public override string Ground => "Chocolate";
            public override float SquareCell => 6.5f;
            const string Square = "SpleefKitchenCell", Nuts = "SpleefKitchenNuts",
                Sprinkles = "SpleefKitchenSprinkles";
            const float NutShare = 0.07f, SprinkleShare = 0.07f;

            // heights from the floor's top: the kill plane is at -8
            const float TrayTop = -10f, CounterTop = -34f, RoomFloor = -334f, Ceiling = 480f;
            const float OvenGap = 34f;
            const float PinYaw = 12f;

            // sizes as the build script reports them (x, height, z)
            static readonly Vector3 SquareSize = new(6.42f, 1f, 6.42f);
            // the oven door's window from the oven's foot, and its width and height
            static readonly Vector3 OvenWindow = new(0f, 52f, -61f);
            static readonly Vector2 OvenGlass = new(128f, 56f);
            const float PotHeight = 62f;
            static readonly Vector3 WindowSize = new(464f, 392f, 50f);

            static readonly Color Milk = new(0.3f, 0.16f, 0.085f), MilkB = new(0.27f, 0.14f, 0.075f);
            static readonly Color Steel = new(0.71f, 0.74f, 0.77f), Wood = new(0.69f, 0.48f, 0.27f), Biscuit = new(0.77f, 0.55f, 0.33f);
            static readonly Color Stone = new(0.82f, 0.81f, 0.78f), Paint = new(0.93f, 0.87f, 0.74f), CeilingWhite = new(0.95f, 0.93f, 0.88f);
            static readonly Color FloorTile = new(0.55f, 0.36f, 0.26f), TileWhite = new(0.95f, 0.95f, 0.93f);

            // the map's own shaders (Resources/Shaders/SpleefKitchen*): without one the palette stays
            const string ChocolateShader = "CarParty/Spleef Kitchen Chocolate", WareShader = "CarParty/Spleef Kitchen Ware",
                GlazeShader = "CarParty/Spleef Kitchen Glaze", CounterShader = "CarParty/Spleef Kitchen Counter", WoodShader = "CarParty/Spleef Kitchen Wood";
            static readonly int GridId = Shader.PropertyToID("_Grid"), MeltZId = Shader.PropertyToID("_MeltZ"),
                CrinkleId = Shader.PropertyToID("_Crinkle"), GrainDirId = Shader.PropertyToID("_GrainDir"), FleckId = Shader.PropertyToID("_Fleck"),
                PolishId = Shader.PropertyToID("_Polish"), GlazeId = Shader.PropertyToID("_Glaze"), PaintId = Shader.PropertyToID("_Paint"),
                WaveId = Shader.PropertyToID("_Wave");
            Material glaze, trayLook, counterLook, tileLook, boardLook, pinLook;


            public override string TipKey => "mode.spleef.tip.kitchen";
            protected override string HeatKey => "hud.spleef.heat";
            protected override string HeatSubKey => "hud.spleef.heat.sub";

            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Milk : MilkB;

            // chocolate on the squares: its pattern follows each square's place on the grid, the oven's side of the floor is softer
            public override Material CellLook
            {
                get
                {
                    var look = Look(ChocolateShader, "SpleefKitchenChocolate");
                    if (!look) return null;
                    look.SetVector(GridId, new Vector4(Mode.center.x - Mode.Half, Mode.center.z - Mode.Half, Mode.CellPitch, 0f));
                    look.SetFloat(MeltZId, Mode.center.z + Mode.Half);
                    return look;
                }
            }

            // a chocolate square in place of the plain cell; a few with nuts or sprinkles
            public override void DressCell(GameObject cell, int x, int z)
            {
                if (!ArenaKit.HasModel(Square)) return;
                var turn = Quaternion.Euler(0f, 90f * (int)(Mode.Hash(z, x) * 4f), 0f);
                var piece = Mode.Prop(Mode.root, "Square", cell.transform.position, SquareSize, Milk, turn, Square);
                piece.transform.SetParent(cell.transform, true);
                Wear(piece, CellLook);
                cell.GetComponent<Renderer>().enabled = false;

                float extra = Mode.Hash(x + 11, z + 7);
                string key = extra < NutShare ? Nuts : extra < NutShare + SprinkleShare ? Sprinkles : null;
                if (key == null) return;
                var topping = ArenaKit.Place(Mode.root, key, cell.transform.position + Vector3.up * 0.5f, turn);
                if (!topping) return;
                Wear(topping, Look(GlazeShader, "SpleefKitchenGlaze"));
                topping.transform.SetParent(cell.transform, true);
            }

            Vector3 At(float x, float y, float z) => Mode.center + new Vector3(x, y, z);

            // looks only, no shadow: walls and ceiling must not darken the room
            void Span(Transform s, string name, float x0, float x1, float y0, float y1, float z0, float z1, Color color)
            {
                var wall = Mode.Prop(s, name, At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), color,
                    shadows: false);
                // plain painted plaster: the arena's own surface streaks were as big as cars on a wall this size
                var look = Look(GlazeShader, "SpleefKitchenWall" + ColorUtility.ToHtmlStringRGB(color));
                if (!look) return;
                look.SetFloat("_Plain", 1f);
                look.SetColor("_BaseColor", color);
                wall.GetComponent<Renderer>().sharedMaterial = look;
            }

            // a model at its own size times scale, standing on the point, its front turned from north by yaw
            GameObject Stand(Transform s, string key, Vector3 foot, float yaw = 0f, float scale = 1f, bool shadows = true)
            {
                var go = ArenaKit.Place(s, key, Mode.center + foot, Quaternion.Euler(0f, yaw, 0f));
                if (!go) return null;
                go.transform.localScale = Vector3.one * scale;
                Wear(go, glaze);
                if (!shadows)
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }

            public override void BuildScenery()
            {
                var s = Mode.Scenery("Kitchen");
                float half = Mode.Half;
                Looks();
                float north = half + 200f, east = half + 300f, west = -(half + 520f), south = -(half + 700f);

                UnderFloor(s, half);
                Room(s, half, north, east, west, south);

                Vector3 oven = new(0f, CounterTop, half + OvenGap + 62f);
                Stand(s, "SpleefKitchenOven", oven, 180f);

                Vector3 pot = new(half + 100f, CounterTop, -10f);
                OnCounter(s, half, pot);
                Stand(s, "SpleefKitchenFridge", new Vector3(west + 130f, RoomFloor, north - 190f), 90f, 1f, false);
                Daylight(s, east);

                rig = new GameObject("KitchenRig").AddComponent<SpleefKitchenRig>();
                rig.transform.SetParent(s, false);
                rig.Build(Mode, Mode.CellPitch, HeatLabel, HeatWarning, Mode.center + oven + OvenWindow, OvenGlass, Mode.center + pot + Vector3.up * (PotHeight + 2f));
                rig.Heats(glaze, CellLook);

                // daylight from the window in the east wall
                Mode.Air(new Vector3(40f, -80f, 0f), new Color(1f, 0.93f, 0.8f), 1.35f, new Color(0.93f, 0.87f, 0.76f), 0.0011f,
                    new Color(0.86f, 0.84f, 0.78f), new Color(0.78f, 0.76f, 0.72f), new Color(0.74f, 0.66f, 0.56f), new Color(0.52f, 0.42f, 0.34f), 1f);
                var air = Mode.root.GetComponentInChildren<DriftAtmosphere>();
                if (air) air.Sky(SkyStyle.Indoor);
            }

            // baking tray on a butcher block, biscuit sticks from the tray to the squares: thin, so a hole shows no ledge to land on
            // the scenery's looks, set up for this build (the materials are kept between rounds)
            void Looks()
            {
                glaze = Look(GlazeShader, "SpleefKitchenGlaze");
                trayLook = Look(WareShader, "SpleefKitchenTray");
                if (trayLook) trayLook.SetFloat(CrinkleId, 1f);
                counterLook = Look(CounterShader, "SpleefKitchenCounter");
                tileLook = Look(CounterShader, "SpleefKitchenTiles");
                if (tileLook)
                {
                    tileLook.SetFloat(FleckId, 0f);
                    tileLook.SetFloat(PolishId, 0.2f);
                    tileLook.SetFloat(GlazeId, 0.5f);      // satin, not mirror glaze (ART_DIRECTION 0.3-0.5)
                    tileLook.SetFloat(PaintId, 0.45f);
                    tileLook.SetFloat(WaveId, 0f);
                }
                boardLook = Look(WoodShader, "SpleefKitchenBoard");
                if (boardLook) boardLook.SetVector(GrainDirId, new Vector4(0f, 0f, 1f, 0f));
                pinLook = Look(WoodShader, "SpleefKitchenPin");
                if (pinLook) pinLook.SetVector(GrainDirId, Quaternion.Euler(0f, PinYaw, 0f) * Vector3.right);
            }

            void UnderFloor(Transform s, float half)
            {
                float wide = half * 2f;
                var melted = Look(ChocolateShader, "SpleefKitchenMelted");
                var pool = Mode.Prop(s, "MeltedChocolate", At(0f, TrayTop + 0.3f, 0f), new Vector3(wide + 13f, 0.4f, wide + 13f), Milk, shadows: false);
                if (melted)
                {
                    melted.SetFloat("_Pool", 1f);
                    pool.GetComponent<Renderer>().sharedMaterial = melted;
                }
                Wear(Mode.Prop(s, "Tray", At(0f, TrayTop - 3f, 0f), new Vector3(wide + 20f, 6f, wide + 20f), Steel, art: "SpleefKitchenTray"), trayLook);
                Wear(Mode.Prop(s, "Board", At(0f, CounterTop + 9f, 0f), new Vector3((wide + 44f) * 264.6f / 264f, 18f, wide + 44f), Wood,
                    art: "SpleefKitchenBoard"), boardLook);
                const float Foot = TrayTop - 4.9f, Head = -1.05f;
                for (int z = 2; z < Mode.ArenaSide; z += 4)
                for (int x = 2; x < Mode.ArenaSide; x += 4)
                {
                    Vector3 over = Mode.CellCenter(Mode.CellIndex(x, z));
                    ArenaKit.Cylinder(s, "Stick", new Vector3(over.x, Mode.center.y + (Foot + Head) * 0.5f, over.z), 2.2f, Head - Foot, Biscuit);
                }
            }

            void Room(Transform s, float half, float north, float east, float west, float south)
            {
                float counterWest = -(half + 190f), counterSouth = -(half + 200f);
                Wear(Mode.Prop(s, "Counter", At((east + counterWest) * 0.5f, CounterTop - 150f, (north + counterSouth) * 0.5f),
                    new Vector3(east - counterWest, 300f, north - counterSouth), Stone, art: "SpleefKitchenCounter"), counterLook);

                // past each other's ends: no coplanar faces
                Span(s, "WallNorth", west - 20f, east + 20f, RoomFloor - 20f, Ceiling + 20f, north, north + 20f, Paint);
                Span(s, "WallSouth", west - 20f, east + 20f, RoomFloor - 20f, Ceiling + 20f, south - 20f, south, Paint);
                Span(s, "WallEast", east, east + 20f, RoomFloor - 20f, Ceiling + 20f, south, north, Paint);
                Span(s, "WallWest", west - 20f, west, RoomFloor - 20f, Ceiling + 20f, south, north, Paint);
                Span(s, "Ceiling", west, east, Ceiling, Ceiling + 20f, south, north, CeilingWhite);
                Span(s, "RoomFloor", west, east, RoomFloor - 20f, RoomFloor, south, north, FloorTile);

                // two rows of tiles over the counter, the upper one half a panel along
                int panels = Mathf.CeilToInt((east - west) / 256f) + 1;
                for (int row = 0; row < 2; row++)
                for (int i = 0; i < panels; i++)
                    Wear(Mode.Prop(s, "Tiles", At(east - (row == 0 ? 128f : 0f) - i * 256f, CounterTop + 64f + row * 128f, north - 3.05f),
                        new Vector3(256f, 128f, 6f), TileWhite, art: "SpleefKitchenTiles", shadows: false), tileLook);

                // cupboards over the back of the counter, open shelves on the two far walls
                float run = east - counterWest;
                int doors = Mathf.FloorToInt(run / 250f);
                for (int i = 0; i < doors; i++)
                    Stand(s, "SpleefKitchenCupboard", new Vector3(counterWest + (i + 0.5f) * run / doors, 158f, north - 52f), 180f, 1f, false);
                for (int i = 0; i < 2; i++)
                    Stand(s, "SpleefKitchenShelf", new Vector3(west + 62f, 20f, -190f + i * 520f - half), 90f, 1.55f, false);
                for (int i = 0; i < 3; i++)
                    Stand(s, "SpleefKitchenShelf", new Vector3(-420f + i * 520f, 20f, south + 62f), 0f, 1.55f, false);
            }

            void OnCounter(Transform s, float half, Vector3 pot)
            {
                // west: the mixer at work; east: the pan of melted chocolate
                Vector3 mixer = new(-(half + 82f), CounterTop, 0f);
                Stand(s, "SpleefKitchenMixer", mixer, 90f, 0.82f);
                Stand(s, "SpleefKitchenPot", pot);
                // by the oven
                Stand(s, "SpleefKitchenJar", new Vector3(-(half + 84f), CounterTop, half + 74f), 0f, 1.35f);
                Stand(s, "SpleefKitchenJarCocoa", new Vector3(-(half + 142f), CounterTop, half + 104f), 0f, 1.05f);
                Stand(s, "SpleefKitchenJarCocoa", new Vector3(half + 84f, CounterTop, half + 80f), 0f, 1.2f);
                Stand(s, "SpleefKitchenJar", new Vector3(half + 136f, CounterTop, half + 108f), 0f, 0.95f);
                // south: rolling pin, cake, macarons
                Vector3 pin = new(-10f, CounterTop, -(half + 78f)), cake = new(half + 72f, CounterTop, -(half + 72f)), sweets = new(-(half + 62f), CounterTop, -(half + 14f));
                Stand(s, "SpleefKitchenPin", pin, PinYaw);
                Stand(s, "SpleefKitchenCake", cake, 0f, 1.1f);
                Stand(s, "SpleefKitchenMacarons", sweets, 30f, 1.2f);
                for (int i = 0; i < 3; i++)
                    Stand(s, "SpleefKitchenEgg", new Vector3(-(half + 52f + i * 21f), CounterTop, 74f + (i % 2) * 12f), 0f, 1.2f);

                // a broken-off piece of the bar, one square leaning on it
                Vector3 loose = new(-(half + 62f), CounterTop + 0.5f, -(half + 72f));
                for (int a = 0; a < 3; a++)
                for (int b = 0; b < 2; b++)
                    Wear(Mode.Prop(s, "LooseSquare", Mode.center + loose + new Vector3(-a * 13f, 0.5f, -b * 13f), SquareSize * 2f, Milk, art: Square, shadows: false), CellLook);

                // chocolate chips spilled round the board, clear of the things above and of the oven's side
                var random = new System.Random(7);
                float inner = half * 1.45f + 45f;
                for (int i = 0, placed = 0; i < 40 && placed < 12; i++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f, reach = inner + (float)random.NextDouble() * 90f;
                    float yaw = (float)random.NextDouble() * 360f, scale = 0.8f + (float)random.NextDouble() * 0.7f;
                    Vector3 at = new(Mathf.Sin(angle) * reach, CounterTop, Mathf.Cos(angle) * reach);
                    if (at.z > half * 0.6f || Near(at, pot, 80f) || Near(at, mixer, 90f) || Near(at, pin, 95f) || Near(at, loose, 50f) || Near(at, cake, 65f) || Near(at, sweets, 40f)) continue;
                    Stand(s, "SpleefKitchenChip", at, yaw, scale);
                    placed++;
                }
            }

            static bool Near(Vector3 a, Vector3 b, float within) => (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < within * within;

            // window frame on the east wall, the bright day behind its panes
            void Daylight(Transform s, float east)
            {
                Vector3 at = At(east - WindowSize.z * 0.5f, 216f, -30f);
                Mode.Prop(s, "Window", at, WindowSize, TileWhite, Quaternion.Euler(0f, 90f, 0f), "SpleefKitchenWindow", false);
                var day = Mode.Prop(s, "Daylight", at + new Vector3(21f, 6f, 0f), new Vector3(0.5f, 352f, 412f), Color.white, shadows: false);
                var look = Mode.Material(ArenaKit.Glow(new Color(0.6f, 0.82f, 1f, 1f), 1.35f));
                look.SetFloat("_ZWrite", 1f);
                look.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
                var renderer = day.GetComponent<Renderer>();
                renderer.sharedMaterial = look;
                renderer.receiveShadows = false;
            }
        }
    }
}
