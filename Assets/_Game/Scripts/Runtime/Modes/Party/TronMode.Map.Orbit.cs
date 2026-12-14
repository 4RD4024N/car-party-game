using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class TronMode
    {
        /// <summary>
        /// Yörünge: a hexagonal deck in orbit over a ringed gas giant. The deadly edge is a regular hexagon (flat sides facing x and the
        /// axes 60 degrees either side of it, corners on z); three relay pylons stand round the middle and asteroids drift round it on
        /// fixed circles, each where the shared clock puts it, so every machine sees and judges the same place.
        /// </summary>
        sealed class OrbitMap : Map
        {
            // measures of the models (ArtSource/Maps/_build/TronOrbit.py)
            const float WallIn = 92f, ModelPlanet = 100f, ModelRingIn = 130f, ModelRingOut = 215f, ModelPanel = 8f;

            // the map's own shaders (Resources/Shaders/TronOrbit*.shader); where one is missing the part keeps its plain material
            const string GiantShader = "CarParty/Tron Orbit Giant", RingsShader = "CarParty/Tron Orbit Rings",
                StarsShader = "CarParty/Tron Orbit Stars", DeckShader = "CarParty/Tron Orbit Deck", HazardShader = "CarParty/Tron Orbit Hazard";

            const float WallThick = 2.5f, WallHeight = 12f, FloorReach = 100f;
            const float Tan30 = 0.57735027f, Cos30 = 0.8660254f;
            static readonly Vector2[] Axes = { new(1f, 0f), new(0.5f, Cos30), new(-0.5f, Cos30) };

            // metres past an obstacle's own radius that still count: for the nose (a point), the car's middle (half its width) and a bot's rays
            const float NosePad = 0.5f, BodyPad = 0.9f, BotPad = 1.6f;

            // relay pylons: just outside the edge's last size, so the end game is clear
            const float PylonRadius = 1.5f, PylonRing = 30f;
            static readonly Vector2[] Pylons = { Ring(0f) * PylonRing, Ring(120f) * PylonRing, Ring(240f) * PylonRing };

            // asteroids: radius of the orbit (m), speed along it (m/s, + is counter-clockwise seen from above), the rock's radius,
            // how many share the orbit and where the first is at time 0 (degrees). The starts are on a ring between the first two
            static readonly (float radius, float speed, float size, int count, float phase)[] Orbits =
            {
                (40f, 2.8f, 2.6f, 2, 40f),
                (70f, -3.6f, 3.4f, 3, 130f),
                (82f, 2.2f, 2.2f, 2, 250f),
            };
            const float Hover = 0.3f;

            // starts: between the inner orbits, turned so a car driving straight on stays clear of both for well over three seconds
            const float SpawnRing = 55f, SpawnTurn = 70f;

            const float PlanetAway = 700f, PlanetRadius = 250f, PlanetAzimuth = 25f, PlanetElevation = -6f, RingLean = 20f, RingRoll = 14f;
            const float StarBall = 400f;
            static readonly Vector3 SunAngles = new(38f, -60f, 0f);

            static readonly Color Lamp = new(0.72f, 0.62f, 1f);
            static readonly Color Hazard = new(1f, 0.42f, 0.12f);
            static readonly Color Warning = new(1f, 0.25f, 0.2f);
            static readonly Color Rock = new(0.36f, 0.33f, 0.29f);

            sealed class Asteroid
            {
                public float radius, turn, phase, size, spin; // turn: rad/s round the middle, spin: degrees/s about its own axis
                public Vector3 axis;
                public Quaternion rest;
                public Transform mover, body;
                public Vector2 at;
                public float spun;
            }

            readonly List<Asteroid> rocks = new();
            readonly List<Object> owned = new();
            readonly Transform[] edgeWalls = new Transform[6];
            Material edgeGlow;
            Transform sky;
            float shownEdge = -1f, shownWarn = -1f;
            int placedFrame = -1;

            public override bool OwnEdge => true;
            public override string TipKey => "mode.tron.tip.orbit";

            // deep, cold space: a touch of violet from the planet, darker corners
            public override ScreenGrade? Grade => new ScreenGrade
            {
                Temperature = -12f, Tint = 6f, Saturation = 6f, Contrast = 12f, Exposure = -0.1f, Vignette = 0.16f,
                Filter = new Color(0.95f, 0.96f, 1.05f),
            };

            static Vector2 Ring(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
            static Vector3 Flat(Vector2 p) => new(p.x, 0f, p.y);

            // hexagon: how far out p is along the three axes its sides face; the edge is where the furthest reaches its inradius

            static float Reach(Vector2 p) =>
                Mathf.Max(Mathf.Abs(Vector2.Dot(p, Axes[0])), Mathf.Max(Mathf.Abs(Vector2.Dot(p, Axes[1])), Mathf.Abs(Vector2.Dot(p, Axes[2]))));

            public override bool PastEdge(Vector2 p, float edge) => Reach(p) > edge;
            public override float RoomToEdge(Vector2 p, float edge) => edge - Reach(p);

            public override float RayToEdge(Vector2 p, Vector2 d, float edge, float best)
            {
                foreach (var axis in Axes)
                {
                    float at = Vector2.Dot(p, axis), along = Vector2.Dot(d, axis);
                    if (along > 1e-4f) best = Mathf.Min(best, (edge - at) / along);
                    else if (along < -1e-4f) best = Mathf.Min(best, (-edge - at) / along);
                }
                return best;
            }

            // obstacles: circles. The asteroids' are worked out once a frame from the shared clock, for the models and the maths alike

            void PlaceRocks()
            {
                if (placedFrame == Time.frameCount) return;
                placedFrame = Time.frameCount;
                double now = Mode.Now;
                foreach (var rock in rocks)
                {
                    float angle = (float)((rock.phase + rock.turn * now) % (2.0 * System.Math.PI));
                    rock.at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rock.radius;
                    rock.spun = (float)(rock.spin * now % 360.0);
                }
            }

            static bool Inside(Vector2 nose, Vector2 middle, Vector2 at, float radius)
            {
                float n = radius + NosePad, m = radius + BodyPad;
                return (nose - at).sqrMagnitude < n * n || (middle - at).sqrMagnitude < m * m;
            }

            public override bool HitsObstacle(Vector2 nose, Vector2 middle)
            {
                foreach (var at in Pylons)
                    if (Inside(nose, middle, at, PylonRadius)) return true;
                PlaceRocks();
                foreach (var rock in rocks)
                    if (Inside(nose, middle, rock.at, rock.size)) return true;
                return false;
            }

            public override float RayToObstacle(Vector2 p, Vector2 d, float best)
            {
                foreach (var at in Pylons) best = RayToCircle(p, d, at, PylonRadius + BotPad, best);
                PlaceRocks();
                foreach (var rock in rocks) best = RayToCircle(p, d, rock.at, rock.size + BotPad, best);
                return best;
            }

            static float RayToCircle(Vector2 p, Vector2 d, Vector2 at, float radius, float best)
            {
                Vector2 to = at - p;
                float along = Vector2.Dot(to, d), r2 = radius * radius;
                // already inside the margin: only the ways further in are shut
                if (to.sqrMagnitude <= r2) return along > 0f ? Mathf.Min(best, 0f) : best;
                float off = to.sqrMagnitude - along * along;
                if (along <= 0f || off >= r2) return best;
                return Mathf.Min(best, along - Mathf.Sqrt(r2 - off));
            }

            public override Pose? SpawnPose(int rank, int count)
            {
                Vector3 lift = Vector3.up * 0.6f;
                // alone: in the middle, facing out between two pylons
                if (count <= 1) return new Pose(Mode.center + lift, Quaternion.LookRotation(Vector3.left));
                float angle = rank / (float)count * Mathf.PI * 2f;
                Vector3 out_ = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                return new Pose(Mode.center + out_ * SpawnRing + lift, ArenaKit.Flat(Quaternion.Euler(0f, SpawnTurn, 0f) * -out_));
            }

            public override void Build()
            {
                Dispose();
                Vector3 c = Mode.center;
                Transform root = Mode.root;
                shownEdge = shownWarn = -1f;
                placedFrame = -1;

                // the floor cars drive on: a slab under the whole hexagon and its apron, hidden under the deck model
                var floor = ArenaKit.Box(root, "Floor", c + Vector3.down, new Vector3(FloorReach * 2f, 2f, FloorReach * 2f / Cos30), Floor);
                var deck = ArenaKit.Place(root, "TronOrbitDeck", c, Quaternion.identity);
                bool modelled = deck;
                if (modelled)
                {
                    floor.GetComponent<Renderer>().enabled = false;
                    Paint(deck, DeckLook(c), true);
                }
                Paint(ArenaKit.Place(root, "TronOrbitLines", c, Quaternion.identity), Unlit("TronOrbitLines", GridLine, 1.3f, true));
                Paint(ArenaKit.Place(root, "TronOrbitLights", c, Quaternion.identity), Unlit("TronOrbitLights", Lamp, 2.2f, true));

                // six sides: the glowing deadly wall (it closes in) and, outside where it starts, a solid one that stops a car
                Color tint = EdgeColor;
                edgeGlow = Unlit("TronOrbitEdge", new Color(tint.r, tint.g, tint.b, 0.75f), 1.2f, false);
                float stop = WallIn + WallThick * 0.5f;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 normal = Flat(Ring(i * 60f));
                    var turn = Quaternion.LookRotation(normal);
                    var wall = ArenaKit.Box(root, "EdgeLight", c + normal * Mode.half, Vector3.one, tint, turn, collider: false);
                    var look = wall.GetComponent<Renderer>();
                    look.sharedMaterial = edgeGlow;
                    look.shadowCastingMode = ShadowCastingMode.Off;
                    edgeWalls[i] = wall.transform;

                    float length = (WallIn + WallThick) * 2f * Tan30 + 1f;
                    var shell = ArenaKit.Box(root, "Shell", c + normal * stop + Vector3.up * (WallHeight * 0.5f),
                        new Vector3(length, WallHeight, WallThick), Floor, turn);
                    shell.GetComponent<Renderer>().enabled = false;
                    if (!modelled)
                        ArenaKit.Box(root, "EdgeWall", c + normal * stop + Vector3.up * 1.5f, new Vector3(length, 3f, 1f), Floor, turn, collider: false);
                }
                ShowEdge(Mode.half, false);

                var hazard = Unlit("TronOrbitHazard", Hazard, 2.4f, true);
                var circle = Custom(HazardShader, "TronOrbitCircle");
                // the same glow as the plain material's, which the engine takes as a screen colour
                if (circle) circle.SetColor("_BaseColor", new Color(Hazard.r * 2.4f, Hazard.g * 2.4f, Hazard.b * 2.4f, 1f).linear);
                else circle = hazard;
                BuildPylons(root, c, hazard, circle);
                BuildRocks(root, c, circle);
                BuildSky(root, c);

                // black space, a hard sun from one side, the planet's violet from below
                var air = new GameObject("Atmosphere");
                air.transform.SetParent(root, false);
                air.transform.position = c;
                var atmosphere = air.AddComponent<DriftAtmosphere>();
                atmosphere.Configure(SunAngles, new Color(1f, 0.96f, 0.9f), 1.3f, new Color(0.012f, 0.012f, 0.03f), 0.00015f,
                    new Color(0.006f, 0.006f, 0.016f), new Color(0.16f, 0.18f, 0.3f), new Color(0.12f, 0.11f, 0.2f), new Color(0.2f, 0.14f, 0.26f), 1f);
                atmosphere.ClearToSky().Sky(SkyStyle.Space).OwnSun();
            }

            void BuildPylons(Transform root, Vector3 c, Material hazard, Material circle)
            {
                for (int i = 0; i < Pylons.Length; i++)
                {
                    Vector3 at = c + Flat(Pylons[i]);
                    var turn = Quaternion.Euler(0f, i * 120f, 0f);
                    if (ArenaKit.Place(root, "TronOrbitPylon", at, turn))
                        Paint(ArenaKit.Place(root, "TronOrbitPylonGlow", at, turn), hazard);
                    else
                        ArenaKit.Cylinder(root, "Pylon", at + Vector3.up * 2.8f, PylonRadius * 2f, 5.6f, Hazard);
                    Circle(root, at, PylonRadius + NosePad, circle);
                }
            }

            // each asteroid: a mover the clock puts on its orbit, the rock turning inside it and its deadly circle drawn on the deck
            void BuildRocks(Transform root, Vector3 c, Material circle)
            {
                rocks.Clear();
                int n = 0;
                foreach (var (radius, speed, size, count, phase) in Orbits)
                    for (int i = 0; i < count; i++, n++)
                    {
                        var rock = new Asteroid
                        {
                            radius = radius, turn = speed / radius, size = size,
                            phase = (phase + i * 360f / count) * Mathf.Deg2Rad,
                            spin = (n % 2 == 0 ? 1f : -1f) * (7f + 2.5f * (n % 3)),
                            axis = new Vector3(0.35f + 0.2f * (n % 3), 1f, 0.5f - 0.3f * (n % 4)).normalized,
                            rest = Quaternion.Euler(n * 67f, n * 131f, n * 29f),
                        };
                        rock.mover = new GameObject("Asteroid").transform;
                        rock.mover.SetParent(root, false);
                        rock.mover.position = c;
                        Vector3 middle = c + Vector3.up * (size + Hover);
                        var model = ArenaKit.Place(rock.mover, n % 2 == 0 ? "TronOrbitAsteroidA" : "TronOrbitAsteroidB", middle, Quaternion.identity);
                        if (model) model.transform.localScale = Vector3.one * size;
                        else
                        {
                            model = Ball(rock.mover, "Rock", ArenaKit.Lit(Rock), size * 2f);
                            model.transform.position = middle;
                        }
                        rock.body = model.transform;
                        Circle(rock.mover, c, size + NosePad, circle);
                        rocks.Add(rock);
                    }
                Frame();
            }

            void Circle(Transform parent, Vector3 at, float radius, Material look)
            {
                var ring = ArenaKit.Place(parent, "TronOrbitHazard", at, Quaternion.identity);
                if (!ring) return;
                ring.transform.localScale = new Vector3(radius, 1f, radius);
                Paint(ring, look);
            }

            // the heavens ride with the camera, so the planet stays as far off as a planet is
            void BuildSky(Transform root, Vector3 c)
            {
                sky = new GameObject("OrbitSky").transform;
                sky.SetParent(root, false);
                sky.position = c;

                Vector3 to = Heading(PlanetAzimuth, PlanetElevation);
                Vector3 right = Vector3.Cross(Vector3.up, to).normalized, up = Vector3.Cross(to, right);
                // its pole leans away and to one side: the rings' near half crosses the face above the deck's horizon
                Vector3 pole = Quaternion.AngleAxis(RingRoll, to) * (Quaternion.AngleAxis(RingLean, right) * up);
                var giant = new GameObject("Giant").transform;
                giant.SetParent(sky, false);
                giant.localPosition = to * PlanetAway;
                giant.localRotation = Quaternion.FromToRotation(Vector3.up, pole);
                float scale = PlanetRadius / ModelPlanet;

                var planet = ArenaKit.Place(giant, "TronOrbitPlanet", giant.position, giant.rotation);
                if (planet)
                {
                    planet.transform.localScale = Vector3.one * scale;
                    Paint(planet, GiantLook(giant.up) ?? Shaded("TronOrbitPlanet", Ramp("TronOrbitBands", 1024, true, BandAt), new Color(0.62f, 0.6f, 0.66f)));
                }
                var rings = ArenaKit.Place(giant, "TronOrbitRings", giant.position, giant.rotation);
                if (rings)
                {
                    rings.transform.localScale = Vector3.one * scale;
                    var look = RingsLook();
                    if (!look)
                    {
                        look = Unlit("TronOrbitRings", new Color(1f, 1f, 1f, 1f), 0.6f, false);
                        look.SetTexture("_BaseMap", Ramp("TronOrbitRingBands", 1024, false, RingAt));
                    }
                    Paint(rings, look);
                }
                var moon = ArenaKit.Place(sky, "TronOrbitPlanet", sky.position + Heading(-75f, 24f) * 1000f, Quaternion.Euler(20f, 0f, 30f));
                if (moon)
                {
                    moon.transform.localScale = Vector3.one * (26f / ModelPlanet);
                    Paint(moon, Shaded("TronOrbitMoon", Texture2D.whiteTexture, new Color(0.5f, 0.5f, 0.56f)));
                }
                var sun = Ball(sky, "Sun", Unlit("TronOrbitSun", new Color(1f, 0.96f, 0.88f), 7f, true), 56f);
                sun.transform.localPosition = -(Quaternion.Euler(SunAngles) * Vector3.forward) * 1200f;

                // the stars: a ball round the camera (its shader draws it on the far plane, so its size only keeps it in view)
                var stars = StarsLook();
                if (stars) Ball(sky, "Stars", stars, StarBall);
            }

            // looks drawn by the map's own shaders: null where the shader is missing, and the caller falls back to a plain one

            /// <summary>The gas giant: cloud bands, a storm, day and night, air at the limb, the rings' shadow. No textures</summary>
            Material GiantLook(Vector3 pole)
            {
                var look = Custom(GiantShader, "TronOrbitPlanet");
                if (!look) return null;
                look.SetVector("_Pole", pole);
                look.SetColor("_Belt", new Color(0.24f, 0.18f, 0.42f));
                look.SetColor("_Mid", new Color(0.55f, 0.34f, 0.52f));
                look.SetColor("_Zone", new Color(0.93f, 0.79f, 0.7f));
                look.SetColor("_Accent", new Color(0.78f, 0.56f, 0.6f));
                look.SetColor("_Polar", new Color(0.16f, 0.13f, 0.3f));
                look.SetColor("_StormColor", new Color(0.86f, 0.47f, 0.4f));
                look.SetVector("_Storm", new Vector4(0.6f, -0.36f, 0.72f, 0.17f));
                look.SetFloat("_Bands", 13f);
                look.SetFloat("_Warp", 0.07f);
                look.SetFloat("_Drift", 0.012f);
                look.SetFloat("_Exposure", 0.5f);
                look.SetColor("_RimColor", new Color(0.42f, 0.4f, 0.95f));
                look.SetVector("_Ring", new Vector4(ModelRingIn / ModelPlanet, ModelRingOut / ModelPlanet, 0.7f, 0f));
                return look;
            }

            /// <summary>The giant's rings: bands and gaps by how far out, lit by the sun, the planet's shadow across them</summary>
            Material RingsLook()
            {
                var look = Custom(RingsShader, "TronOrbitRings");
                if (!look) return null;
                look.SetColor("_ColorA", new Color(0.62f, 0.52f, 0.66f));
                look.SetColor("_ColorB", new Color(0.95f, 0.86f, 0.8f));
                look.SetFloat("_Brightness", 0.5f);
                look.SetFloat("_PlanetRadius", PlanetRadius);
                return look;
            }

            /// <summary>The stars and the faint band of glow among them, behind everything</summary>
            Material StarsLook()
            {
                var look = Custom(StarsShader, "TronOrbitStars");
                if (!look) return null;
                look.SetFloat("_Brightness", 1.6f);
                look.SetFloat("_Density", 52f);
                look.SetFloat("_Twinkle", 0.25f);
                // the band climbs the sky behind the giant and dips under the deck on the other side
                look.SetVector("_BandAxis", new Vector4(0.45f, 0.8f, -0.4f, 9f));
                look.SetFloat("_Nebula", 0.07f);
                return look;
            }

            /// <summary>The deck: dark brushed panels on the model's grid, glowing seams, lit and shadowed; the rest of the model keeps the palette</summary>
            Material DeckLook(Vector3 c)
            {
                var look = Custom(DeckShader, "TronOrbitDeck");
                if (!look) return null;
                var art = PartyArt.Instance;
                var palette = art ? art.Palette : null;
                if (palette)
                {
                    look.SetTexture("_BaseMap", palette.HasProperty("_BaseMap") ? palette.GetTexture("_BaseMap") : palette.mainTexture);
                    if (palette.HasProperty("_BaseColor")) look.SetColor("_HullTint", palette.GetColor("_BaseColor"));
                }
                look.SetVector("_Centre", c);
                look.SetFloat("_DeckIn", WallIn + 0.01f);
                look.SetFloat("_Panel", ModelPanel);
                look.SetColor("_PanelColor", new Color(0.105f, 0.11f, 0.13f));
                look.SetFloat("_Tone", 0.14f);
                look.SetColor("_SeamColor", new Color(0.3f, 0.34f, 1f));
                look.SetFloat("_SeamGlow", 0.5f);
                look.SetFloat("_Scan", 0.3f);
                look.SetVector("_Sweep", new Vector4(14f, 130f, 9f, 1f));
                return look;
            }

            Material Custom(string shader, string name)
            {
                var found = Shader.Find(shader);
                if (!found) return null;
                var material = new Material(found) { name = name };
                owned.Add(material);
                return material;
            }

            static Vector3 Heading(float azimuth, float elevation)
            {
                float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
            }

            // six glowing sides at the edge's inradius, each as long as the hexagon's side there; red pulse while closing
            public override void ShowEdge(float edge, bool closing)
            {
                if (!Mathf.Approximately(edge, shownEdge))
                {
                    shownEdge = edge;
                    float height = Mode.wallHeight;
                    var size = new Vector3(edge * 2f * Tan30 + 0.25f, height, 0.25f);
                    Vector3 middle = Mode.center + Vector3.up * (height * 0.5f);
                    for (int i = 0; i < 6; i++)
                    {
                        if (!edgeWalls[i]) continue;
                        edgeWalls[i].position = middle + Flat(Ring(i * 60f)) * edge;
                        edgeWalls[i].localScale = size;
                    }
                }
                float warn = closing ? 0.5f + 0.5f * Mathf.Sin(Time.time * 3f) : 0f;
                if (!edgeGlow || Mathf.Approximately(warn, shownWarn)) return;
                shownWarn = warn;
                var color = Color.Lerp(EdgeColor, Warning, warn);
                ArenaKit.SetGlow(edgeGlow, new Color(color.r, color.g, color.b, 0.75f), 1.2f);
            }

            public override void Frame()
            {
                PlaceRocks();
                Vector3 c = Mode.center;
                foreach (var rock in rocks)
                {
                    if (!rock.mover) continue;
                    rock.mover.position = c + Flat(rock.at);
                    rock.body.localRotation = Quaternion.AngleAxis(rock.spun, rock.axis) * rock.rest;
                }
                if (!sky) return;
                var view = Camera.main;
                sky.position = view ? view.transform.position : c;
            }

            public override void Dispose()
            {
                foreach (var o in owned) Free(o);
                owned.Clear();
                rocks.Clear();
                edgeGlow = null;
                sky = null;
                System.Array.Clear(edgeWalls, 0, edgeWalls.Length);
            }

            // looks: the map's own materials and textures (freed in Dispose); ArenaKit's shared ones are left alone

            static void Free(Object o)
            {
                if (!o) return;
                if (Application.isPlaying) Object.Destroy(o);
                else Object.DestroyImmediate(o);
            }

            /// <summary>Every part of the model wears the look (none: it keeps its own). Shadowed: it goes on casting and taking shadows, as the lit deck does</summary>
            static void Paint(GameObject model, Material look, bool shadowed = false)
            {
                if (!model || !look) return;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = look;
                    r.sharedMaterials = materials;
                    if (shadowed) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            /// <summary>Unlit glowing material made the way ArenaKit.Fade makes its own (same shader and variant). Solid: drawn with the opaque things and hides what is behind it, for full-alpha colours</summary>
            Material Unlit(string name, Color color, float brightness, bool solid)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                var material = new Material(shader) { name = name };
                material.SetTexture("_BaseMap", Texture2D.whiteTexture);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", solid ? 1f : 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)(solid ? RenderQueue.GeometryLast : RenderQueue.Transparent);
                ArenaKit.SetGlow(material, color, brightness);
                owned.Add(material);
                return material;
            }

            /// <summary>Lit material with its own texture: a copy of the models' palette material, so its shader variant is in every build</summary>
            Material Shaded(string name, Texture texture, Color tint)
            {
                var art = PartyArt.Instance;
                var palette = art ? art.Palette : null;
                var material = palette ? new Material(palette) : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                material.name = name;
                material.mainTexture = texture;
                material.SetTexture("_BaseMap", texture);
                // its own picture, not the palette: no cell of it is ground
                if (material.HasProperty("_SurfaceIds")) material.SetTexture("_SurfaceIds", Texture2D.blackTexture);
                ArenaKit.SetColor(material, tint);
                material.SetFloat("_Smoothness", 0.05f);
                owned.Add(material);
                return material;
            }

            /// <summary>A colour ramp as a texture, one colour per step along its length (upright: along v), blended between steps so it shows as a gradient at any size</summary>
            Texture2D Ramp(string name, int length, bool upright, System.Func<float, Color> at)
            {
                const int Across = 4;
                var texture = new Texture2D(upright ? Across : length, upright ? length : Across, TextureFormat.RGBA32, true)
                {
                    name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
                };
                var pixels = new Color32[Across * length];
                for (int i = 0; i < length; i++)
                {
                    Color32 colour = at((i + 0.5f) / length);
                    for (int k = 0; k < Across; k++) pixels[upright ? i * Across + k : k * length + i] = colour;
                }
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                owned.Add(texture);
                return texture;
            }

            GameObject Ball(Transform parent, string name, Material look, float across)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                Free(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localScale = Vector3.one * across;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = look;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                return go;
            }

            static float Step(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

            // the planet's cloud bands, south pole to north
            static readonly (float at, Color colour)[] Bands =
            {
                (0f, new Color(0.16f, 0.13f, 0.3f)), (0.1f, new Color(0.24f, 0.18f, 0.42f)), (0.18f, new Color(0.38f, 0.26f, 0.52f)),
                (0.24f, new Color(0.3f, 0.22f, 0.48f)), (0.31f, new Color(0.62f, 0.42f, 0.58f)), (0.36f, new Color(0.78f, 0.6f, 0.62f)),
                (0.42f, new Color(0.55f, 0.34f, 0.52f)), (0.47f, new Color(0.9f, 0.74f, 0.66f)), (0.53f, new Color(0.96f, 0.84f, 0.74f)),
                (0.58f, new Color(0.72f, 0.48f, 0.56f)), (0.63f, new Color(0.86f, 0.66f, 0.64f)), (0.69f, new Color(0.48f, 0.3f, 0.52f)),
                (0.76f, new Color(0.66f, 0.46f, 0.62f)), (0.83f, new Color(0.34f, 0.24f, 0.5f)), (0.91f, new Color(0.24f, 0.18f, 0.42f)),
                (1f, new Color(0.16f, 0.13f, 0.3f)),
            };

            static Color BandAt(float t)
            {
                Color colour = Bands[^1].colour;
                for (int i = 1; i < Bands.Length; i++)
                {
                    if (t > Bands[i].at) continue;
                    colour = Color.Lerp(Bands[i - 1].colour, Bands[i].colour, Step(Bands[i - 1].at, Bands[i].at, t));
                    break;
                }
                // fine streaks inside the bands
                float streak = 1f + 0.035f * Mathf.Sin(t * 150f) + 0.025f * Mathf.Sin(t * 61f + 1.3f);
                return new Color(colour.r * streak, colour.g * streak, colour.b * streak, 1f);
            }

            // the rings, inner edge to outer: a faint one, the bright main one, a gap, the outer one with a thin gap in it
            static Color RingAt(float t)
            {
                float alpha = Step(0f, 0.05f, t) * 0.28f;
                alpha = Mathf.Lerp(alpha, 0.85f, Step(0.16f, 0.2f, t));
                alpha = Mathf.Lerp(alpha, 0.06f, Step(0.5f, 0.52f, t));
                alpha = Mathf.Lerp(alpha, 0.6f, Step(0.57f, 0.59f, t));
                alpha *= 1f - 0.8f * (1f - Step(0f, 0.012f, Mathf.Abs(t - 0.8f)));
                alpha *= 1f - Step(0.9f, 1f, t);
                alpha *= 0.86f + 0.14f * Mathf.Sin(t * 210f) * Mathf.Sin(t * 37f + 0.6f);
                Color colour = Color.Lerp(new Color(0.62f, 0.52f, 0.66f), new Color(0.95f, 0.86f, 0.8f), 0.5f + 0.5f * Mathf.Sin(t * 9f + 0.8f));
                colour.a = Mathf.Clamp01(alpha);
                return colour;
            }
        }
    }
}
