using CarParty.Fx;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>
        /// Dev Mutfak: a giant chocolate bar over a baking tray on a kitchen counter. Its own rule: every 15 s the oven beside it
        /// melts a whole row or column. Models: ArtSource/Maps/_build/SpleefGiantKitchen.py, moving parts: <see cref="SpleefKitchenRig"/>
        /// </summary>
        sealed class GiantKitchenMap : Map
        {
            // a hard chocolate slab: plain hard ground (no grit or seams), drives as before; its brown would be guessed as dirt
            public override string Ground => "Asphalt";
            // oven heat: playing seconds to the first line and between lines, warning on its cells, the label the host puts on them
            const float HeatFirst = 15f, HeatEvery = 15f, HeatWarning = 3f;
            const int HeatLabel = 5;
            const int HeatMinimumLine = 3;
            const int HeatMinimumFloor = 12;
            // the three lines through the middle are left alone until this many playing seconds
            const float HeatMiddleAfter = 60f;
            // where a line falls on the standing floor: rows counted from the oven, columns from the west
            static readonly float[] RowShares = { 0.25f, 0.5f, 0.75f };
            static readonly float[] ColumnShares = { 0.25f, 0.75f, 0.5f };

            const string Square = "SpleefKitchenCell", Bitten = "SpleefKitchenCellBite", Nuts = "SpleefKitchenNuts",
                Sprinkles = "SpleefKitchenSprinkles";
            const float BittenShare = 0.05f, NutShare = 0.09f, SprinkleShare = 0.1f;

            // heights from the floor's top: the kill plane is at -8
            const float TrayTop = -10f, CounterTop = -34f, RoomFloor = -334f, Ceiling = 480f;
            const float OvenGap = 34f;
            const float PinYaw = 12f;

            // sizes as the build script reports them (x, height, z)
            static readonly Vector3 SquareSize = new(7.92f, 1f, 7.92f);
            static readonly Vector3 NutsSize = new(4.593f, 0.16f, 4.266f), SprinklesSize = new(5.882f, 0.16f, 5.819f);
            static readonly Vector3 OvenSize = new(190f, 115.15f, 132.587f);
            // the door's window from the oven's middle, and its width and height
            static readonly Vector3 OvenWindow = new(0f, -7.575f, -56.3f);
            static readonly Vector2 OvenGlass = new(148f, 60f);
            static readonly Vector3 PotSize = new(116f, 78f, 92f), BowlSize = new(112f, 49f, 112f), WhiskSize = new(34.224f, 120.56f, 32.613f);
            static readonly Vector3 PinSize = new(170f, 22f, 21.448f), JarSize = new(40f, 59.5f, 38.997f);
            static readonly Vector3 EggSize = new(19f, 14.101f, 13.411f), ChipSize = new(19f, 12.5f, 18.07f);
            static readonly Vector3 FridgeSize = new(300f, 700f, 265f), WindowSize = new(464f, 392f, 50f);

            static readonly Color Milk = new(0.41f, 0.22f, 0.11f), MilkB = new(0.38f, 0.2f, 0.1f);
            static readonly Color Steel = new(0.71f, 0.74f, 0.77f), Wood = new(0.69f, 0.48f, 0.27f), Biscuit = new(0.77f, 0.55f, 0.33f);
            static readonly Color Stone = new(0.82f, 0.81f, 0.78f), Paint = new(0.93f, 0.87f, 0.74f), CeilingWhite = new(0.95f, 0.93f, 0.88f);
            static readonly Color FloorTile = new(0.55f, 0.36f, 0.26f), TileWhite = new(0.95f, 0.95f, 0.93f);
            static readonly Color Cabinet = new(0.37f, 0.56f, 0.68f), Enamel = new(0.85f, 0.27f, 0.23f), Blue = new(0.56f, 0.71f, 0.85f);
            static readonly Color Shell = new(0.96f, 0.79f, 0.66f);

            // the map's own shaders (Resources/Shaders/SpleefKitchen*): without one the palette stays
            const string ChocolateShader = "CarParty/Spleef Kitchen Chocolate", WareShader = "CarParty/Spleef Kitchen Ware",
                CounterShader = "CarParty/Spleef Kitchen Counter", WoodShader = "CarParty/Spleef Kitchen Wood";
            static readonly int GridId = Shader.PropertyToID("_Grid"), MeltZId = Shader.PropertyToID("_MeltZ"),
                CrinkleId = Shader.PropertyToID("_Crinkle"), GrainDirId = Shader.PropertyToID("_GrainDir"), FleckId = Shader.PropertyToID("_Fleck"),
                PolishId = Shader.PropertyToID("_Polish"), GlazeId = Shader.PropertyToID("_Glaze"), PaintId = Shader.PropertyToID("_Paint"),
                WaveId = Shader.PropertyToID("_Wave");
            Material ware, trayLook, counterLook, tileLook, boardLook, pinLook;

            SpleefKitchenRig rig;
            double heatFrom = -1;
            int heats;
            int[] solid;

            public override string TipKey => "mode.spleef.tip.kitchen";

            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Milk : MilkB;

            // chocolate on the squares: its pattern follows each square's place on the grid, the oven's side of the floor is softer
            public override Material CellLook
            {
                get
                {
                    var look = Look(ChocolateShader, "SpleefKitchenChocolate");
                    if (!look) return null;
                    look.SetVector(GridId, new Vector4(Mode.center.x - Mode.Half, Mode.center.z - Mode.Half, Mode.cellSize, 0f));
                    look.SetFloat(MeltZId, Mode.center.z + Mode.Half);
                    return look;
                }
            }

            // a chocolate square in place of the plain cell; a few with a bite, nuts or sprinkles
            public override void DressCell(GameObject cell, int x, int z)
            {
                string key = Mode.Hash(x * 3 + 1, z * 5 + 2) < BittenShare ? Bitten : Square;
                if (!ArenaKit.HasModel(key)) return;
                var turn = Quaternion.Euler(0f, 90f * (int)(Mode.Hash(z, x) * 4f), 0f);
                var piece = Mode.Prop(Mode.root, "Square", cell.transform.position, SquareSize, Milk, turn, key);
                piece.transform.SetParent(cell.transform, true);
                Wear(piece, CellLook);
                cell.GetComponent<Renderer>().enabled = false;

                float extra = Mode.Hash(x + 11, z + 7);
                if (extra < NutShare) Topping(cell, Nuts, NutsSize, turn);
                else if (extra < NutShare + SprinkleShare) Topping(cell, Sprinkles, SprinklesSize, turn);
            }

            void Topping(GameObject cell, string key, Vector3 size, Quaternion turn)
            {
                if (!ArenaKit.HasModel(key)) return;
                Vector3 at = cell.transform.position + Vector3.up * (0.5f + size.y * 0.5f);
                var topping = Mode.Prop(Mode.root, "Topping", at, size, Biscuit, turn, key, false);
                topping.transform.SetParent(cell.transform, true);
            }

            public override void ServerBeginRound(PartyModeNet net)
            {
                heatFrom = -1;
                heats = 0;
            }

            // the first tick is the start of play: the countdown and a scaled round clock do not move the heat
            public override void ServerTick(PartyModeNet net, double now)
            {
                if (heatFrom < 0) heatFrom = now;
                float played = (float)(now - heatFrom);
                if (played < HeatFirst + heats * HeatEvery) return;
                SendHeat(net, played >= HeatMiddleAfter);
                heats++;
            }

            // columns and rows in turn; clients know the line by the label on its warning cells
            void SendHeat(PartyModeNet net, bool late)
            {
                int side = Mode.ArenaSide, standing = 0;
                for (int i = 0; i < side * side; i++)
                    if (Mode.CellSolid(i)) standing++;
                if (standing < HeatMinimumFloor) return;
                bool column = heats % 2 == 0;
                int line = PickLine(column, heats / 2, late);
                if (line < 0)
                {
                    column = !column;
                    line = PickLine(column, heats / 2, late);
                }
                if (line < 0) return;
                int cells = 0;
                for (int i = 0; i < side; i++)
                {
                    int cell = column ? Mode.CellIndex(line, i) : Mode.CellIndex(i, line);
                    if (!Mode.CellSolid(cell)) continue;
                    Mode.CrumbleCell(cell, HeatWarning);
                    if (PartyModeNet.StateOf(net.Cell(cell)) != PartyModeNet.Warning) continue;
                    net.SetCell(cell, PartyModeNet.MakeCell(PartyModeNet.Warning, HeatLabel));
                    cells++;
                }
                Debug.Log($"[CarParty] Spleef Kitchen: oven heat on {(column ? "column" : "row")} {line}, {cells} cells");
            }

            // among the lines with enough floor left, the one nearest this turn's share of the way across them
            int PickLine(bool column, int turn, bool late)
            {
                int side = Mode.ArenaSide, first = -1, last = -1;
                if (solid == null || solid.Length != side) solid = new int[side];
                for (int line = 0; line < side; line++)
                {
                    int count = 0;
                    for (int i = 0; i < side; i++)
                        if (Mode.CellSolid(column ? Mode.CellIndex(line, i) : Mode.CellIndex(i, line))) count++;
                    solid[line] = count;
                    if (count < HeatMinimumLine) continue;
                    if (first < 0) first = line;
                    last = line;
                }
                if (first < 0) return -1;
                // the oven stands past the last row
                float target = column ? Mathf.Lerp(first, last, ColumnShares[turn % ColumnShares.Length])
                    : Mathf.Lerp(last, first, RowShares[turn % RowShares.Length]);
                int best = -1;
                float bestOff = float.MaxValue;
                for (int line = first; line <= last; line++)
                {
                    if (solid[line] < HeatMinimumLine) continue;
                    float off = Mathf.Abs(line - target);
                    if (!late && Mathf.Abs(line - side / 2) <= 1) off += side;
                    if (off >= bestOff) continue;
                    bestOff = off;
                    best = line;
                }
                return best;
            }

            public override bool CenterText(double now, out HudText main, out HudText sub)
            {
                float left = rig ? rig.HeatLeft : 0f;
                if (left <= 0f) return base.CenterText(now, out main, out sub);
                main = new HudText("hud.spleef.heat");
                sub = new HudText("hud.spleef.heat.sub", Mathf.Ceil(left));
                return true;
            }

            public override void Dispose() => rig = null;

            Vector3 At(float x, float y, float z) => Mode.center + new Vector3(x, y, z);

            // looks only, no shadow: walls and ceiling must not darken the room
            void Span(Transform s, string name, float x0, float x1, float y0, float y1, float z0, float z1, Color color) =>
                Mode.Prop(s, name, At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), color,
                    shadows: false);

            // a model at its own size times scale, standing on the point
            GameObject Stand(Transform s, string key, Vector3 size, Vector3 foot, Color color, float yaw = 0f, float scale = 1f) =>
                Mode.Prop(s, key, Mode.center + foot + Vector3.up * (size.y * scale * 0.5f), size * scale, color, Quaternion.Euler(0f, yaw, 0f), key);

            public override void BuildScenery()
            {
                var s = Mode.Scenery("Kitchen");
                float half = Mode.Half;
                Looks();
                float north = half + 200f, east = half + 300f, west = -(half + 520f), south = -(half + 700f);

                UnderFloor(s, half);
                Room(s, half, north, east, west, south);

                Vector3 oven = At(0f, CounterTop + OvenSize.y * 0.5f, half + OvenGap + OvenSize.z * 0.5f);
                Wear(Mode.Prop(s, "Oven", oven, OvenSize, Steel, art: "SpleefKitchenOven"), ware);

                Vector3 pot = new(-(half + 100f), CounterTop, -10f);
                OnCounter(s, half, pot);
                Wear(Mode.Prop(s, "Fridge", At(-(half + 200f + FridgeSize.z * 0.5f), RoomFloor + FridgeSize.y * 0.5f, north - 160f), FridgeSize, Blue,
                    Quaternion.Euler(0f, -90f, 0f), "SpleefKitchenFridge"), ware);
                Daylight(s, east);

                rig = new GameObject("KitchenRig").AddComponent<SpleefKitchenRig>();
                rig.transform.SetParent(s, false);
                rig.Build(Mode, Mode.cellSize, HeatLabel, HeatWarning, oven + OvenWindow, OvenGlass, Mode.center + pot + Vector3.up * (PotSize.y + 2f));
                rig.Heats(ware, CellLook);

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
                ware = Look(WareShader, "SpleefKitchenWare");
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
                    tileLook.SetFloat(WaveId, 1f);
                }
                boardLook = Look(WoodShader, "SpleefKitchenBoard");
                if (boardLook) boardLook.SetVector(GrainDirId, new Vector4(0f, 0f, 1f, 0f));
                pinLook = Look(WoodShader, "SpleefKitchenPin");
                if (pinLook) pinLook.SetVector(GrainDirId, Quaternion.Euler(0f, PinYaw, 0f) * Vector3.right);
            }

            void UnderFloor(Transform s, float half)
            {
                float wide = half * 2f;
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

                // wall cabinets over the back of the counter, clear of the floor
                const int Boxes = 3;
                float run = (east - counterWest) / Boxes;
                for (int i = 0; i < Boxes; i++)
                {
                    float x0 = counterWest + i * run + 4f, x1 = x0 + run - 8f;
                    Span(s, "WallCabinet", x0, x1, 150f, 390f, north - 110f, north, Cabinet);
                    Span(s, "CabinetHandle", x1 - 22f, x1 - 16f, 162f, 210f, north - 114f, north - 110f, Steel);
                }
            }

            void OnCounter(Transform s, float half, Vector3 pot)
            {
                var chocolate = CellLook;
                Wear(Stand(s, "SpleefKitchenPot", PotSize, pot, Enamel), ware);
                Vector3 bowl = new(half + 98f, CounterTop, -25f);
                Wear(Stand(s, "SpleefKitchenBowl", BowlSize, bowl, Blue), ware);
                // the whisk's head in the batter, its shaft on the bowl's rim
                var lean = Quaternion.Euler(0f, 0f, -74.8f);
                Vector3 head = bowl + new Vector3(-25f, 30f, 0f);
                Wear(Mode.Prop(s, "Whisk", Mode.center + head + lean * Vector3.up * (WhiskSize.y * 0.5f), WhiskSize, Steel, lean, "SpleefKitchenWhisk"), ware);

                Vector3 pin = new(-10f, CounterTop, -(half + 78f));
                Wear(Stand(s, "SpleefKitchenPin", PinSize, pin, Wood, PinYaw), pinLook);
                Wear(Stand(s, "SpleefKitchenJar", JarSize, new Vector3(-(half + 82f), CounterTop, half + 72f), Stone, 0f, 1.3f), ware);
                Wear(Stand(s, "SpleefKitchenJarCocoa", JarSize, new Vector3(-(half + 135f), CounterTop, half + 105f), Milk), ware);
                Wear(Stand(s, "SpleefKitchenJar", JarSize, new Vector3(half + 88f, CounterTop, half + 84f), Stone, 0f, 0.85f), ware);
                Wear(Stand(s, "SpleefKitchenJarCocoa", JarSize, new Vector3(half + 134f, CounterTop, half + 112f), Milk, 0f, 1.15f), ware);
                Wear(Stand(s, "SpleefKitchenEgg", EggSize, new Vector3(half + 62f, CounterTop, -96f), Shell, 20f, 1.3f), ware);
                Wear(Stand(s, "SpleefKitchenEgg", EggSize, new Vector3(half + 86f, CounterTop, -110f), Shell, 75f, 1.3f), ware);
                Wear(Stand(s, "SpleefKitchenEgg", EggSize, new Vector3(half + 50f, CounterTop, -120f), Shell, -40f, 1.3f), ware);

                // a broken-off piece of the bar, one square leaning on it
                Vector3 loose = new(-(half + 70f), CounterTop + 0.5f, -(half + 60f));
                for (int a = 0; a < 3; a++)
                for (int b = 0; b < 2; b++)
                    Wear(Mode.Prop(s, "LooseSquare", Mode.center + loose + new Vector3(-a * 8f, 0f, -b * 8f), SquareSize, Milk, art: Square,
                        shadows: false), chocolate);
                Wear(Mode.Prop(s, "LooseSquare", Mode.center + loose + new Vector3(-27.4f, 2.4f, -5f), SquareSize, Milk,
                    Quaternion.Euler(0f, 14f, 38f), Square), chocolate);

                // chocolate chips spilled round the board, clear of the things above and of the oven's side
                var random = new System.Random(7);
                float inner = half * 1.45f + 45f;
                for (int i = 0, placed = 0; i < 40 && placed < 12; i++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f, reach = inner + (float)random.NextDouble() * 90f;
                    float yaw = (float)random.NextDouble() * 360f, scale = 0.8f + (float)random.NextDouble() * 0.7f;
                    Vector3 at = new(Mathf.Sin(angle) * reach, CounterTop, Mathf.Cos(angle) * reach);
                    if (at.z > half * 0.6f || Near(at, pot, 75f) || Near(at, bowl, 75f) || Near(at, pin, 95f) || Near(at, loose, 45f)) continue;
                    Wear(Stand(s, "SpleefKitchenChip", ChipSize, at, Milk, yaw, scale), chocolate);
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
                var look = Mode.Material(ArenaKit.Glow(new Color(0.82f, 0.92f, 1f, 1f), 2.4f));
                look.SetFloat("_ZWrite", 1f);
                look.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
                var renderer = day.GetComponent<Renderer>();
                renderer.sharedMaterial = look;
                renderer.receiveShadows = false;
            }
        }
    }
}
