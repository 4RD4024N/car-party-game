using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class TronMode
    {
        /// <summary>
        /// Volkan Kalderası: a round obsidian floor in a volcano's crater. The deadly edge is a ring of lava that closes in as a
        /// circle and floods the floor behind it; the basalt spires and pillars on the floor are deadly too (the circles in
        /// <see cref="Rocks"/>, which place the models and judge the hits). Models: ArtSource/Maps/_build/TronCaldera.py.
        /// Glass, lava, cracks and the rock's hot foot are drawn by this map's own shaders (Resources/Shaders/TronCaldera*.shader),
        /// which move by themselves; where one is missing the plain material it replaced is used.
        /// </summary>
        sealed class CalderaMap : Map
        {
            /// <summary>One deadly rock: a circle on the floor, and the model that stands in it</summary>
            readonly struct Rock
            {
                public readonly Vector2 At;
                public readonly float Radius, Yaw, Tall;
                public readonly int Model;

                /// <summary>Metres from the middle and degrees round it (from +z towards +x, like the start ring)</summary>
                public Rock(float distance, float degrees, float radius, int model, float yaw, float tall)
                {
                    float a = degrees * Mathf.Deg2Rad;
                    At = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * distance;
                    Radius = radius;
                    Model = model;
                    Yaw = yaw;
                    Tall = tall;
                }
            }

            const int SpireA = 0, SpireB = 1, Pillar = 2;
            // each model and the radius of the circle it was made to fill (ROCK_RADIUS in TronCaldera.py)
            static readonly (string key, float radius, float height)[] RockModels =
            {
                ("TronCalderaSpireA", 3f, 15f), ("TronCalderaSpireB", 3f, 11f), ("TronCalderaPillar", 1.6f, 11f),
            };

            // three gate pillars on the ring where the edge stops, three spires in the mid field, five near the rim.
            // Nothing within 22 m of the middle, nothing between 43 and 67 m: the start ring (55.8 m) is clear all round.
            static readonly Rock[] Rocks =
            {
                new(24.5f, 30f, 1.6f, Pillar, 0f, 1f),
                new(24.5f, 150f, 1.6f, Pillar, 140f, 0.85f),
                new(24.5f, 270f, 1.6f, Pillar, 250f, 1.1f),
                new(38f, 85f, 3f, SpireA, 20f, 1f),
                new(39f, 205f, 3.4f, SpireB, 110f, 1.05f),
                new(37f, 325f, 2.8f, SpireA, 200f, 0.9f),
                new(72f, 20f, 3.6f, SpireB, 60f, 1.1f),
                new(75f, 92f, 3f, SpireA, 300f, 1.15f),
                new(71f, 164f, 4f, SpireB, 170f, 1f),
                new(74f, 236f, 3.2f, SpireA, 80f, 1.2f),
                new(72f, 308f, 3.8f, SpireB, 250f, 1f),
            };

            const float Touch = 0.6f;   // a nose this far outside a rock's circle has touched it: the bumper's lead
            const float BotPad = 1.7f;  // bots keep this clear of a circle: half a car and some air
            // starts: turns tried in this order at SpawnPhases places of the ring, the first with SpawnClear metres free ahead of every car
            const float SpawnLook = 60f, SpawnClear = 45f;
            const int SpawnPhases = 8;
            static readonly float[] SpawnTurns = { 35f, 30f, 40f, 25f, 45f, 50f, 55f, 20f, 15f };

            const float FloorRadius = 98f;  // TronCalderaFloor is this round, the crater's foot stands on its last metres
            const float StopApothem = 91.2f;
            const int StopPieces = 36;
            const float CrackLift = 0.03f, HaloLift = 0.05f, FloodLift = 0.07f;
            // the edge: a wall solid to WallSolid with tongues of flame over it, and lava on the floor from it out to FloodReach radii
            const int EdgeSteps = 128;
            const float WallSolid = 1.3f, WallTop = 1.9f, WallFlame = 0.9f, FloodReach = 4f;
            const float CrackShine = 0.5f, LavaShine = 1.6f, HaloShine = 1.15f, EdgeShine = 1.5f, AlarmShine = 2f;
            // the same for this map's shaders, which multiply the light itself (a plain glow brightens the colour before it is made linear)
            const float CrackHeat = 0.45f, FallGlow = 2.2f, HaloGlow = 2f, EdgeGlow = 2f, AlarmGlow = 2.8f;
            const string ObsidianShader = "CarParty/Tron Caldera Obsidian", LavaShader = "CarParty/Tron Caldera Lava",
                EdgeShader = "CarParty/Tron Caldera Edge", CrackShader = "CarParty/Tron Caldera Cracks", RockShader = "CarParty/Tron Caldera Rock";

            static readonly Color Obsidian = new(0.035f, 0.035f, 0.045f);
            static readonly Color Basalt = new(0.17f, 0.17f, 0.19f);
            static readonly Color Lava = new(1f, 0.5f, 0.1f);
            static readonly Color Alarm = new(1f, 0.13f, 0.05f);
            static readonly Color Haze = new(0.3f, 0.095f, 0.045f);
            static readonly Color Smoke = new(0.075f, 0.028f, 0.03f);

            static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), SurfaceStrengthId = Shader.PropertyToID("_SurfaceStrength"),
                FinishId = Shader.PropertyToID("_Finish"), WeatheringId = Shader.PropertyToID("_Weathering"),
                SmoothnessId = Shader.PropertyToID("_Smoothness"), HotId = Shader.PropertyToID("_Hot"), GlowId = Shader.PropertyToID("_Glow"),
                TintId = Shader.PropertyToID("_Color"), ScaleId = Shader.PropertyToID("_Scale"), SwirlId = Shader.PropertyToID("_Swirl"),
                CenterId = Shader.PropertyToID("_Center"), EdgeRadiusId = Shader.PropertyToID("_EdgeRadius"),
                EdgeColorId = Shader.PropertyToID("_EdgeColor");

            // ArenaKit's see-through material, kept to copy from: the copies are this map's own to free
            static Material fadeSource;

            readonly List<Object> owned = new();
            readonly Dictionary<int, (float turn, float phase)> starts = new();
            // plain materials, each only where this map's shader for it is missing
            Material glass, crackGlow, lavaGlow, haloGlow, edgeGlow;
            // this map's shaders
            Material obsidian, crackHeat, lavaFlow, haloLava, edgeLava, hotRock;
            Color crackTint, lavaTint;
            Transform edgeRing;
            float shownEdge = -1f, shownWarn = -1f;

            public override Color EdgeColor => Lava;
            public override bool OwnEdge => true;
            public override string TipKey => "mode.tron.tip.caldera";

            // ember light: warm and a little dark, the trails and the lava carry the picture
            public override ScreenGrade? Grade => new ScreenGrade
            {
                Temperature = 14f, Tint = 4f, Saturation = 6f, Contrast = 10f, Exposure = -0.1f, Vignette = 0.16f,
                Filter = new Color(1.04f, 0.97f, 0.92f),
            };

            public override bool PastEdge(Vector2 p, float edge) => p.sqrMagnitude > edge * edge;

            public override float RoomToEdge(Vector2 p, float edge) => edge - p.magnitude;

            // where the ray leaves the circle; from past the edge it is the way back in, or 0 heading out
            public override float RayToEdge(Vector2 p, Vector2 d, float edge, float best)
            {
                float along = Vector2.Dot(p, d);
                float root = along * along - p.sqrMagnitude + edge * edge;
                return Mathf.Min(best, root > 0f ? Mathf.Max(0f, Mathf.Sqrt(root) - along) : 0f);
            }

            public override bool HitsObstacle(Vector2 nose, Vector2 middle)
            {
                foreach (var rock in Rocks)
                {
                    float reach = rock.Radius + Touch;
                    if ((nose - rock.At).sqrMagnitude < reach * reach || (middle - rock.At).sqrMagnitude < reach * reach) return true;
                }
                return false;
            }

            // a bot already inside a rock's margin is stopped only by heading further in
            public override float RayToObstacle(Vector2 p, Vector2 d, float best)
            {
                foreach (var rock in Rocks)
                {
                    Vector2 to = rock.At - p;
                    float ahead = Vector2.Dot(to, d);
                    if (ahead <= 0f) continue;
                    float reach = (rock.Radius + BotPad) * (rock.Radius + BotPad);
                    float aside = to.sqrMagnitude - ahead * ahead;
                    if (aside >= reach) continue;
                    best = Mathf.Min(best, Mathf.Max(0f, ahead - Mathf.Sqrt(reach - aside)));
                }
                return best;
            }

            /// <summary>The usual ring, turned round and every car turned aside by the same angles: the first of <see cref="SpawnTurns"/> that gives them all a long run clear of the rocks</summary>
            public override Pose? SpawnPose(int rank, int count)
            {
                count = Mathf.Max(1, count);
                float ring = count == 1 ? 0f : Mode.half * 0.62f;
                if (!starts.TryGetValue(count, out var start)) starts[count] = start = ClearStart(count, ring);
                Vector3 outward = Outward(rank, count, start.phase);
                return new Pose(Mode.center + outward * ring + Vector3.up * 0.6f, ArenaKit.Flat(Quaternion.Euler(0f, start.turn, 0f) * -outward));
            }

            (float turn, float phase) ClearStart(int count, float ring)
            {
                (float turn, float phase) pick = (SpawnTurns[0], 0f);
                float longest = -1f;
                foreach (float turn in SpawnTurns)
                    for (int step = 0; step < SpawnPhases; step++)
                    {
                        float phase = step / (float)SpawnPhases / count * Mathf.PI * 2f;
                        float run = SpawnLook;
                        for (int r = 0; r < count; r++)
                        {
                            Vector3 from = Outward(r, count, phase);
                            Vector3 heading = Quaternion.Euler(0f, turn, 0f) * -from;
                            run = Mathf.Min(run, RayToObstacle(new Vector2(from.x, from.z) * ring, new Vector2(heading.x, heading.z), SpawnLook));
                        }
                        if (run <= longest + 0.01f) continue;
                        longest = run;
                        pick = (turn, phase);
                        if (longest >= SpawnClear) return pick;
                    }
                return pick;
            }

            static Vector3 Outward(int rank, int count, float phase)
            {
                float angle = rank / (float)count * Mathf.PI * 2f + phase;
                return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }

            public override void Build()
            {
                Dispose();
                Vector3 c = Mode.center;
                Transform root = Mode.root;

                // cars drive on the box; the model in it is the obsidian disc
                var floor = ArenaKit.Box(root, "Floor", c + Vector3.down * 0.5f, new Vector3(FloorRadius * 2f, 1f, FloorRadius * 2f), Obsidian,
                    art: "TronCalderaFloor");
                Glassy(floor, c);
                Cracks(Scenery(root, "TronCalderaCracks", c + Vector3.up * CrackLift), c);
                var crater = Scenery(root, "TronCalderaCrater", c);
                Heated(crater, c);
                Falls(Scenery(root, "TronCalderaLava", c));

                StopWall(root, c, !crater);
                foreach (var rock in Rocks) Heated(Stand(root, c, rock), c);
                Halos(root, c);
                EdgeRing(root, c);
                Weather(root, c);

                // under ash: a dim red sun high enough that the rim throws no shadow on the floor, ember light from below
                var air = new GameObject("Atmosphere");
                air.transform.SetParent(root, false);
                air.transform.position = c;
                air.AddComponent<DriftAtmosphere>().Within(700f).ClearToSky().Sky(SkyStyle.Dusk)
                    .Configure(new Vector3(62f, 140f, 0f), new Color(1f, 0.55f, 0.36f), 0.6f, Haze, 0.0021f, Smoke,
                        new Color(0.34f, 0.2f, 0.17f), new Color(0.34f, 0.17f, 0.11f), new Color(0.3f, 0.1f, 0.04f), 1f);
            }

            // looks only: the model at its own size, no shadow thrown (scenery far off, flat marks on the floor)
            static GameObject Scenery(Transform root, string key, Vector3 at)
            {
                var model = ArenaKit.Place(root, key, at, Quaternion.identity);
                if (!model) return null;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return model;
            }

            // black glass: the disc's plates keep their palette shades. Obsidian that mirrors the lava ring; without that shader the
            // palette's own material, flat and smooth instead of each colour's own surface
            void Glassy(GameObject floor, Vector3 c)
            {
                var plain = floor.GetComponent<Renderer>();
                foreach (var r in floor.GetComponentsInChildren<Renderer>())
                {
                    if (r == plain) continue;
                    if (!obsidian && !glass)
                    {
                        var palette = r.sharedMaterial;
                        if (!palette) return;
                        var shader = Shader.Find(ObsidianShader);
                        var tones = palette.HasProperty(BaseMapId) ? palette.GetTexture(BaseMapId) : null;
                        if (shader && tones)
                        {
                            obsidian = Own(new Material(shader) { name = "CalderaObsidian" });
                            obsidian.SetTexture(BaseMapId, tones);
                            obsidian.SetVector(CenterId, c);
                            obsidian.SetFloat(EdgeRadiusId, Mode.half);
                            obsidian.SetColor(EdgeColorId, Bright(Lava, EdgeShine));
                        }
                        else
                        {
                            if (!palette.HasProperty(SurfaceStrengthId)) return;
                            glass = Own(new Material(palette) { name = "CalderaObsidian" });
                            glass.SetFloat(SurfaceStrengthId, 0f);
                            glass.SetFloat(FinishId, 0f);
                            glass.SetFloat(WeatheringId, 0f);
                            glass.SetFloat(SmoothnessId, 0.5f);
                        }
                    }
                    r.sharedMaterial = obsidian ? obsidian : glass;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // the cracks smoulder, a slow pulse of heat running out along them; their palette colours are the tones
            void Cracks(GameObject model, Vector3 c)
            {
                if (!model) return;
                var shader = Shader.Find(CrackShader);
                if (!shader)
                {
                    crackGlow = Glowing(model, CrackShine, -30, out crackTint);
                    return;
                }
                var tones = Tones(model);
                var tint = tones ? Color.white : Lava;
                tint.a = 0.9f;
                crackHeat = Own(new Material(shader) { name = "CalderaCracks" });
                if (tones) crackHeat.SetTexture(BaseMapId, tones);
                crackHeat.SetColor(TintId, tint);
                crackHeat.SetFloat(GlowId, CrackHeat);
                crackHeat.SetVector(CenterId, c);
                crackHeat.SetFloat(EdgeRadiusId, Mode.half);
                Show(model, crackHeat, -30);
            }

            // the falls run: crust riding down on the melt. Their flow is a second UV set in the model, which an older export lacks
            void Falls(GameObject model)
            {
                if (!model) return;
                var shader = Shader.Find(LavaShader);
                if (!shader || !HasFlow(model))
                {
                    lavaGlow = Glowing(model, LavaShine, 0, out lavaTint);
                    return;
                }
                lavaFlow = Own(new Material(shader) { name = "CalderaLava" });
                lavaFlow.SetColor(HotId, Lava);
                lavaFlow.SetFloat(GlowId, FallGlow);
                Show(model, lavaFlow, 0);
            }

            static bool HasFlow(GameObject model)
            {
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                    if (!filter.sharedMesh || !filter.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)) return false;
                return true;
            }

            // rock that glows at its foot from the lava it stands by: the palette's colours on this map's rock shader
            // (clean paint with that heat added)
            void Heated(GameObject model, Vector3 c)
            {
                if (!model) return;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (!hotRock)
                    {
                        var palette = r.sharedMaterial;
                        var shader = Shader.Find(RockShader);
                        var tones = palette && palette.HasProperty(BaseMapId) ? palette.GetTexture(BaseMapId) : null;
                        if (!shader || !tones) return;
                        hotRock = Own(new Material(shader) { name = "CalderaRock" });
                        hotRock.SetTexture(BaseMapId, tones);
                        hotRock.SetVector(CenterId, c);
                        hotRock.SetFloat(EdgeRadiusId, Mode.half);
                    }
                    r.sharedMaterial = hotRock;
                }
            }

            // the model shown glowing, its palette colours kept as the glow's tones (no palette: plain lava colour)
            Material Glowing(GameObject model, float shine, int order, out Color tint)
            {
                tint = Lava;
                if (!model) return null;
                var tones = Tones(model);
                if (tones) tint = Color.white;
                tint.a = 0.9f;
                var glow = Glow(tint, shine);
                if (tones) glow.SetTexture(BaseMapId, tones);
                Show(model, glow, order);
                return glow;
            }

            // the palette picture the model's parts are mapped onto
            static Texture Tones(GameObject model)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var palette = r.sharedMaterial;
                    if (palette && palette.HasProperty(BaseMapId)) return palette.GetTexture(BaseMapId);
                }
                return null;
            }

            static void Show(GameObject model, Material material, int order)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = material;
                    r.receiveShadows = false;
                    r.sortingOrder = order;
                }
            }

            // a colour past full brightness, as ArenaKit.SetGlow makes it
            static Color Bright(Color color, float shine) => new(color.r * shine, color.g * shine, color.b * shine, 1f);

            // lava drawn by this map's edge shader (the ring and its flood, the rocks' rings); null without the shader
            Material LavaSheet(string name, Vector3 c, float glow, float plate, float swirl)
            {
                var shader = Shader.Find(EdgeShader);
                if (!shader) return null;
                var material = Own(new Material(shader) { name = name });
                material.SetColor(HotId, Lava);
                material.SetFloat(GlowId, glow);
                material.SetFloat(ScaleId, plate);
                material.SetFloat(SwirlId, swirl);
                material.SetVector(CenterId, c);
                return material;
            }

            Material Glow(Color color, float shine)
            {
                if (!fadeSource) fadeSource = ArenaKit.Fade(Color.white);
                var material = Own(new Material(fadeSource) { name = "CalderaGlow" });
                ArenaKit.SetGlow(material, color, shine);
                return material;
            }

            // what stops a car that got past the lava: straight pieces just outside the edge's first place, hidden behind the crater's foot
            static void StopWall(Transform root, Vector3 c, bool bare)
            {
                const float thick = 2f, tall = 12f;
                float length = 2f * (StopApothem + thick) * Mathf.Tan(Mathf.PI / StopPieces) + 0.5f;
                for (int i = 0; i < StopPieces; i++)
                {
                    float a = i * Mathf.PI * 2f / StopPieces;
                    var outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var piece = ArenaKit.Box(root, "EdgeStop", c + outward * (StopApothem + thick * 0.5f) + Vector3.up * (tall * 0.5f - 0.25f),
                        new Vector3(length, tall, thick), Basalt, Quaternion.LookRotation(outward));
                    piece.GetComponent<Renderer>().enabled = bare;
                }
            }

            // a rock's model fitted to its circle (null without one: a plain column stands in); no collider, the circle is what kills
            static GameObject Stand(Transform root, Vector3 c, Rock rock)
            {
                var (key, radius, height) = RockModels[rock.Model];
                Vector3 at = c + new Vector3(rock.At.x, 0f, rock.At.y);
                float wide = rock.Radius / radius;
                var model = ArenaKit.Place(root, key, at, Quaternion.Euler(0f, rock.Yaw, 0f));
                if (model) model.transform.localScale = new Vector3(wide, rock.Tall, wide);
                else ArenaKit.Cylinder(root, "Rock", at + Vector3.up * (height * rock.Tall * 0.5f), rock.Radius * 2f, height * rock.Tall, Basalt);
                return model;
            }

            // a hot ring on the floor round each rock, about where touching it kills: a band of melt that fades out to both sides
            void Halos(Transform root, Vector3 c)
            {
                haloLava = LavaSheet("CalderaHalo", c, HaloGlow, 0.8f, 0f);
                if (!haloLava) haloGlow = Glow(new Color(Lava.r, Lava.g, Lava.b, 0.9f), HaloShine);
                var v = new List<Vector3>();
                var k = new List<Color>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                foreach (var rock in Rocks)
                {
                    float inner = rock.Radius + Touch * 0.5f - 0.15f, outer = inner + 0.3f;
                    (float radius, float solid)[] rings = { (inner - 0.25f, 0f), (inner, 1f), (outer, 1f), (outer + 0.35f, 0f) };
                    var middle = new Vector3(rock.At.x, HaloLift, rock.At.y);
                    int first = v.Count;
                    const int steps = 28;
                    for (int i = 0; i < steps; i++)
                    {
                        float a = i * Mathf.PI * 2f / steps;
                        var u = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                        foreach (var (radius, solid) in rings)
                        {
                            v.Add(middle + u * radius);
                            k.Add(new Color(1f, 1f, 1f, solid));
                            uv.Add(new Vector2(0f, 1f));
                        }
                    }
                    for (int i = 0; i < steps; i++)
                        for (int ring = 0; ring + 1 < rings.Length; ring++)
                        {
                            int a = first + i * rings.Length + ring, b = first + (i + 1) % steps * rings.Length + ring;
                            Up(t, a, a + 1, b + 1, b);
                        }
                }
                MeshObject(root, "RockHalos", c, v, k, uv, t, haloLava ? haloLava : haloGlow, -20);
            }

            // unit circle, scaled to the edge every frame: the wall and its flames, a white-hot lip at its foot, and the lava that
            // has taken the floor behind it. The far end of the flood always lies under the crater's rock (FloodReach radii out).
            // For the edge shader each point also says (UV) whether it is wall (x 1) or floor (x 0) and how much of the lava there
            // is open melt (y): all of it at the wall, crusting over further out.
            void EdgeRing(Transform root, Vector3 c)
            {
                edgeLava = LavaSheet("CalderaEdge", c, EdgeGlow, 2.6f, 0.012f);
                if (!edgeLava) edgeGlow = Glow(new Color(Lava.r, Lava.g, Lava.b, 0.9f), EdgeShine);
                var v = new List<Vector3>();
                var k = new List<Color>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                var random = new System.Random(4242);
                for (int i = 0; i < EdgeSteps; i++)
                {
                    float a = i * Mathf.PI * 2f / EdgeSteps;
                    var u = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    v.Add(u);
                    k.Add(Color.white);
                    v.Add(u + Vector3.up * WallSolid);
                    k.Add(new Color(1f, 1f, 1f, 0.9f));
                    v.Add(u + Vector3.up * (WallTop + (float)random.NextDouble() * WallFlame));
                    k.Add(new Color(1f, 0.8f, 0.6f, 0f));
                    for (int n = 0; n < 3; n++) uv.Add(Vector2.one);
                }
                for (int i = 0; i < EdgeSteps; i++)
                {
                    int a = i * 3, b = (i + 1) % EdgeSteps * 3;
                    Up(t, a, a + 1, b + 1, b);
                    Up(t, b, b + 1, a + 1, a);
                    Up(t, a + 1, a + 2, b + 2, b + 1);
                    Up(t, b + 1, b + 2, a + 2, a + 1);
                }

                float[] reach = { 1f, 1.03f, 1.1f, 1.22f, 1.45f, 1.9f, 2.7f, FloodReach };
                int first = v.Count;
                for (int ring = 0; ring < reach.Length; ring++)
                    for (int i = 0; i < EdgeSteps; i++)
                    {
                        float a = i * Mathf.PI * 2f / EdgeSteps;
                        v.Add(new Vector3(Mathf.Sin(a) * reach[ring], FloodLift, Mathf.Cos(a) * reach[ring]));
                        // crusted over further from the wall, darker patches in it
                        float heat = ring < 2 ? 1f : Mathf.Lerp(0.5f, 0.3f, ring / (reach.Length - 1f)) * (0.7f + 0.3f * (float)random.NextDouble());
                        k.Add(ring < 2 ? new Color(1f, 1f, 1f, 0.95f) : new Color(heat, heat * 0.8f, heat * 0.7f, 0.86f));
                        uv.Add(new Vector2(0f, ring < 2 ? 1f : heat * 1.3f));
                    }
                for (int ring = 0; ring + 1 < reach.Length; ring++)
                    for (int i = 0; i < EdgeSteps; i++)
                    {
                        int a = first + ring * EdgeSteps + i, b = first + ring * EdgeSteps + (i + 1) % EdgeSteps;
                        Up(t, a, a + EdgeSteps, b + EdgeSteps, b);
                    }
                edgeRing = MeshObject(root, "EdgeLight", c, v, k, uv, t, edgeLava ? edgeLava : edgeGlow, -10).transform;
                edgeRing.localScale = new Vector3(Mode.half, 1f, Mode.half);
                shownEdge = shownWarn = -1f;
            }

            // embers off the moat and the crater's foot, a few over the floor
            static void Weather(Transform root, Vector3 c)
            {
                var rim = ArenaWeather.Embers(root, c + Vector3.up, Vector3.one, 50f);
                if (rim && rim.TryGetComponent(out ParticleSystem ps))
                {
                    var main = ps.main;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1f);
                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.rotation = new Vector3(90f, 0f, 0f);
                    shape.radius = 98f;
                    shape.radiusThickness = 0.09f;
                    ps.Clear();
                    ps.Simulate(main.duration, true, true);
                    ps.Play();
                }
                ArenaWeather.Embers(root, c + Vector3.up * 0.3f, new Vector3(150f, 0.2f, 150f), 6f);
            }

            public override void ShowEdge(float edge, bool closing)
            {
                if (edgeRing && !Mathf.Approximately(edge, shownEdge))
                {
                    shownEdge = edge;
                    edgeRing.localScale = new Vector3(edge, 1f, edge);
                    // the glass mirrors the ring where it stands now; cracks and rocks warm as it reaches them
                    if (obsidian) obsidian.SetFloat(EdgeRadiusId, edge);
                    if (crackHeat) crackHeat.SetFloat(EdgeRadiusId, edge);
                    if (hotRock) hotRock.SetFloat(EdgeRadiusId, edge);
                }
                // lava orange, beating to an angry red while it closes in
                float warn = closing ? 0.5f + 0.5f * Mathf.Sin(Time.time * 3f) : 0f;
                if (Mathf.Approximately(warn, shownWarn)) return;
                shownWarn = warn;
                var color = Color.Lerp(Lava, Alarm, warn);
                float shine = Mathf.Lerp(EdgeShine, AlarmShine, warn);
                if (edgeGlow) ArenaKit.SetGlow(edgeGlow, new Color(color.r, color.g, color.b, 0.9f), shine);
                if (edgeLava)
                {
                    edgeLava.SetColor(HotId, color);
                    edgeLava.SetFloat(GlowId, Mathf.Lerp(EdgeGlow, AlarmGlow, warn));
                }
                if (obsidian) obsidian.SetColor(EdgeColorId, Bright(color, shine));
            }

            // the plain glows breathe from here: slow and slight on the floor's cracks, livelier on the falls. This map's shaders
            // move by themselves.
            public override void Frame()
            {
                if (!crackGlow && !lavaGlow && !haloGlow) return;
                float t = Time.time;
                if (crackGlow) ArenaKit.SetGlow(crackGlow, crackTint, CrackShine * (0.85f + 0.15f * Mathf.Sin(t * 0.7f)));
                if (lavaGlow) ArenaKit.SetGlow(lavaGlow, lavaTint, LavaShine * (0.8f + 0.4f * Mathf.PerlinNoise(t * 0.6f, 2.7f)));
                if (haloGlow) ArenaKit.SetGlow(haloGlow, new Color(Lava.r, Lava.g, Lava.b, 0.9f), HaloShine * (0.9f + 0.1f * Mathf.Sin(t * 1.9f)));
            }

            public override void Dispose()
            {
                foreach (var thing in owned)
                {
                    if (!thing) continue;
                    if (Application.isPlaying) Object.Destroy(thing);
                    else Object.DestroyImmediate(thing);
                }
                owned.Clear();
                glass = crackGlow = lavaGlow = haloGlow = edgeGlow = null;
                obsidian = crackHeat = lavaFlow = haloLava = edgeLava = hotRock = null;
                edgeRing = null;
            }

            T Own<T>(T thing) where T : Object
            {
                owned.Add(thing);
                return thing;
            }

            // a plain mesh for a see-through unlit material: no normals, no shadow; drawn before the trails (order under 0)
            GameObject MeshObject(Transform root, string name, Vector3 at, List<Vector3> vertices, List<Color> colors, List<Vector2> uvs,
                List<int> triangles, Material material, int order)
            {
                var mesh = Own(new Mesh { name = name });
                mesh.SetVertices(vertices);
                if (colors != null) mesh.SetColors(colors);
                if (uvs != null) mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = at;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = order;
                return go;
            }

            // a quad seen from above when a, b, c, d go: inner, outer, next outer, next inner (angles run from +z towards +x)
            static void Up(List<int> t, int a, int b, int c, int d)
            {
                t.Add(a); t.Add(b); t.Add(c);
                t.Add(a); t.Add(c); t.Add(d);
            }
        }
    }
}
