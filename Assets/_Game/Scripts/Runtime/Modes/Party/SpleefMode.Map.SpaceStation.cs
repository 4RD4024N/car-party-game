using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>Uzay İstasyonu: a station deck in orbit; meteor showers take cells. Parts: ArtSource/Maps/_build/SpleefSpaceStation.py</summary>
        sealed class SpaceStationMap : Map
        {
            // label the host puts on a warned cell a meteor is coming for (plain crumbling 0): how every machine knows which cells to draw one on
            const int MeteorLabel = 2;
            // seconds of play to the first impact and between showers; warning before a shower's first meteor lands, the rest this much apart
            const float FirstShower = 15f, ShowerEvery = 14f, MeteorWarning = 3f, MeteorStagger = 0.25f;
            const int MeteorsLeast = 7, MeteorsMost = 11;
            const int MeteorSpacing = 4;
            const int MinimumCells = 14;
            // cells from the middle the first shower leaves alone: the cars started there
            const int StartKeepOff = 6;
            const float MeteorFlight = 1.5f, MeteorRange = 260f, StreakLength = 40f;
            const float MarkSize = 5.2f, MarkHeight = 0.02f, MarkLift = 0.08f;

            // metres past the floor's edge, and heights from its top
            const float RingOut = 26f, RingY = -12f, RingTop = RingY + 2f;
            const float CoreOut = 44f, CoreY = 4f;
            const float WingY = 7f, WingTilt = 25f;
            const float TrussLength = 32f, TrussWidth = 4f;
            // the planet stands off below and to the north (its middle this way, this far), big enough that its limb rises over the deck's horizon
            // there and it fills the view down through a hole; the ring of air stands this far from the arena, just behind the limb
            const float EarthAway = 2000f, EarthRadius = 1766f, AirReach = 1.06f;
            static readonly Vector3 ToEarth = new(0f, -0.766f, 0.6428f);

            // sizes as the script's report gives them (Blender x, z, y)
            static readonly Vector3 ModuleSize = new(30f, 12f, 12f), SolarSize = new(24f, 1f, 60f);
            static readonly Vector3 ArmSize = new(4.8f, 23f, 26.76f), DishSize = new(12.93f, 15.3f, 12.93f), CapsuleSize = new(6.8f, 6.7f, 4.25f);
            static readonly Vector3 FreighterSize = new(15.6f, 15.7f, 60.5f), SatelliteSize = new(23.8f, 4.375f, 7.2f);
            // the arm's foot behind its box's middle, and its grip (box space) with the way it points
            const float ArmFootBack = 11.1f;
            static readonly Vector3 ArmGrip = new(0f, -1.06f, 12.81f), ArmReach = new(0f, -0.759f, 0.651f);

            static readonly Vector3 SunAngles = new(38f, -35f, 0f);
            static readonly Vector3 MoonWay = new(-0.7f, 0.33f, 0.62f);

            static readonly Color PlateA = new(0.42f, 0.47f, 0.56f), PlateB = new(0.45f, 0.5f, 0.59f);
            static readonly Color Hull = new(0.79f, 0.8f, 0.82f), Steel = new(0.56f, 0.59f, 0.62f), Night = new(0.12f, 0.18f, 0.32f);
            static readonly Color Rock = new(0.23f, 0.2f, 0.17f), Hot = new(1f, 0.45f, 0.12f);
            static readonly Color HazardYellow = new(0.95f, 0.76f, 0.19f), LampCyan = new(0.2f, 0.95f, 1f);
            static readonly Color MarkColor = new(1f, 0.3f, 0.08f, 0.9f);
            static readonly Color BeaconRed = new(1f, 0.12f, 0.1f), BeaconGreen = new(0.2f, 1f, 0.4f);

            sealed class Meteor
            {
                public Transform body, mark, panel;
                public LineRenderer streak;
                public int cell = -1;
                public double hitAt, seenAt;
                public Vector3 from, target, spin;
            }

            readonly Meteor[] meteors = new Meteor[MeteorsMost + 2];
            readonly List<(int index, float score)> scored = new();
            readonly List<int> picked = new();
            Material lampLook, markLook;
            // the station's own shaders (Resources/Shaders/SpleefStation*); each null, and the palette kept, when its shader is missing
            Material hullLook, trussLook, solarLook;
            int showers;
            double nextHit, cuedAt;

            public override bool Hex => true;
            public override string Ground => "Metal";
            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? PlateA : PlateB;
            public override string TipKey => "mode.spleef.tip.station";

            public override Material CellLook
            {
                get
                {
                    var look = Look("CarParty/Spleef Station Deck", "SpleefStationDeck");
                    if (!look) return null;
                    look.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    look.SetColor("_BaseColor", PlateA);
                    look.SetFloat("_Hex", 1f);
                    look.SetFloat("_HexInner", HexCells.DeckInner);
                    look.SetFloat("_HexSlot", HexCells.DeckSlot);
                    look.SetFloat("_HexRim", HexCells.DeckRim);
                    look.SetFloat("_Half", (Mode.CellPitch - Seam) * 0.5f);
                    look.SetFloat("_Pitch", Mode.CellPitch);
                    // the slots' floor (the tray) lies this far under the plates' top in the mesh
                    look.SetFloat("_RecessBelow", Mode.cellThickness * 0.464f);
                    look.SetFloat("_RestY", Mode.center.y - Mode.cellThickness * 0.5f);
                    look.SetColor("_LineColor", LampCyan * 1.4f);
                    // light round the cell only: the slots inside one must not read as its edge
                    look.SetFloat("_CrossGlow", 0f);
                    look.SetFloat("_Tone", 0.13f);
                    return look;
                }
            }

            public override Material PieceLook
            {
                get
                {
                    var look = Look("CarParty/Spleef Station Deck", "SpleefStationDeckPiece");
                    if (!look) return null;
                    look.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    look.SetColor("_BaseColor", PlateA);
                    look.SetFloat("_Plates", 0f);
                    look.SetFloat("_RecessBelow", -1000f);
                    return look;
                }
            }

            // the bits laid on a cell: the same metal, no slots of their own; the hazard strip is all paint
            static Material PropLook(bool paint)
            {
                var look = Look("CarParty/Spleef Station Deck", paint ? "SpleefStationDeckPaint" : "SpleefStationDeckProp");
                if (!look) return null;
                look.SetFloat("_Plates", 0f);
                look.SetFloat("_RecessBelow", -1000f);
                look.SetFloat("_Paint", paint ? 1f : 0f);
                return look;
            }

            public override void DressCell(GameObject cell, int x, int z)
            {
                float pick = Mode.Hash(x * 7 + 3, z * 13 + 5);
                Vector3 top = cell.transform.position + Vector3.up * (Mode.cellThickness * 0.5f);
                // along one of the six sides
                Quaternion turn = Quaternion.Euler(0f, 30f + 60f * (int)(Mode.Hash(z, x) * 6f), 0f);
                if (pick < 0.08f)
                    Wear(Lay(cell, "Hazard", top + turn * new Vector3(0f, 0.007f, 2.35f), new Vector3(2.5f, 0.014f, 0.6f), HazardYellow, turn, "SpleefStationHazard"),
                        PropLook(true));
                else if (pick < 0.14f)
                {
                    Wear(Lay(cell, "DeckLight", top + Vector3.up * 0.03f, new Vector3(2.2f, 0.06f, 0.5f), Iron, turn, "SpleefStationLight"), PropLook(false));
                    var lens = Lay(cell, "DeckLightGlow", top + Vector3.up * 0.066f, new Vector3(1.8f, 0.012f, 0.2f), LampCyan, turn, null);
                    if (!lampLook) lampLook = Mode.Material(ArenaKit.Glow(LampCyan, 2.2f));
                    lens.GetComponent<Renderer>().sharedMaterial = lampLook;
                }
                else if (pick < 0.2f)
                    Wear(Lay(cell, "Hatch", top + turn * new Vector3(0f, 0.015f, 0f), new Vector3(1.7f, 0.03f, 1.7f), Steel, turn, "SpleefStationHatch"),
                        PropLook(false));
            }

            // built to its own size, then hung on the (stretched) cell so it falls with it
            GameObject Lay(GameObject cell, string name, Vector3 at, Vector3 size, Color color, Quaternion turn, string art)
            {
                var go = Mode.Prop(Mode.root, name, at, size, color, turn, art, false);
                go.transform.SetParent(cell.transform, true);
                return go;
            }

            public override void BuildScenery()
            {
                var s = Mode.Scenery("SpaceStation");
                Vector3 c = Mode.center;
                float half = Mode.Half;
                var red = Mode.Material(ArenaKit.Glow(BeaconRed, 3f));
                var green = Mode.Material(ArenaKit.Glow(BeaconGreen, 3f));
                hullLook = Look("CarParty/Spleef Station Hull", "SpleefStationHull");
                // the truss is too thin for panel seams; the wings' cells get their grid
                trussLook = Look("CarParty/Spleef Station Hull", "SpleefStationTruss");
                if (trussLook) trussLook.SetFloat("_SeamDark", 0f);
                solarLook = Look("CarParty/Spleef Station Hull", "SpleefStationSolar");
                if (solarLook)
                {
                    solarLook.SetFloat("_SeamDark", 0.15f);
                    solarLook.SetFloat("_CellGrid", 0.55f);
                }
                Ring(s, c, half, red, green);
                Core(s, c, half, red);
                Wings(s, c, half);
                Yard(s, c, half);
                Heavens(s, c);
                DeepSpace(s, c, half);
                BuildMeteors(s);

                // black space, a hard white sun, earthshine from below
                Mode.Air(SunAngles, new Color(1f, 0.97f, 0.92f), 1.9f, new Color(0.01f, 0.012f, 0.02f), 0.0002f, new Color(0.004f, 0.005f, 0.012f),
                    new Color(0.22f, 0.25f, 0.38f), new Color(0.17f, 0.2f, 0.32f), new Color(0.14f, 0.28f, 0.48f), 1f);
                var air = Mode.root.GetComponentInChildren<DriftAtmosphere>();
                if (air) air.Sky(SkyStyle.Space);
            }

            // the frame the deck hangs in: a square of truss below and outside it, a strut up to each corner
            void Ring(Transform s, Vector3 c, float half, Material red, Material green)
            {
                float r = half + RingOut;
                for (int side = 0; side < 4; side++)
                {
                    var turn = Quaternion.Euler(0f, side * 90f, 0f);
                    // two sides run through the corners, the others stop at them
                    float reach = side % 2 == 0 ? r + TrussWidth * 0.5f : r - TrussWidth * 0.5f;
                    Truss(s, c + turn * new Vector3(-reach, RingY, r), c + turn * new Vector3(reach, RingY, r));
                    Vector3 corner = turn * new Vector3(1f, 0f, 1f);
                    // up to the deck's nearest corner: four of its six this way, the other two straight out to the sides
                    Vector3 tip = Quaternion.Euler(0f, corner.x * corner.z > 0f ? 30f : -30f, 0f) * new Vector3(0f, 0f, corner.z) * (half - 3f);
                    Beam(s, "DeckStrut", c + tip + Vector3.down * 1.55f, c + corner * (r - 1.5f) + Vector3.up * (RingTop + 0.2f), 1.1f, Steel);
                    if (side % 2 == 1)
                        Beam(s, "DeckStrut", c + turn * Vector3.forward * (half - 3f) + Vector3.down * 1.55f,
                            c + turn * Vector3.forward * (r - 1.5f) + Vector3.up * (RingTop + 0.2f), 1.1f, Steel);
                    Beacon(s, c + corner * r + Vector3.up * (RingTop + 0.6f), side % 2 == 0 ? red : green);
                }
            }

            // north: a row of modules on pylons, one out the back with a capsule docked, one standing
            void Core(Transform s, Vector3 c, float half, Material red)
            {
                float z = half + CoreOut;
                Vector3 row = c + new Vector3(0f, CoreY, z);
                float under = CoreY - 6.5f;
                Truss(s, c + new Vector3(-64f, RingY, z), c + new Vector3(64f, RingY, z));
                foreach (float x in new[] { -43f, 0f, 43f })
                {
                    Truss(s, c + new Vector3(x, RingY, half + RingOut + TrussWidth * 0.5f), c + new Vector3(x, RingY, z - TrussWidth * 0.5f));
                    Mode.Prop(s, "Pylon", c + new Vector3(x, (RingTop + under) * 0.5f, z), new Vector3(2.4f, under - RingTop, 2.4f), Steel);
                    Wear(Mode.Prop(s, "Node", row + Vector3.right * x, Vector3.one * 13f, Hull, null, "SpleefStationNode"), hullLook);
                }
                foreach (float x in new[] { -64.5f, -21.5f, 21.5f, 64.5f })
                    Wear(Mode.Prop(s, "Module", row + Vector3.right * x, ModuleSize, Hull, null, "SpleefStationModule"), hullLook);
                Wear(Mode.Prop(s, "Module", row + Vector3.forward * 21.5f, ModuleSize, Hull, Quaternion.Euler(0f, 90f, 0f), "SpleefStationModule"), hullLook);
                // nose to the module's collar
                Wear(Mode.Prop(s, "Capsule", row + Vector3.forward * (36.1f + CapsuleSize.y * 0.5f), CapsuleSize, Hull, Quaternion.Euler(-90f, 0f, 0f),
                    "SpleefStationCapsule"), hullLook);
                Wear(Mode.Prop(s, "Module", row + new Vector3(43f, 21f, 0f), ModuleSize, Hull, Quaternion.Euler(0f, 0f, 90f), "SpleefStationModule"), hullLook);
                Beacon(s, row + new Vector3(43f, 36.6f, 0f), red);
                Vector3 mast = row + new Vector3(-43f, 6.5f, 0f);
                Truss(s, mast, mast + Vector3.up * 24f);
                Beacon(s, mast + Vector3.up * 24.6f, red);
            }

            // east and west: solar wings on masts off the frame, leant to the sun
            void Wings(Transform s, Vector3 c, float half)
            {
                float r = half + RingOut;
                int count = Mathf.Clamp(Mathf.RoundToInt(half / 18f), 3, 5);
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < count; i++)
                    {
                        float z = Mathf.Lerp(-0.66f, 0.66f, i / (count - 1f)) * half;
                        Vector3 foot = c + new Vector3(side * r, RingTop, z), head = c + new Vector3(side * r, WingY, z);
                        Mode.Prop(s, "WingMast", (foot + head) * 0.5f, new Vector3(1.4f, head.y - foot.y, 1.4f), Hull);
                        Wear(Mode.Prop(s, "WingJoint", head, Vector3.one * 4.5f, Steel, null, "SpleefStationNode"), hullLook);
                        // the model's root is its -z end: that end at the mast, the wing away from the floor
                        var turn = Quaternion.Euler(0f, 90f * side, 0f) * Quaternion.Euler(0f, 0f, -WingTilt * side);
                        Wear(Mode.Prop(s, "Wing", head + Vector3.right * (side * (2f + SolarSize.z * 0.5f)), SolarSize, Night, turn, "SpleefStationSolar"), solarLook);
                    }
            }

            // south: a turning dish, a service module, the docking arm with a capsule at its grip (it reaches along the frame, not over the floor)
            void Yard(Transform s, Vector3 c, float half)
            {
                float z = -(half + RingOut);
                Vector3 dishFoot = c + new Vector3(-0.55f * half, RingTop, z);
                Truss(s, dishFoot, dishFoot + Vector3.up * 12f);
                var dish = Mode.Prop(s, "Dish", dishFoot + Vector3.up * (12f + DishSize.y * 0.5f), DishSize, Hull, null, "SpleefStationDish");
                dish.AddComponent<DriftSpin>().Configure(Vector3.up, 9f, 0f);
                Wear(dish, hullLook);

                Wear(Mode.Prop(s, "Module", c + new Vector3(0f, RingTop + 6f, z), ModuleSize, Hull, null, "SpleefStationModule"), hullLook);

                Vector3 armFoot = c + new Vector3(0.5f * half, RingTop, z);
                Mode.Prop(s, "ArmStand", armFoot + Vector3.up * 3f, new Vector3(5f, 6f, 5f), Steel);
                var turn = Quaternion.Euler(0f, 90f, 0f);
                Vector3 middle = armFoot + Vector3.up * (6f + ArmSize.y * 0.5f) + turn * (Vector3.forward * ArmFootBack);
                Wear(Mode.Prop(s, "Arm", middle, ArmSize, Hull, turn, "SpleefStationArm"), hullLook);
                Vector3 reach = turn * ArmReach;
                Wear(Mode.Prop(s, "Capsule", middle + turn * ArmGrip + reach * (CapsuleSize.y * 0.5f + 0.2f), CapsuleSize, Hull,
                    Quaternion.FromToRotation(Vector3.up, -reach), "SpleefStationCapsule"), hullLook);
            }

            // far things: the planet's cap (the model's top is its clouds over the point nearest the arena), the air past its limb, the moon, a disc for the sun (the space sky draws none)
            void Heavens(Transform s, Vector3 c)
            {
                var tilt = Quaternion.FromToRotation(Vector3.up, -ToEarth);
                Vector3 middle = c + ToEarth * EarthAway;
                var earthLook = Look("CarParty/Spleef Station Earth", "SpleefStationEarth");
                if (earthLook) Globe(s, "Earth", middle, tilt, EarthRadius, 34f, earthLook);
                // the air reaches this much past the planet
                var airLook = Look("CarParty/Spleef Station Air", "SpleefStationAir");
                if (airLook)
                {
                    airLook.SetFloat("_Radius", 1f / AirReach);
                    Globe(s, "EarthAir", middle, tilt, EarthRadius * AirReach, 40f, airLook);
                }
                if (ArenaKit.HasModel("SpleefStationMoon"))
                    Far(Mode.Prop(s, "Moon", c + MoonWay.normalized * 1050f, Vector3.one * 90f, Steel, null, "SpleefStationMoon", false));

                var sun = Ball(s, "Sun", Mode.Material(ArenaKit.Glow(new Color(1f, 0.97f, 0.9f, 1f), 7f)), 75f);
                sun.position = c - Quaternion.Euler(SunAngles) * Vector3.forward * 1250f;
            }

            // part of a ball round the up axis, smooth, its middle at the object's origin
            void Globe(Transform s, string name, Vector3 middle, Quaternion turn, float radius, float degrees, Material look)
            {
                var go = new GameObject(name);
                go.transform.SetParent(s, false);
                go.transform.SetPositionAndRotation(middle, turn);
                go.transform.localScale = Vector3.one * radius;
                go.AddComponent<MeshFilter>().sharedMesh = Cap(degrees);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = look;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            static readonly Dictionary<float, Mesh> caps = new();

            static Mesh Cap(float degrees)
            {
                if (caps.TryGetValue(degrees, out var kept) && kept) return kept;
                const int Round = 128, Rows = 14;
                var vertices = new List<Vector3> { Vector3.up };
                var triangles = new List<int>();
                for (int row = 1; row <= Rows; row++)
                    for (int i = 0; i < Round; i++)
                    {
                        float down = degrees * Mathf.Deg2Rad * row / Rows, a = i * Mathf.PI * 2f / Round;
                        vertices.Add(new Vector3(Mathf.Sin(down) * Mathf.Sin(a), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Cos(a)));
                        int here = 1 + (row - 1) * Round + i, next = 1 + (row - 1) * Round + (i + 1) % Round;
                        if (row == 1) triangles.AddRange(new[] { 0, here, next });
                        else triangles.AddRange(new[] { here - Round, here, next, here - Round, next, next - Round });
                    }
                var mesh = new Mesh { name = "PlanetCap", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetNormals(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.SetUVs(0, new Vector2[vertices.Count]);
                mesh.RecalculateBounds();
                return caps[degrees] = mesh;
            }

            // everything the station does not own: stars and a ringed planet that ride with the camera, rocks and traffic going by
            Transform sky;
            readonly List<(Transform body, Vector3 from, Vector3 way, float speed, float start)> traffic = new();
            readonly List<(LineRenderer line, int seed)> comets = new();
            const float TrafficRun = 1300f, CometEvery = 9f, CometLife = 1.1f;

            void DeepSpace(Transform s, Vector3 c, float half)
            {
                traffic.Clear();
                comets.Clear();
                sky = new GameObject("DeepSky").transform;
                sky.SetParent(s, false);
                sky.position = c;
                var stars = Look("CarParty/Tron Orbit Stars", "SpleefStationStars");
                if (stars)
                {
                    stars.SetFloat("_Brightness", 2f);
                    stars.SetFloat("_Density", 46f);
                    stars.SetFloat("_Nebula", 0.2f);
                    // the band crosses the sky away from the planet
                    stars.SetVector("_BandAxis", new Vector4(0.3f, 0.75f, 0.6f, 7f));
                    stars.SetColor("_NebulaA", new Color(0.1f, 0.32f, 0.62f));
                    stars.SetColor("_NebulaB", new Color(0.42f, 0.24f, 0.62f));
                    Ball(sky, "Stars", stars, 200f);
                }

                var giant = new GameObject("RingedPlanet").transform;
                giant.SetParent(sky, false);
                giant.localPosition = Quaternion.Euler(-13f, 215f, 0f) * Vector3.forward * 1100f;
                giant.localRotation = Quaternion.Euler(24f, 0f, 19f);
                Dress(giant, "TronOrbitPlanet", 0.85f, Look("CarParty/Tron Orbit Giant", "SpleefStationGiant"), look =>
                {
                    look.SetVector("_Pole", giant.up);
                    look.SetColor("_Belt", new Color(0.62f, 0.36f, 0.2f));
                    look.SetColor("_Mid", new Color(0.82f, 0.55f, 0.32f));
                    look.SetColor("_Zone", new Color(0.97f, 0.84f, 0.62f));
                    look.SetColor("_Accent", new Color(0.86f, 0.62f, 0.4f));
                    look.SetColor("_Polar", new Color(0.4f, 0.27f, 0.24f));
                    look.SetColor("_RimColor", new Color(0.8f, 0.5f, 0.3f));
                    look.SetFloat("_Bands", 9f);
                    look.SetFloat("_Exposure", 0.6f);
                });
                Dress(giant, "TronOrbitRings", 0.85f, Look("CarParty/Tron Orbit Rings", "SpleefStationGiantRings"), look =>
                {
                    look.SetColor("_ColorA", new Color(0.7f, 0.52f, 0.38f));
                    look.SetColor("_ColorB", new Color(1f, 0.88f, 0.7f));
                    look.SetFloat("_Brightness", 0.55f);
                    look.SetFloat("_PlanetRadius", 85f);
                });

                // two belts of rock turning round the station, wide of it and mostly below the deck; the odd big one far out
                var rng = new System.Random(19);
                float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
                var rock = Mode.Material(new Material(ArenaKit.Lit(new Color(0.36f, 0.33f, 0.36f))));
                rock.SetFloat("_Smoothness", 0.1f);
                for (int belt = 0; belt < 2; belt++)
                {
                    var hub = new GameObject("RockBelt").transform;
                    hub.SetParent(s, false);
                    hub.position = c;
                    hub.rotation = Quaternion.Euler(belt == 0 ? 7f : -11f, 0f, belt == 0 ? 5f : -4f);
                    hub.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, belt == 0 ? 0.7f : -0.4f, 0f);
                    for (int i = 0; i < (belt == 0 ? 22 : 16); i++)
                    {
                        float a = R(0f, 360f), size = belt == 0 ? R(1.5f, 6f) : R(6f, 20f);
                        float reach = belt == 0 ? half + R(85f, 150f) : half + R(210f, 380f);
                        var at = hub.TransformPoint(Quaternion.Euler(0f, a, 0f) * Vector3.forward * reach + Vector3.up * R(-22f, 24f));
                        var body = ArenaKit.Place(hub, i % 2 == 0 ? "TronOrbitAsteroidA" : "TronOrbitAsteroidB", at, Quaternion.Euler(R(0f, 360f), R(0f, 360f), 0f));
                        if (!body) continue;
                        body.transform.localScale = new Vector3(R(0.75f, 1.3f), 1f, R(0.75f, 1.3f)) * size;
                        Paint(body, rock);
                    }
                }

                // ships pass on long straight lines, satellites closer and slower
                Pass(s, "SpleefStationFreighter", FreighterSize, 1f, c + new Vector3(-(half + 190f), 38f, 0f), new Vector3(0.12f, 0.02f, 1f), 26f, 0.42f);
                Pass(s, "SpleefStationFreighter", FreighterSize, 1.6f, c + new Vector3(0f, 95f, -(half + 330f)), new Vector3(1f, -0.03f, 0.1f), 34f, 0.6f);
                Pass(s, "SpleefStationSatellite", SatelliteSize, 1f, c + new Vector3(half + 120f, 46f, 0f), new Vector3(-0.2f, 0f, -1f), 11f, 0.47f);
                Pass(s, "SpleefStationSatellite", SatelliteSize, 0.8f, c + new Vector3(0f, 62f, -(half + 130f)), new Vector3(-1f, 0.03f, 0.1f), 9f, 0.55f);

                var tail = Mode.Material(ArenaKit.Glow(new Color(0.75f, 0.9f, 1f), 1.8f));
                for (int i = 0; i < 3; i++)
                {
                    var line = new GameObject("ShootingStar").AddComponent<LineRenderer>();
                    line.transform.SetParent(sky, false);
                    line.useWorldSpace = false;
                    line.positionCount = 2;
                    line.sharedMaterial = tail;
                    line.widthCurve = AnimationCurve.Linear(0f, 3.2f, 1f, 0f);
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.enabled = false;
                    comets.Add((line, i));
                }
                Wander();
            }

            void Pass(Transform s, string key, Vector3 size, float scale, Vector3 abeam, Vector3 way, float speed, float start)
            {
                if (!ArenaKit.HasModel(key)) return;
                way.Normalize();
                var go = Far(Mode.Prop(s, key, abeam, size * scale, Hull, Quaternion.LookRotation(way), key, false));
                Wear(go, hullLook);
                traffic.Add((go.transform, abeam - way * (TrafficRun * 0.5f), way, speed, start * TrafficRun));
            }

            static void Dress(Transform parent, string key, float scale, Material look, System.Action<Material> set)
            {
                var model = look ? ArenaKit.Place(parent, key, parent.position, parent.rotation) : null;
                if (!model) return;
                set(look);
                model.transform.localScale = Vector3.one * scale;
                Paint(model, look);
            }

            static void Paint(GameObject model, Material look)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = look;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            // looks only, each machine on its own clock
            void Wander()
            {
                float now = Time.time;
                if (sky)
                {
                    var view = Camera.main;
                    if (view && Application.isPlaying) sky.position = view.transform.position;
                }
                foreach (var (body, from, way, speed, start) in traffic)
                    if (body) body.position = from + way * Mathf.Repeat(start + now * speed, TrafficRun);
                foreach (var (line, seed) in comets)
                {
                    if (!line) continue;
                    float t = now / CometEvery + seed * 0.37f;
                    int turn = Mathf.FloorToInt(t);
                    float life = (t - turn) * CometEvery / CometLife;
                    line.enabled = life < 1f;
                    if (life >= 1f) continue;
                    Vector3 at = Quaternion.Euler(-18f - 35f * Mode.Hash(turn, seed + 3), 360f * Mode.Hash(turn, seed + 11), 0f) * Vector3.forward * 1000f;
                    Vector3 run = Vector3.Cross(at, Vector3.up).normalized * (Mode.Hash(turn, seed) < 0.5f ? 1f : -1f) + Vector3.down * 0.5f;
                    float length = 130f * Mathf.Sin(life * Mathf.PI);
                    line.SetPosition(0, at + run * (420f * life));
                    line.SetPosition(1, at + run * (420f * life - length));
                }
            }

            static GameObject Far(GameObject go)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.receiveShadows = false;
                return go;
            }

            Transform Ball(Transform parent, string name, Material look, float across)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                var collider = go.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                go.transform.SetParent(parent, false);
                go.transform.localScale = Vector3.one * across;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = look;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                return go.transform;
            }

            // a run of truss pieces from a to b, each near the model's length
            void Truss(Transform s, Vector3 a, Vector3 b)
            {
                Vector3 run = b - a;
                float length = run.magnitude;
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / TrussLength));
                var turn = Quaternion.FromToRotation(Vector3.right, run / length);
                for (int i = 0; i < pieces; i++)
                    Wear(Mode.Prop(s, "Truss", a + run * ((i + 0.5f) / pieces), new Vector3(length / pieces, TrussWidth, TrussWidth), Hull, turn,
                        "SpleefStationTruss", false), trussLook);
            }

            void Beam(Transform s, string name, Vector3 a, Vector3 b, float thick, Color color) =>
                Mode.Prop(s, name, (a + b) * 0.5f, new Vector3(thick, thick, (b - a).magnitude), color, Quaternion.LookRotation(b - a), null, false);

            void Beacon(Transform s, Vector3 at, Material look) =>
                Mode.Prop(s, "Beacon", at, Vector3.one * 0.9f, BeaconRed, null, null, false).GetComponent<Renderer>().sharedMaterial = look;

            void BuildMeteors(Transform s)
            {
                var halo = Mode.Material(ArenaKit.Glow(new Color(Hot.r, Hot.g, Hot.b, 0.5f), 2.6f));
                var streakLook = Mode.Material(ArenaKit.Glow(Color.white, 2.4f));
                markLook = Mode.Material(ArenaKit.Glow(MarkColor, 2f));
                var fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(Hot, 0.35f), new GradientColorKey(new Color(0.8f, 0.2f, 0.05f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.35f), new GradientAlphaKey(0f, 1f) });
                for (int i = 0; i < meteors.Length; i++)
                {
                    var m = new Meteor { body = new GameObject("Meteor").transform };
                    m.body.SetParent(s, false);
                    Mode.Prop(m.body, "Rock", m.body.position, Vector3.one * 2.2f, Rock, null, "SpleefStationMeteor", false);
                    Ball(m.body, "Glow", halo, 3.4f);

                    m.streak = new GameObject("MeteorStreak").AddComponent<LineRenderer>();
                    m.streak.transform.SetParent(s, false);
                    m.streak.useWorldSpace = true;
                    m.streak.positionCount = 2;
                    m.streak.sharedMaterial = streakLook;
                    m.streak.widthCurve = AnimationCurve.Linear(0f, 1.7f, 1f, 0f);
                    m.streak.colorGradient = fade;
                    m.streak.numCapVertices = 3;
                    m.streak.shadowCastingMode = ShadowCastingMode.Off;
                    m.streak.receiveShadows = false;

                    m.mark = Mode.Prop(s, "MeteorMark", Mode.center, new Vector3(MarkSize, MarkHeight, MarkSize), MarkColor, null, "SpleefStationTarget", false).transform;
                    foreach (var r in m.mark.GetComponentsInChildren<Renderer>())
                    {
                        r.sharedMaterial = markLook;
                        r.receiveShadows = false;
                    }
                    Hide(m);
                    meteors[i] = m;
                }
            }

            public override void ServerBeginRound(PartyModeNet net) => showers = 0;

            public override void ServerTick(PartyModeNet net, double now)
            {
                float since = Mode.Elapsed - (FirstShower - MeteorWarning);
                if (since < 0f) return;
                // one at a time: a clock that jumps skips the showers it passed
                int due = Mathf.FloorToInt(since / ShowerEvery);
                if (due < showers) return;
                showers = due + 1;
                Shower(net, due);
            }

            // scattered single cells, a little likelier near a car, each warned a moment later than the one before
            void Shower(PartyModeNet net, int number)
            {
                scored.Clear();
                for (int i = 0; i < Mode.CellCount; i++)
                {
                    byte cell = net.Cell(i);
                    if (PartyModeNet.StateOf(cell) != PartyModeNet.Solid) continue;
                    if (number == 0 && HexCells.RingOf(i) <= StartKeepOff) continue;
                    scored.Add((i, Random.value * 3f - Mathf.Min(6f, CellsToNearestCar(i)) * 0.2f));
                }
                if (scored.Count < MinimumCells) return;
                scored.Sort((a, b) => b.score.CompareTo(a.score));
                int want = Random.Range(MeteorsLeast, MeteorsMost + 1);
                picked.Clear();
                foreach (var (index, _) in scored)
                {
                    if (picked.Count == want) break;
                    bool close = false;
                    foreach (int other in picked)
                        close |= HexCells.Distance(other, index) < MeteorSpacing;
                    if (close) continue;
                    Mode.CrumbleCell(index, MeteorWarning + picked.Count * MeteorStagger);
                    if (PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Warning) continue;
                    net.SetCell(index, PartyModeNet.MakeCell(PartyModeNet.Warning, MeteorLabel));
                    picked.Add(index);
                }
                Debug.Log($"[CarParty] Spleef Station: shower {number + 1}, {picked.Count} meteors at {Mode.Elapsed:0}s");
            }

            float CellsToNearestCar(int index)
            {
                Vector3 at = Flat(Mode.CellCenter(index));
                float best = float.MaxValue;
                foreach (var p in Mode.alive)
                    if (p) best = Mathf.Min(best, Vector3.Distance(at, Flat(p.transform.position)));
                return best / Mode.CellPitch;
            }

            // every machine: a meteor for each cell the host marked, landing at the cell's deadline
            public override void Frame(PartyModeNet net, double now)
            {
                if (meteors[0] == null) return;
                Wander();
                var gm = GameManager.Instance;
                bool playing = gm && gm.State == GameState.Playing;
                nextHit = 0;
                if (playing)
                    for (int i = 0, count = Mode.CellCount; i < count; i++)
                    {
                        byte cell = net.Cell(i);
                        if (PartyModeNet.StateOf(cell) != PartyModeNet.Warning || PartyModeNet.LabelOf(cell) != MeteorLabel) continue;
                        double hitAt = net.CellDeadline(i);
                        if (hitAt <= now) continue;
                        if (nextHit <= 0 || hitAt < nextHit) nextHit = hitAt;
                        if (!Tracked(i)) Launch(i, hitAt, now);
                    }
                if (markLook) ArenaKit.SetGlow(markLook, MarkColor, 1.5f + 0.9f * Mathf.Sin(Time.time * 9f));
                foreach (var m in meteors)
                    if (m.cell >= 0) Fly(m, net, now, playing);
            }

            bool Tracked(int cell)
            {
                foreach (var m in meteors)
                    if (m.cell == cell) return true;
                return false;
            }

            void Launch(int cell, double hitAt, double now)
            {
                Meteor m = null;
                foreach (var free in meteors)
                    if (free.cell < 0)
                    {
                        m = free;
                        break;
                    }
                if (m == null) return;
                m.cell = cell;
                m.hitAt = hitAt;
                m.seenAt = now;
                m.target = Mode.CellCenter(cell);
                m.panel = Mode.root.Find("CellVisual_" + cell);
                // the shower's number read off the round clock: the same on every machine, so its meteors come down the same line everywhere
                int shower = Mathf.Max(0, Mathf.FloorToInt((Mode.HudElapsed + (float)(hitAt - now) - FirstShower + 1f) / ShowerEvery));
                float yaw = Mode.Hash(shower, 31) * 360f + (Mode.Hash(cell, shower) - 0.5f) * 14f;
                float pitch = 52f + Mode.Hash(shower, cell) * 10f;
                m.from = m.target - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * MeteorRange;
                m.spin = new Vector3(180f + 200f * Mode.Hash(cell, 3), 120f * Mode.Hash(cell, 5), 160f + 200f * Mode.Hash(cell, 7));
                m.mark.gameObject.SetActive(true);
                if (now - cuedAt > ShowerEvery * 0.5f)
                {
                    cuedAt = now;
                    SoundBank.PlayBig(SoundBank.Alarm, Mode.center, 0.5f, Mode.Half + 60f, 800f);
                }
            }

            void Fly(Meteor m, PartyModeNet net, double now, bool playing)
            {
                byte cell = net.Cell(m.cell);
                bool marked = PartyModeNet.StateOf(cell) == PartyModeNet.Warning && PartyModeNet.LabelOf(cell) == MeteorLabel;
                float left = (float)(m.hitAt - now);
                // lands on its deadline, or as the cell goes if the host's word is here first
                if (playing && (marked ? left <= 0f : PartyModeNet.StateOf(cell) == PartyModeNet.Gone && left < 0.5f))
                {
                    Strike(m);
                    return;
                }
                if (!playing || !marked)
                {
                    Hide(m);
                    return;
                }

                float warned = Mathf.Max(0.01f, (float)(m.hitAt - m.seenAt));
                float flight = Mathf.Min(MeteorFlight, warned);
                float t = 1f - left / flight;
                bool flying = t > 0f;
                if (m.body.gameObject.activeSelf != flying)
                {
                    m.body.gameObject.SetActive(flying);
                    m.streak.enabled = flying;
                }
                if (flying)
                {
                    Vector3 at = Vector3.Lerp(m.from, m.target, t);
                    m.body.position = at;
                    m.body.Rotate(m.spin * Time.deltaTime);
                    m.streak.SetPosition(0, at);
                    m.streak.SetPosition(1, at + (m.from - m.target).normalized * Mathf.Min(StreakLength, (at - m.from).magnitude));
                }

                // the mark rides the shaking panel and closes in as the meteor comes
                Vector3 top = m.panel ? m.panel.position + Vector3.up * (Mode.cellThickness * 0.5f) : m.target;
                float across = MarkSize * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(left / warned));
                m.mark.SetPositionAndRotation(top + Vector3.up * MarkLift,
                    (m.panel ? m.panel.rotation : Quaternion.identity) * Quaternion.Euler(0f, Time.time * 70f, 0f));
                m.mark.localScale = new Vector3(across, MarkHeight, across);
            }

            void Strike(Meteor m)
            {
                // under the deck's top: the blast leaves no scorch hanging where the cell was
                PartyFx.Explosion(m.target + Vector3.down * 1.2f, 4.5f);
                FxBursts.Burst(m.target + Vector3.up * 0.5f, 6f, Hot, 36);
                Hide(m);
            }

            static void Hide(Meteor m)
            {
                m.cell = -1;
                m.body.gameObject.SetActive(false);
                m.streak.enabled = false;
                m.mark.gameObject.SetActive(false);
            }

            public override bool CenterText(double now, out HudText main, out HudText sub)
            {
                // counts down to the next one to land
                float left = (float)(nextHit - now);
                if (left <= 0f)
                {
                    main = sub = default;
                    return false;
                }
                main = new HudText("hud.spleef.meteor");
                sub = new HudText("hud.spleef.meteor.sub", Mathf.Ceil(left));
                return true;
            }

            public override void Dispose()
            {
                for (int i = 0; i < meteors.Length; i++) meteors[i] = null;
                lampLook = markLook = hullLook = trussLook = solarLook = null;
                nextHit = cuedAt = 0;
                traffic.Clear();
                comets.Clear();
                sky = null;
            }
        }
    }
}
