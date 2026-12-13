using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class TronMode
    {
        /// <summary>Neon Şehir: a rooftop plaza in the rain at night, towers and signs all round. The vents, kiosks and service buildings standing on it are deadly: each is a line of <see cref="Obstacles"/>, which places its model and judges the hits.</summary>
        sealed class NeonCityMap : Map
        {
            enum Kind { Vent, Kiosk, Block, Unit }

            // measures of the models (ArtSource/Maps/_build/TronCity.py): made for an edge 90 out; half footprint (across, along) and height by kind
            const float ModelHalf = 90f, ModelDeck = 104f;
            static readonly string[] Keys = { "TronCityVent", "TronCityKiosk", "TronCityBlock", "TronCityUnit" };
            static readonly Vector2[] Halves = { new(1.5f, 1.5f), new(2.5f, 4.5f), new(5f, 5f), new(2f, 6f) };
            static readonly float[] Heights = { 3.2f, 4.3f, 9f, 3f };

            // a nose or middle this near a wall is a hit (the glowing line on the ground round each one); bots' rays keep a car's width off
            const float KillPad = 0.8f, BotPad = 1.6f;

            // starts on a ring that no obstacle comes near (they keep within 41 m or beyond 66 m of the middle), each with this much clear run ahead
            const float SpawnRing = 54f, SpawnRun = 45f;
            static readonly float[] SpawnTurns = { 35f, 25f, 45f, 15f, 55f, 5f, 65f };

            readonly struct Obstacle
            {
                public readonly Kind kind;
                public readonly Vector2 at, half, right, forward;
                public readonly float yaw;

                public Obstacle(Kind kind, float x, float z, float yaw)
                {
                    this.kind = kind;
                    this.yaw = yaw;
                    at = new Vector2(x, z);
                    half = Halves[(int)kind];
                    float r = yaw * Mathf.Deg2Rad;
                    right = new Vector2(Mathf.Cos(r), -Mathf.Sin(r));
                    forward = new Vector2(Mathf.Sin(r), Mathf.Cos(r));
                }

                Vector2 Local(Vector2 p) => new(Vector2.Dot(p - at, right), Vector2.Dot(p - at, forward));

                public bool Holds(Vector2 p, float pad)
                {
                    Vector2 l = Local(p);
                    return Mathf.Abs(l.x) < half.x + pad && Mathf.Abs(l.y) < half.y + pad;
                }

                /// <summary>Where a ray (d normalised) meets the box grown by pad: 0 from inside it</summary>
                public bool Ray(Vector2 p, Vector2 d, float pad, out float t)
                {
                    Vector2 o = Local(p), v = new(Vector2.Dot(d, right), Vector2.Dot(d, forward));
                    float near = float.NegativeInfinity, far = float.PositiveInfinity;
                    t = 0f;
                    for (int axis = 0; axis < 2; axis++)
                    {
                        float h = half[axis] + pad;
                        if (Mathf.Abs(v[axis]) < 1e-5f)
                        {
                            if (Mathf.Abs(o[axis]) >= h) return false;
                            continue;
                        }
                        float a = (-h - o[axis]) / v[axis], b = (h - o[axis]) / v[axis];
                        near = Mathf.Max(near, Mathf.Min(a, b));
                        far = Mathf.Min(far, Mathf.Max(a, b));
                    }
                    if (near > far || far < 0f) return false;
                    t = Mathf.Max(0f, near);
                    return true;
                }
            }

            // (x, z) from the middle and yaw: four vents inside the last arena, a kiosk on each boulevard, a building in each quarter, a cooling unit by each side
            static readonly Obstacle[] Obstacles =
            {
                new(Kind.Vent, 15f, 15f, 0f), new(Kind.Vent, -15f, 15f, 0f), new(Kind.Vent, -15f, -15f, 0f), new(Kind.Vent, 15f, -15f, 0f),
                new(Kind.Kiosk, 38f, 0f, 0f), new(Kind.Kiosk, -38f, 0f, 0f), new(Kind.Kiosk, 0f, 38f, 90f), new(Kind.Kiosk, 0f, -38f, 90f),
                new(Kind.Block, 52f, 52f, 45f), new(Kind.Block, -52f, 52f, 45f), new(Kind.Block, -52f, -52f, 45f), new(Kind.Block, 52f, -52f, 45f),
                new(Kind.Unit, 74f, 20f, 0f), new(Kind.Unit, -20f, 74f, 90f), new(Kind.Unit, -74f, -20f, 0f), new(Kind.Unit, 20f, -74f, 90f),
            };

            static readonly Color Deadly = new(1f, 0.22f, 0.84f);
            static readonly Color Building = new(0.14f, 0.15f, 0.18f);
            static readonly Color HeadLight = new(0.75f, 0.95f, 1f), TailLight = new(1f, 0.32f, 0.2f);
            static readonly Color RainColor = new(0.72f, 0.82f, 1f, 0.22f);
            static readonly Color Haze = new(0.09f, 0.05f, 0.155f);

            // this map's own shaders (Resources/Shaders/TronCity*.shader); without one, the look it took the place of
            const string FloorShader = "CarParty/Tron City Floor", GlowShader = "CarParty/Tron City Glow";

            // the wet floor: how strongly the signs show in it, their colours, how far out and how high the model's signs stand (model metres)
            const float SignsInWet = 0.4f, SignsOut = 125f, SignsTop = 170f, SignStreak = 13f;
            static readonly Color SignA = new(1f, 0.17f, 0.84f), SignB = new(0.13f, 0.9f, 1f), SignC = new(0.48f, 0.24f, 1f);
            static readonly Color Asphalt = new Color32(0x1C, 0x1C, 0x1E, 0xFF);
            // rain rings: cell (m), drops a second in a cell, strength; their glint
            const float RippleSize = 1.5f, RippleRate = 0.9f, RippleStrength = 0.4f;
            static readonly Color RippleGlint = new(0.1f, 0.13f, 0.2f);
            // puddles from noise, for a floor model that brings none of its own
            const float NoisePuddles = 0.45f;

            // what shines: brightness of the skyline's lights and of the obstacles', share of windows dark at a time, seconds between a window's changes
            const float CityGlow = 1.1f, AccentGlow = 0.8f, WindowsDark = 0.14f, WindowSwitch = 9f;
            // haze over the far towers (from, full by: metres from the eye; how thick), the kill line's brightness and pulse
            const float HazeFrom = 110f, HazeTo = 460f, HazeMost = 0.6f, KillGlow = 1.2f, KillPulse = 0.5f, KillSpeed = 3f;

            // lights of flying cars: along the streets round the deck, between the rows of towers and one lane over the plaza
            static readonly (Vector3 from, Vector3 to, float speed, int cars, bool tail)[] Lanes =
            {
                (new(-112f, 24f, 111f), new(112f, 24f, 111f), 26f, 3, false),
                (new(112f, 31f, 108f), new(-112f, 31f, 108f), 22f, 2, true),
                (new(-111f, 27f, 112f), new(-111f, 27f, -112f), 28f, 3, false),
                (new(111f, 34f, -112f), new(111f, 34f, 112f), 24f, 2, true),
                (new(-170f, 118f, -169f), new(170f, 118f, -169f), 40f, 3, false),
                (new(169f, 124f, 170f), new(169f, 124f, -170f), 36f, 3, true),
                (new(-110f, 64f, -70f), new(110f, 70f, 80f), 30f, 2, false),
            };
            static readonly Vector3 FlyerSize = new(1.8f, 0.6f, 5f);
            const float FlyerFade = 14f;

            const float RainAbove = 16f, RainSpeed = 26f, RainAcross = 64f, RainRate = 1100f;

            // all made once and kept, never destroyed (ArenaKit's are not ours to destroy, the map's own follow the same rule)
            static Material cityLook, accentLook, headLook, tailLook, rainLook, wetLook;
            static Material floorOwn, cityOwn, accentOwn;

            struct Flyer
            {
                public Transform body;
                public Vector3 from, along;
                public float length, speed, offset;
            }

            readonly List<Flyer> flyers = new();
            Transform rain;

            public override Color EdgeColor => Deadly;
            public override string TipKey => "mode.tron.tip.city";

            // cold violet night, kept as calm as the mode's own grade
            public override ScreenGrade? Grade => new ScreenGrade
            {
                Temperature = -10f, Tint = 9f, Saturation = 6f, Contrast = 8f, Exposure = -0.12f, Vignette = 0.15f,
                Filter = new Color(0.99f, 0.95f, 1.04f),
            };

            public override void Build()
            {
                Vector3 c = Mode.center;
                Transform root = Mode.root;
                float k = Mode.half / ModelHalf;

                // the floor cars drive on; the deck's model is drawn in its place
                float size = Mathf.Max(ModelDeck * k, Mode.half + 6f) * 2f;
                var floor = ArenaKit.Box(root, "Floor", c - Vector3.up * 0.5f, new Vector3(size, 1f, size), Floor);
                var deck = Scenery(root, "TronCityFloor", c, k);
                Texture palette = deck ? PaletteOf(deck) : null;
                if (deck)
                {
                    floor.GetComponent<Renderer>().enabled = false;
                    Wet(deck, palette, c, k);
                }

                var skyline = Scenery(root, "TronCitySkyline", c, k);
                var windows = skyline ? Scenery(root, "TronCitySkylineGlow", c, k) : null;
                if (windows && palette) Unlit(windows, Glowing(ref cityOwn, palette, CityGlow, HazeMost) ?? Shine(ref cityLook, palette, CityGlow));
                Material accent = palette ? Glowing(ref accentOwn, palette, AccentGlow, 0f) ?? Shine(ref accentLook, palette, AccentGlow) : null;

                // looks only: a car is taken out by HitsObstacle, nothing here has a collider
                foreach (var o in Obstacles)
                {
                    Vector3 at = c + new Vector3(o.at.x, 0f, o.at.y);
                    var turn = Quaternion.Euler(0f, o.yaw, 0f);
                    string key = Keys[(int)o.kind];
                    Vector2 model = Halves[(int)o.kind];
                    float height = Heights[(int)o.kind];
                    var scale = new Vector3(o.half.x / model.x, 1f, o.half.y / model.y);
                    var body = ArenaKit.Place(root, key, at, turn);
                    if (!body)
                    {
                        ArenaKit.Box(root, key, at + Vector3.up * height * 0.5f, new Vector3(o.half.x * 2f, height, o.half.y * 2f), Building, turn, collider: false);
                        continue;
                    }
                    body.transform.localScale = scale;
                    var lights = ArenaKit.Place(root, key + "Glow", at, turn);
                    if (!lights) continue;
                    lights.transform.localScale = scale;
                    if (accent) Unlit(lights, accent);
                }

                Flyers(root, c);
                Rain(root, c);
                Air(root, c);
            }

            static GameObject Scenery(Transform root, string key, Vector3 at, float k)
            {
                var model = ArenaKit.Place(root, key, at, Quaternion.identity);
                if (!model) return null;
                model.transform.localScale = new Vector3(k, 1f, k);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return model;
            }

            static Texture PaletteOf(GameObject model)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    if (r.sharedMaterial && r.sharedMaterial.mainTexture) return r.sharedMaterial.mainTexture;
                return null;
            }

            // a material of one of this map's shaders, made once, on the palette; null (never a dead object) without the shader or where it does not run
            static Material Own(ref Material look, string shader, Texture palette)
            {
                if (!look)
                {
                    look = null;
                    var found = Shader.Find(shader);
                    if (!found || !found.isSupported) return null;
                    look = new Material(found) { name = shader.Substring(shader.LastIndexOf('/') + 1) };
                }
                look.SetTexture("_BaseMap", palette);
                return look;
            }

            // rain on asphalt: rings, puddles and the signs showing in the wet (TronCityFloor.shader); without it the palette with a wet sheen
            static void Wet(GameObject deck, Texture palette, Vector3 middle, float k)
            {
                var look = palette ? Own(ref floorOwn, FloorShader, palette) : null;
                if (look)
                {
                    // the model marks its puddles in UV1
                    bool puddles = false;
                    foreach (var f in deck.GetComponentsInChildren<MeshFilter>())
                        puddles |= f.sharedMesh && f.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
                    look.SetVector("_Middle", middle);
                    look.SetColor("_Asphalt", Asphalt);
                    look.SetFloat("_NoisePuddles", puddles ? 0f : NoisePuddles);
                    look.SetFloat("_RippleSize", RippleSize);
                    look.SetFloat("_RippleRate", RippleRate);
                    look.SetFloat("_RippleStrength", RippleStrength);
                    look.SetColor("_RippleGlint", RippleGlint);
                    look.SetFloat("_Reflect", SignsInWet);
                    look.SetColor("_NeonA", SignA);
                    look.SetColor("_NeonB", SignB);
                    look.SetColor("_NeonC", SignC);
                    look.SetFloat("_WallDistance", SignsOut * k);
                    look.SetFloat("_ColumnWidth", SignStreak * k);
                    look.SetFloat("_SignTop", SignsTop);
                    foreach (var r in deck.GetComponentsInChildren<Renderer>()) r.sharedMaterial = look;
                    return;
                }
                foreach (var r in deck.GetComponentsInChildren<Renderer>())
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_Smoothness")) continue;
                    if (!wetLook)
                    {
                        wetLook = new Material(r.sharedMaterial) { name = "TronCityWet" };
                        wetLook.SetFloat("_Smoothness", 0.72f);
                    }
                    r.sharedMaterial = wetLook;
                }
            }

            // windows that go on and off, signs that pulse, the kill line that beats, haze over the far ones (TronCityGlow.shader); null without it
            static Material Glowing(ref Material look, Texture palette, float brightness, float haze)
            {
                var made = Own(ref look, GlowShader, palette);
                if (!made) return null;
                made.SetFloat("_Glow", brightness);
                made.SetFloat("_Dark", WindowsDark);
                made.SetFloat("_Switch", WindowSwitch);
                made.SetColor("_KillColor", new Color(Deadly.r * KillGlow, Deadly.g * KillGlow, Deadly.b * KillGlow));
                made.SetFloat("_KillPulse", KillPulse);
                made.SetFloat("_KillSpeed", KillSpeed);
                made.SetColor("_HazeColor", Haze);
                made.SetFloat("_HazeFrom", HazeFrom);
                made.SetFloat("_HazeTo", HazeTo);
                made.SetFloat("_Haze", haze);
                return made;
            }

            // without that shader they shine plainly: the palette's colours unlit, written to depth like the walls they sit on
            static Material Shine(ref Material look, Texture palette, float brightness)
            {
                if (!look)
                {
                    look = ArenaKit.Glow(Color.white, brightness);
                    look.SetFloat("_ZWrite", 1f);
                    look.renderQueue = (int)RenderQueue.GeometryLast;
                }
                look.SetTexture("_BaseMap", palette);
                return look;
            }

            static void Unlit(GameObject model, Material look)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = look;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            void Flyers(Transform root, Vector3 c)
            {
                flyers.Clear();
                if (!headLook) headLook = ArenaKit.Glow(HeadLight, 1.5f);
                if (!tailLook) tailLook = ArenaKit.Glow(TailLight, 1.5f);
                int n = 0;
                foreach (var lane in Lanes)
                {
                    Vector3 run = lane.to - lane.from;
                    float length = run.magnitude;
                    for (int i = 0; i < lane.cars; i++, n++)
                    {
                        var body = ArenaKit.Box(root, "FlyingCar", c + lane.from, FlyerSize, HeadLight, Quaternion.LookRotation(run), collider: false);
                        var renderer = body.GetComponent<Renderer>();
                        renderer.sharedMaterial = lane.tail ? tailLook : headLook;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                        // spread along the lane, not evenly
                        float offset = (i + 0.15f + 0.7f * Mathf.Repeat(n * 0.618f, 1f)) / lane.cars * length;
                        flyers.Add(new Flyer { body = body.transform, from = c + lane.from, along = run / length, length = length, speed = lane.speed, offset = offset });
                    }
                }
            }

            // thin streaks falling round the camera
            void Rain(Transform root, Vector3 c)
            {
                if (!rainLook) rainLook = ArenaKit.Fade(RainColor);
                var go = new GameObject("Rain");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(c + Vector3.up * RainAbove, Quaternion.Euler(90f, 0f, 0f));
                var system = go.AddComponent<ParticleSystem>();
                var main = system.main;
                main.loop = true;
                main.startLifetime = RainAbove / RainSpeed;
                main.startSpeed = new ParticleSystem.MinMaxCurve(RainSpeed - 2f, RainSpeed + 2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
                main.startColor = Color.white;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = Mathf.CeilToInt(RainRate * RainAbove / RainSpeed * 1.5f);
                var emission = system.emission;
                emission.rateOverTime = RainRate;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(RainAcross, RainAcross, 1f);
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1f;
                renderer.sharedMaterial = rainLook;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                rain = go.transform;
            }

            // overcast night over a lit city: a dim violet moon, haze that takes the far towers
            static void Air(Transform root, Vector3 c)
            {
                var at = new GameObject("Atmosphere");
                at.transform.SetParent(root, false);
                at.transform.position = c;
                at.AddComponent<DriftAtmosphere>().Within(900f).ClearToSky().Sky(SkyStyle.Overcast)
                    .Configure(new Vector3(62f, 40f, 0f), new Color(0.6f, 0.66f, 1f), 0.5f, Haze, 0.0021f,
                        new Color(0.025f, 0.02f, 0.06f), new Color(0.24f, 0.22f, 0.44f), new Color(0.32f, 0.18f, 0.36f), new Color(0.09f, 0.08f, 0.13f), 1f);
            }

            public override void Frame()
            {
                float now = Time.time;
                foreach (var f in flyers)
                {
                    if (!f.body) continue;
                    float along = Mathf.Repeat(f.offset + now * f.speed, f.length);
                    f.body.position = f.from + f.along * along;
                    // grows out of nothing at one end of its lane and back into it at the other
                    f.body.localScale = FlyerSize * Mathf.Clamp01(Mathf.Min(along, f.length - along) / FlyerFade);
                }
                var cam = Camera.main;
                if (!rain || !cam) return;
                Vector3 ahead = cam.transform.position + cam.transform.forward * 12f;
                rain.position = new Vector3(ahead.x, Mode.center.y + RainAbove, ahead.z);
            }

            public override void Dispose()
            {
                rain = null;
                flyers.Clear();
            }

            public override bool HitsObstacle(Vector2 nose, Vector2 middle)
            {
                foreach (var o in Obstacles)
                    if (o.Holds(nose, KillPad) || o.Holds(middle, KillPad)) return true;
                return false;
            }

            public override float RayToObstacle(Vector2 p, Vector2 d, float best)
            {
                foreach (var o in Obstacles)
                {
                    // already inside the bots' margin: only the wall itself counts, so there is a way out
                    float pad = o.Holds(p, BotPad) ? KillPad : BotPad;
                    if (o.Ray(p, d, pad, out float t) && t < best) best = t;
                }
                return best;
            }

            // the mode's own ring, on a clear radius; each car is turned the first way that gives it a long clear run
            public override Pose? SpawnPose(int rank, int count)
            {
                float angle = rank / (float)Mathf.Max(1, count) * Mathf.PI * 2f;
                Vector2 out_ = new(Mathf.Sin(angle), Mathf.Cos(angle));
                Vector2 at = count <= 1 ? Vector2.zero : out_ * Mathf.Min(SpawnRing, Mode.half * 0.62f);
                Vector2 heading = -out_;
                float most = -1f;
                foreach (float turn in SpawnTurns)
                {
                    Vector2 d = Rotate(-out_, turn);
                    float free = RayToObstacle(at, d, RayToSquare(at, d, Mode.half, SpawnRun));
                    if (free <= most) continue;
                    most = free;
                    heading = d;
                    if (free >= SpawnRun - 0.01f) break;
                }
                return new Pose(Mode.center + new Vector3(at.x, 0.6f, at.y), ArenaKit.Flat(new Vector3(heading.x, 0f, heading.y)));
            }
        }
    }
}
