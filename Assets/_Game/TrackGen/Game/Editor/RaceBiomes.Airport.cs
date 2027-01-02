using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.Game.EditorTools
{
    // Two laps of a working airport, laid out of the same blocks: AirportTerminal starts before the terminal and comes back along
    // the runway in use; AirportHangar starts beside that runway, aircraft landing towards the cars, and turns round in a hangar
    public static partial class RaceBiomes
    {
        const string Kit = Biomes + "GulfNight/Models/", KitMaterials = Biomes + "GulfNight/Materials/", Arenas = "Assets/_Game/Art/Arenas/", Tracks = "Assets/_Game/TrackGen/Tracks/";
        const float Deck = -0.01f, Taxi = 47f, OpenHalf = 455f;
        const float HangarScale = 1.17f;
        static readonly Color White = new(0.92f, 0.92f, 0.9f), Yellow = new(0.98f, 0.74f, 0.1f), Red = new(0.85f, 0.16f, 0.12f);

        sealed class Thing
        {
            public string model;
            public Vector2 at;
            public float yaw, scale = 1f, up, clear;
        }

        /// <summary>What a layout puts down: made ground, its paint and lamps, and what stands on it.</summary>
        sealed class Airfield
        {
            public readonly List<AirfieldGround.Slab> slabs = new();
            public readonly List<AirfieldGround.Stroke> strokes = new();
            public readonly List<AirfieldGround.Lamp> lamps = new();
            public readonly List<Thing> things = new();
            public readonly List<(string model, float speed, float offset, Vector2[] points)> rounds = new();
            public readonly List<(Vector2 at, float yaw)> traffic = new(), hangars = new();
            public readonly List<Vector2> socks = new(), dishes = new();
        }

        /// <summary>A block's own axes on the field: x across, z along <paramref name="yaw"/>.</summary>
        sealed class Site
        {
            readonly Airfield field;
            readonly Vector2 origin, x, z;
            readonly float yaw;

            public Site(Airfield field, float ox, float oz, float yaw)
            {
                (this.field, this.yaw, origin) = (field, yaw, new Vector2(ox, oz));
                float a = yaw * Mathf.Deg2Rad;
                z = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                x = new Vector2(z.y, -z.x);
            }

            public Vector2 P(float px, float pz) => origin + x * px + z * pz;

            public void Slab(float x0, float x1, float z0, float z1, bool asphalt = false) => field.slabs.Add(new AirfieldGround.Slab
            {
                centre = P((x0 + x1) * 0.5f, (z0 + z1) * 0.5f), size = new Vector2(x1 - x0, z1 - z0), yaw = yaw, height = Deck, asphalt = asphalt,
            });

            public void Line(float x0, float z0, float x1, float z1, float width, Color colour) => field.strokes.Add(new AirfieldGround.Stroke
            {
                from = P(x0, z0), to = P(x1, z1), width = width, height = 0f, colour = colour,
            });

            public void Lamp(float px, float pz, AirfieldGround.LampKind kind)
            {
                var p = P(px, pz);
                field.lamps.Add(new AirfieldGround.Lamp { at = new Vector3(p.x, Deck, p.y), kind = kind });
            }

            /// <param name="clear">Half its size: reported if that near a barrier.</param>
            public void Put(string model, float px, float pz, float turn, float clear = 3f, float scale = 1f, float up = 0f) => field.things.Add(new Thing
            {
                model = model.Contains("/") ? model : Kit + model + ".fbx", at = P(px, pz), yaw = yaw + turn, clear = clear, scale = scale, up = up,
            });

            public void Traffic() => field.traffic.Add((origin, yaw));
            public void Shelter() => field.hangars.Add((origin, yaw));
            public void Dish(float px, float pz) => field.dishes.Add(P(px, pz));

            public void Round(string model, float speed, float offset, params Vector2[] points) =>
                field.rounds.Add((model, speed, offset, points.Select(p => P(p.x, p.y)).ToArray()));

            /// <summary>Edge lines, keys, aiming blocks and centre line of a runway along x; lamps down its edges and across its ends.</summary>
            public void Runway(float half, float wide, string west, string east)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Line(-half, s * wide, half, s * wide, 0.9f, White);
                    float end = s * half;
                    for (float o = 2.2f; o < wide - 1.5f; o += 3.6f)
                        foreach (float t in new[] { -1f, 1f }) Line(end - s * 6f, t * o, end - s * 34f, t * o, 1.8f, White);
                    foreach (float t in new[] { -1f, 1f })
                        foreach (float at in new[] { 110f, 170f, 230f })
                            Line(end - s * at, t * (at < 120f ? 8f : 9f), end - s * (at + (at < 120f ? 40f : 22f)), t * (at < 120f ? 8f : 9f), at < 120f ? 6f : 2.4f, White);
                    Digits(s < 0f ? west : east, end - s * 48f, -s);
                }
                for (float px = -half + 80f; px < half - 80f; px += 50f) Line(px, 0f, px + 30f, 0f, 0.9f, White);
                for (float px = -half; px <= half; px += 30.5f)
                    foreach (float s in new[] { -1f, 1f }) Lamp(px, s * (wide + 2.2f), AirfieldGround.LampKind.White);
                for (float o = -wide; o <= wide; o += 3.1f)
                {
                    Lamp(-half - 2f, o, AirfieldGround.LampKind.Green);
                    Lamp(half + 2f, o, AirfieldGround.LampKind.Amber);
                }
            }

            // the heading in seven-bar figures 9 m tall, read coming in along x
            void Digits(string number, float foot, float way)
            {
                var bars = new Dictionary<char, string> { ['0'] = "abcdef", ['1'] = "bc", ['8'] = "abcdefg", ['3'] = "abcdg", ['6'] = "acdefg", ['9'] = "abcdfg", ['2'] = "abdeg", ['7'] = "abc" };
                for (int i = 0; i < number.Length; i++)
                {
                    float o = (i - 0.5f) * 5.4f - 1.6f;
                    foreach (char bar in bars[number[i]])
                    {
                        var (x0, y0, x1, y1) = bar switch
                        {
                            'a' => (-0.5f, 9f, 3.7f, 9f), 'g' => (-0.5f, 4.5f, 3.7f, 4.5f), 'd' => (-0.5f, 0f, 3.7f, 0f), 'b' => (3.2f, 4.5f, 3.2f, 9f),
                            'c' => (3.2f, 0f, 3.2f, 4.5f), 'e' => (0f, 0f, 0f, 4.5f), _ => (0f, 4.5f, 0f, 9f),
                        };
                        // right of someone heading `way` along x is -way along z
                        Line(foot + way * y0, -way * (o + x0), foot + way * y1, -way * (o + x1), 1f, White);
                    }
                }
            }
        }

        static Airfield Field(string key)
        {
            var field = new Airfield();
            if (key == "AirportTerminal")
            {
                // the start straight takes the near half of a closed runway; the pit has the other side
                var start = new Site(field, 0f, 0f, 0f);
                start.Slab(-32f, 0f, -400f, 400f, true);
                start.Slab(0f, 32f, 215f, 400f, true);
                start.Slab(0f, 32f, -400f, -215f, true);
                start.Line(-29f, -392f, -29f, 392f, 0.9f, White);
                foreach (float s in new[] { -1f, 1f })
                    for (float o = -27f; o <= 27f; o += 3.6f) start.Line(o, s * 388f, o, s * 360f, 1.8f, White);
                for (float z = -390f; z <= 390f; z += 30f) start.Lamp(-31f, z, AirfieldGround.LampKind.White);
                Terminal(new Site(field, 0f, 0f, -90f));
                Runway(new Site(field, 768f, -10f, -90f));
                Maintenance(new Site(field, 218f, 352f, 180f));
                Tower(new Site(field, 540f, -10f, 0f));
                Cargo(new Site(field, 571f, 410f, 0f));
                field.socks.AddRange(new[] { new Vector2(-60f, 300f), new Vector2(690f, -60f), new Vector2(560f, -150f) });
                foreach (var (x, z, yaw) in new[] { (442f, 144f, 30f), (470f, -164f, 130f), (260f, -220f, 100f) }) Remote(new Site(field, x, z, yaw));
            }
            else if (key == CombatAirport) CombatField(field);
            else
            {
                // the runway in use beside the start, its taxiway and the maintenance sheds beyond it; the lap lies to the left
                Runway(new Site(field, 58f, 20f, 90f));
                Sheds(new Site(field, 202f, 0f, -90f));
                Hangar(new Site(field, -383f, 198.1f, 295f));
                Maintenance(new Site(field, -634f, 353f, 180f));
                Tower(new Site(field, -480f, -303f, 0f));
                Cargo(new Site(field, -435f, -121f, 0f));
                field.socks.AddRange(new[] { new Vector2(24f, 300f), new Vector2(24f, -300f), new Vector2(-690f, 120f) });
                foreach (var (x, z, yaw) in new[] { (-340f, -303f, 5f), (-648f, -23f, 60f), (-214f, -275f, 110f) }) Remote(new Site(field, x, z, yaw));
            }
            return field;
        }

        // ---- the blocks

        /// <summary>The terminal faces down its z to the track, 32 m and more off; aircraft at the gates.</summary>
        static void Terminal(Site on)
        {
            const float Wall = 110f, Stand = Wall - 40f;
            on.Slab(-236f, 236f, 32f, Wall + 1f);
            on.Put("GV_TerminalHall", 0f, Wall + 1f, 180f, 30f);
            foreach (float s in new[] { -1f, 1f })
                foreach (float x in new[] { 73f, 133f, 193f }) on.Put("GV_TerminalWing", s * x, Wall + 9f, 180f, 20f);
            on.Line(-232f, 42f, 232f, 42f, 0.4f, Yellow);
            on.Line(-232f, 47f, 232f, 47f, 0.25f, White);
            foreach (var (x, plane) in new[]
                     {
                         (-190f, "GV_AirlinerC"), (-145f, "GV_AirlinerA"), (-100f, null), (-62f, "GV_AirlinerB"), (64f, "GV_AirlinerA"), (104f, "GV_AirlinerC"),
                         (148f, "GV_AirlinerB"), (192f, null),
                     })
            {
                on.Put("GV_JetBridge", x + 6f, Wall, 180f);
                if (plane != null) on.Put(plane, x, Stand, 0f, 19f);
                on.Line(x, 42f, x, Stand + 14f, 0.4f, Yellow);
                on.Line(x - 2.5f, Stand + 13.2f, x + 2.5f, Stand + 13.2f, 0.5f, White);
                foreach (float s in new[] { -1f, 1f }) on.Line(x + s * 20f, 48f, x + s * 20f, Wall - 8f, 0.25f, Red);
            }
            foreach (var (name, x, z, yaw) in new[]
                     {
                         ("GV_FuelTruck", -176f, 62f, 10f), ("GV_BagTrain", -133f, 59f, 25f), ("GV_FuelTruck", 78f, 61f, -12f), ("GV_BagTrain", 51f, 59f, 200f), ("GV_PushTug", 148f, 94f, 180f),
                         ("GV_PushTug", -62f, 94f, 180f), ("GV_ApronBus", -30f, 74f, 90f), ("GV_ApronBus", -12f, 74f, 90f), ("GV_BagTrain", 18f, 76f, 80f), ("GV_AirStairs", 30f, 70f, 150f),
                         ("GV_AirStairs", 205f, 56f, 30f), ("GV_FuelTruck", 186f, 60f, 90f), ("GV_BagTrain", -108f, 62f, 100f),
                     }) on.Put(name, x, z, yaw);
            for (float x = -230f; x <= 230f; x += 20f) on.Lamp(x, 34f, AirfieldGround.LampKind.Blue);
            var apron = new[] { new Vector2(-220f, 51f), new Vector2(220f, 51f), new Vector2(220f, 37.5f), new Vector2(-220f, 37.5f) };
            on.Round("GV_BagTrain", 5.5f, 0f, apron);
            on.Round("GV_ApronBus", 8f, 330f, apron);
            on.Round("GV_FuelTruck", 6.5f, 620f, apron);
        }

        /// <summary>The runway in use along x, aircraft landing towards +x, its taxiway on the +z side.</summary>
        static void Runway(Site on)
        {
            on.Slab(-OpenHalf - 25f, OpenHalf + 25f, -24f, 24f, true);
            on.Slab(-OpenHalf - 25f, OpenHalf + 25f, Taxi - 10f, Taxi + 10f, true);
            on.Slab(-OpenHalf - 25f, -OpenHalf + 25f, 24f, Taxi - 10f, true);
            on.Slab(OpenHalf - 25f, OpenHalf + 25f, 24f, Taxi - 10f, true);
            on.Runway(OpenHalf + 18f, 21f, "36", "18");
            on.Line(-OpenHalf, Taxi, OpenHalf, Taxi, 0.4f, Yellow);
            foreach (float s in new[] { -1f, 1f })
            {
                on.Line(-OpenHalf + 25f, Taxi + s * 9.2f, OpenHalf - 25f, Taxi + s * 9.2f, 0.25f, Yellow);
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 12f, b = (k + 1) * Mathf.PI / 12f, r = Taxi * 0.5f;
                    on.Line(s * 430f + s * Mathf.Sin(a) * r, r - Mathf.Cos(a) * r, s * 430f + s * Mathf.Sin(b) * r, r - Mathf.Cos(b) * r, 0.4f, Yellow);
                }
                for (float x = -OpenHalf + 30f; x <= OpenHalf - 30f; x += 20f) on.Lamp(x, Taxi + s * 9.8f, AirfieldGround.LampKind.Blue);
            }
            on.Traffic();
        }

        /// <summary>Hangars in a row facing down z, aircraft before most of them.</summary>
        static void Sheds(Site on)
        {
            on.Slab(-250f, 250f, -24f, 66f);
            on.Line(-242f, 58f, 242f, 58f, 0.4f, Yellow);
            int k = 0;
            foreach (float x in new[] { -205f, -150f, -62f, -6f, 50f, 140f, 196f })
            {
                on.Put("GV_HangarShut", x, 0f, 0f, 22f);
                on.Line(x, 58f, x, 24f, 0.4f, Yellow);
                if (k % 3 != 2) on.Put(k % 2 == 0 ? "GV_AirlinerC" : "GV_AirlinerB", x, 42f, k % 2 == 0 ? 174f : 6f, 19f);
                k++;
            }
            foreach (var (name, x, z, yaw) in new[]
                     {
                         ("GV_FuelTruck", -178f, 32f, 20f), ("GV_AirStairs", -128f, 40f, 90f), ("GV_BagTrain", -84f, 34f, 70f), ("GV_PushTug", -62f, 30f, 0f), ("GV_FuelTruck", 22f, 36f, 170f),
                         ("GV_AirStairs", 72f, 44f, 250f), ("GV_BagTrain", 96f, 12f, 0f), ("GV_ApronBus", 168f, 30f, 95f), ("GV_PushTug", 196f, 30f, 10f),
                     }) on.Put(name, x, z, yaw);
            foreach (float z in new[] { -4f, 24f }) on.Put("GV_Tank", 95f, z - 4f, 90f, 13f);
            on.Round("GV_FuelTruck", 6.5f, 0f, new Vector2(-236f, 62f), new Vector2(236f, 62f), new Vector2(236f, 54f), new Vector2(-236f, 54f));
        }

        /// <summary>Two shut hangars and the aircraft being worked on, inside the lap.</summary>
        static void Maintenance(Site on)
        {
            on.Slab(-112f, 112f, -26f, 78f);
            on.Put("GV_HangarShut", -78f, 0f, 0f, 22f);
            on.Put("GV_HangarShut", -18f, 0f, 0f, 22f);
            on.Put("GV_AirlinerB", -48f, 54f, 165f, 19f);
            on.Put("GV_AirlinerA", 28f, 46f, 190f, 19f);
            on.Put("GV_AirlinerC", 82f, 28f, 170f, 19f);
            on.Line(-108f, 70f, 108f, 70f, 0.4f, Yellow);
            foreach (float x in new[] { -78f, -18f, 28f, 82f }) on.Line(x, 70f, x, 26f, 0.4f, Yellow);
            foreach (var (name, x, z, yaw) in new[] { ("GV_AirStairs", -24f, 44f, 100f), ("GV_FuelTruck", 54f, 12f, 80f), ("GV_PushTug", -18f, 28f, 0f), ("GV_BagTrain", 100f, 56f, 60f), ("GV_FuelTruck", 10f, 4f, 0f) })
                on.Put(name, x, z, yaw);
            on.Round("GV_BagTrain", 5f, 80f, new Vector2(-104f, 66f), new Vector2(104f, 66f), new Vector2(104f, 74f), new Vector2(-104f, 74f));
        }

        /// <summary>A stand out on the field: one aircraft being turned round.</summary>
        static void Remote(Site on)
        {
            on.Slab(-28f, 28f, -26f, 26f);
            on.Put("GV_AirlinerA", 0f, 0f, 90f, 19f);
            on.Line(-24f, 0f, 24f, 0f, 0.4f, Yellow);
            foreach (float s in new[] { -1f, 1f }) on.Line(-26f, s * 23f, 26f, s * 23f, 0.25f, Red);
            on.Put("GV_FuelTruck", 6f, -13f, 70f);
            on.Put("GV_AirStairs", -12f, 7f, 180f);
            on.Put("GV_BagTrain", 10f, 15f, 95f);
        }

        /// <summary>The control tower with its radar, and the fuel farm.</summary>
        static void Tower(Site on)
        {
            on.Slab(-36f, 36f, -28f, 28f);
            on.Put("GV_ControlTower", -14f, 2f, 100f, 14f);
            on.Put("GV_Tank", 20f, 12f, 90f, 13f);
            on.Put("GV_FuelTruck", 20f, -14f, 80f);
            on.Dish(-14f, 2f);
        }

        /// <summary>A shed, a freighter and stacked boxes.</summary>
        static void Cargo(Site on)
        {
            on.Slab(-56f, 50f, -38f, 38f);
            on.Put("GV_HangarShut", 28f, 0f, 270f, 21f);
            on.Put("GV_AirlinerC", -22f, 0f, 90f, 19f);
            on.Line(-50f, 0f, 2f, 0f, 0.4f, Yellow);
            var boxes = new[] { "BombContainerBlue", "BombContainerOrange", "BombContainerGreen", "BombContainerGrey" };
            for (int k = 0; k < 12; k++)
                for (int level = 0; level <= k % 5 / 3; level++)
                    on.Put("Assets/_Game/Art/Resources/Party/" + boxes[(k * 3 + level) % 4] + ".fbx", -50f + k % 6 * 3.2f, k < 6 ? -30f : 30f, 0f, 3f, 1f, 2.6f * level);
            on.Put("GV_FuelTruck", -24f, 27f, 60f);
            on.Put("GV_BagTrain", -20f, -27f, 100f);
        }

        /// <summary>The hangar the track turns round in, its doors down z.</summary>
        static void Hangar(Site on)
        {
            on.Slab(-42f, 42f, -38f, 74f);
            on.Shelter();
        }

        // ---- into the scene

        static void Airport(TrackGenerator generator, GameObject go, string key)
        {
            foreach (var band in new[] { BandType.Asphalt, BandType.EdgeLine, BandType.Kerb, BandType.Runoff })
                generator.SetBandMaterial(band, Load<Material>($"{Drift}Airport_{band}.mat"));
            var land = Load<Material>(Drift + "Airport_Land.mat");
            generator.SetBandMaterial(BandType.Grass, land);
            generator.SetBandMaterial(BandType.Gravel, generator.GetBandMaterial(BandType.Runoff));
            generator.TerrainMaterial = land;
            generator.SetBarrierMaterial(BarrierType.Armco, Load<Material>(Race + "ArmcoSteel.mat"));
            generator.SetBarrierMaterial(BarrierType.Concrete, Load<Material>(Race + "Concrete.mat"));
            generator.GrassTufts = RaceGrass("Meadow");
            generator.Dressing = CarParty.TrackGen.EditorTools.TracksideKit.For("Race_Airport");
            Ground(go, Field(key), land, key == "AirportTerminal" ? 3 : 8);
        }

        /// <summary>The made ground with its paint and lamps, and the mountains round the plain.</summary>
        static void Ground(GameObject go, Airfield field, Material land, int range)
        {
            Material Lamp(string name) => Load<Material>(Drift + "Airport_Lamp" + name + ".mat");
            Part<AirfieldGround>(go).Set(field.slabs, field.strokes, field.lamps, Load<Material>(Drift + "Airport_Apron.mat"), Load<Material>(Drift + "Airport_Runway.mat"),
                new[] { Lamp("White"), Lamp("Green"), Lamp("Blue"), Lamp("Amber") }, Load<Material>(KitMaterials + "GV_Housing.mat"));
            // mountains round the plain, a valley at either end of the runway in use for the aircraft
            var valleys = field.traffic.Select(t => new MountainBackdrop.Gap { through = t.at, heading = t.yaw + 90f, halfWidth = 120f }).ToList();
            Part<MountainBackdrop>(go).Set(range, 165f, Mountains(land), valleys);
        }

        /// <summary>The land's own ground, the rock barer, snow on the tops.</summary>
        static Material Mountains(Material land) => Make("Airport_Mountains", AssetDatabase.GetAssetPath(land), m =>
        {
            // the land's instancing reads the terrain's own height map: a mesh has none
            m.enableInstancing = false;
            m.SetFloat("_SlopeRock", 1f);
            m.SetFloat("_Snow", 0.9f);
            m.SetFloat("_SnowLine", 122f);
            m.SetTexture("_Control", MountainPaint());
            Set(m, "_RockColor", "A39C90");
            Set(m, "_RockDark", "6E6A64");
        });

        /// <summary>The land's paint (red grass, green earth, blue rock) by height: v runs from the foot to the tops.</summary>
        static Texture2D MountainPaint()
        {
            const string path = Race + "Airport_Mountains_Paint.asset";
            var made = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (made) return made;
            made = new Texture2D(4, 64, TextureFormat.RGBA32, false, true) { name = "Airport_Mountains_Paint", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < made.height; y++)
            {
                float bare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.48f, (y + 0.5f) / made.height));
                for (int x = 0; x < made.width; x++) made.SetPixel(x, y, new Color(1f - bare, 0f, bare, 0f));
            }
            made.Apply();
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        static GameObject[] RaceGrass(string key) =>
            new[] { "Mown", "Tall", "Bloom" }.Select(part => Load<GameObject>($"Assets/_Game/Art/Flora/Grass/Grass_Race_{key}_{part}.prefab")).ToArray();

        /// <summary>What stands and moves on the airfield, put down anew under "Dressing" once the track is built. Other tracks have nothing here.</summary>
        public static void Dress(Scene scene, TrackGenerator generator, TrackBuildResult result, string key)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Dressing").ToList()) Object.DestroyImmediate(old);
            if (!IsAirport(key)) return;
            Dress(scene, generator.GetComponent<AirfieldGround>(), result.terrain, result.samples, result.sections, Field(key), key, $"{Tracks}Race_{key}_Props.asset", false);
        }

        /// <param name="reached">No barrier keeps cars off the field: what stands there is solid, and nothing drives about on the aprons.</param>
        static void Dress(Scene scene, AirfieldGround ground, Terrain terrain, TrackSample[] samples, CrossSection[] sections, Airfield field, string key, string meshes, bool reached)
        {
            var root = new GameObject("Dressing").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            root.position = ground.transform.position;
            Transform Group(string name, Transform into = null)
            {
                var t = new GameObject(name).transform;
                t.SetParent(into ? into : root, false);
                return t;
            }
            float Height(Vector2 p) => ground.DeckAt(p) ?? (terrain
                ? terrain.SampleHeight(root.position + new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y - root.position.y : 0f);
            void Clear(string what, Vector2 p, float radius)
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    var s = samples[i];
                    var d = p - new Vector2(s.position.x, s.position.z);
                    float keep = Mathf.Max(TrackDistanceField.Outer(s, sections[i], true), TrackDistanceField.Outer(s, sections[i], false)) + 1f + radius;
                    if (d.sqrMagnitude >= keep * keep) continue;
                    Debug.LogError($"[RaceBiomes] {key}: {what} at {p} stands {keep - d.magnitude:0.0} m too near the road.");
                    return;
                }
            }
            var still = Group("Airport");
            var moving = Group("Moving life");
            foreach (var thing in field.things)
            {
                Clear(System.IO.Path.GetFileNameWithoutExtension(thing.model), thing.at, thing.clear);
                var stands = Place(still, thing.model, new Vector3(thing.at.x, Height(thing.at) + thing.up, thing.at.y), thing.yaw, thing.scale);
                if (reached) Solid(stands);
            }
            foreach (var (at, yaw) in field.hangars)
            {
                var hangar = Place(still, Kit + "GV_HangarOpen.fbx", new Vector3(at.x, Deck, at.y), yaw, HangarScale).transform;
                var lights = Group("Hangar lights");
                lights.SetLocalPositionAndRotation(hangar.localPosition, hangar.localRotation);
                foreach (float x in new[] { -19f, 19f })
                    foreach (float z in new[] { -18f, 18f })
                    {
                        var lamp = new GameObject("Lamp").AddComponent<Light>();
                        lamp.transform.SetParent(lights, false);
                        lamp.transform.localPosition = new Vector3(x, 13f, z);
                        lamp.type = LightType.Point;
                        lamp.color = new Color(1f, 0.93f, 0.82f);
                        lamp.range = 40f;
                        lamp.intensity = 260f;
                        lamp.shadows = LightShadows.None;
                    }
            }
            foreach (var at in field.dishes)
                Place(moving, Arenas + "DriftAirRadar.fbx", new Vector3(at.x, 42.7f, at.y), 0f).AddComponent<DriftSpin>().Configure(Vector3.up, 40f, 0f);
            float phase = 0f;
            foreach (var at in field.socks)
            {
                Clear("windsock", at, 2f);
                float y = Height(at);
                Place(still, Arenas + "DriftAirSockPole.fbx", new Vector3(at.x, y, at.y), 0f, 1.2f);
                var sock = Group("Windsock", moving);
                sock.localPosition = new Vector3(at.x, y + 9.3f, at.y);
                Place(sock, Arenas + "DriftAirSock.fbx", new Vector3(0f, -0.65f, 2.5f), 0f, 1.2f);
                sock.localRotation = Quaternion.Euler(0f, 70f, 0f);
                sock.gameObject.AddComponent<DriftWave>().Configure(Vector3.up, 15f, 3.4f, phase += 0.7f);
            }
            foreach (var (at, yaw) in field.traffic)
            {
                var traffic = Group("Moving aircraft", moving);
                traffic.SetLocalPositionAndRotation(new Vector3(at.x, Deck, at.y), Quaternion.Euler(0f, yaw, 0f));
                var planes = new List<Transform>();
                foreach (string name in new[] { "GV_AirlinerB", "GV_AirlinerA" })
                {
                    var mover = Group(name, traffic);
                    Place(mover, Kit + name + ".fbx", Vector3.zero, 0f);
                    planes.Add(mover);
                }
                var air = traffic.gameObject.AddComponent<AirTraffic>();
                air.Configure(planes.ToArray(), 430f, -320f, Taxi);
                for (int i = 0; i < planes.Count; i++) air.Show(planes[i], 15f + i * air.Round / 2f);
            }
            foreach (var (name, speed, offset, points) in field.rounds)
            {
                if (reached) break;
                var mover = Group("Moving " + name, moving);
                Place(mover, Kit + name + ".fbx", Vector3.zero, 0f);
                var round = mover.gameObject.AddComponent<DriveRound>();
                round.Configure(points.Select(p => new Vector3(p.x, 0f, p.y)).ToArray(), speed, 9f, offset);
                round.Show(0f);
            }
            foreach (var t in still.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ReflectionProbeStatic);

            AssetDatabase.DeleteAsset(meshes);
            AssetDatabase.CreateAsset(new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(meshes) }, meshes);
            int done = DriftTracks.Levels(root, meshes);
            Debug.Log($"[RaceBiomes] {key}: {field.things.Count} things on the field, {done} with levels.");
        }

        /// <summary>Cars hit it: its own shape, ringing as metal (aircraft, trucks, containers) or as a building.</summary>
        static void Solid(GameObject go)
        {
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            bool building = go.name.Contains("Terminal") || go.name.Contains("Tower") || go.name.Contains("Hangar");
            CarParty.Impact.ImpactSurfaceTag.Set(go, building ? CarParty.Impact.ImpactSurface.Concrete : CarParty.Impact.ImpactSurface.MetalBarrier);
        }

        /// <summary>A one-mesh model as a plain object: the kit's models carry nothing else.</summary>
        static GameObject Place(Transform parent, string model, Vector3 at, float yaw, float scale = 1f)
        {
            var filter = Load<GameObject>(model).GetComponentInChildren<MeshFilter>(true);
            var go = new GameObject(System.IO.Path.GetFileNameWithoutExtension(model));
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f) * filter.transform.rotation);
            go.transform.localScale = filter.transform.lossyScale * scale;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            return go;
        }
    }
}
