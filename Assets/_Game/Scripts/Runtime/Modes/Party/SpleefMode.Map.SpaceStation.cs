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
        /// <summary>Uzay İstasyonu: the open deck of a station in orbit, the planet below; every so often a meteor shower takes a handful of cells. Parts from ArtSource/Maps/_build/SpleefSpaceStation.py</summary>
        sealed class SpaceStationMap : Map
        {
            // label the host puts on a warned cell a meteor is coming for (plain crumbling 0, launcher 1): how every machine knows which cells to draw one on
            const int MeteorLabel = 2;
            // seconds of play to the first impact and between showers; warning before a shower's first meteor lands, the rest this much apart
            const float FirstShower = 15f, ShowerEvery = 14f, MeteorWarning = 3f, MeteorStagger = 0.25f;
            const int MeteorsLeast = 5, MeteorsMost = 8;
            const int MeteorSpacing = 3;
            const int MinimumCells = 14;
            // cells from the middle the first shower leaves alone: the cars started there
            const float StartKeepOff = 4.5f;
            const float MeteorFlight = 1.5f, MeteorRange = 260f, StreakLength = 40f;
            const float MarkSize = 7f, MarkHeight = 0.02f, MarkLift = 0.08f;

            // metres past the floor's edge, and heights from its top
            const float RingOut = 26f, RingY = -12f, RingTop = RingY + 2f;
            const float CoreOut = 44f, CoreY = 4f;
            const float WingY = 7f, WingTilt = 25f;
            const float TrussLength = 32f, TrussWidth = 4f;
            // the planet stands off below and to the north (its middle this way, this far), big enough that its limb rises over the deck's horizon
            // there and it fills the view down through a hole; the ring of air stands this far from the arena, just behind the limb
            const float EarthAway = 2000f, EarthRadius = 1766f, EarthClouds = 8f, AirAway = 466f;
            static readonly Vector3 ToEarth = new(0f, -0.766f, 0.6428f);

            // sizes as the script's report gives them (Blender x, z, y)
            static readonly Vector3 ModuleSize = new(30f, 12f, 12f), SolarSize = new(24f, 1f, 60f);
            static readonly Vector3 ArmSize = new(4.8f, 23f, 26.76f), DishSize = new(12.93f, 15.3f, 12.93f), CapsuleSize = new(6.8f, 6.7f, 4.25f);
            static readonly Vector3 EarthSize = new(1976.9f, 318.6f, 1976.9f), AirSize = new(1950f, 6f, 1950f);
            // the arm's foot behind its box's middle, and its grip (box space) with the way it points
            const float ArmFootBack = 11.1f;
            static readonly Vector3 ArmGrip = new(0f, -1.06f, 12.81f), ArmReach = new(0f, -0.759f, 0.651f);

            static readonly Vector3 SunAngles = new(38f, -35f, 0f);
            static readonly Vector3 MoonWay = new(-0.7f, 0.33f, 0.62f);

            static readonly Color PlateA = new(0.56f, 0.59f, 0.62f), PlateB = new(0.6f, 0.63f, 0.66f);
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

            public override string CellArt => "SpleefStationCell";
            public override string Ground => "Metal";
            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? PlateA : PlateB;
            public override string TipKey => "mode.spleef.tip.station";

            public override Material CellLook
            {
                get
                {
                    var look = Look("CarParty/Spleef Station Deck", "SpleefStationDeck");
                    if (!look) return null;
                    look.SetFloat("_Half", (Mode.cellSize - 0.08f) * 0.5f);
                    look.SetFloat("_Pitch", Mode.cellSize);
                    // the slots' floor (the frame's top) lies this far under the plates' top in the model
                    look.SetFloat("_RecessBelow", Mode.cellThickness * 0.464f);
                    look.SetFloat("_RestY", Mode.center.y - Mode.cellThickness * 0.5f);
                    look.SetColor("_LineColor", LampCyan * 1.4f);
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
                Quaternion turn = cell.transform.rotation;
                if (pick < 0.08f)
                    Wear(Lay(cell, "Hazard", top + turn * new Vector3(0f, 0.007f, 3.1f), new Vector3(7f, 0.014f, 1f), HazardYellow, turn, "SpleefStationHazard"),
                        PropLook(true));
                else if (pick < 0.14f)
                {
                    Wear(Lay(cell, "DeckLight", top + Vector3.up * 0.03f, new Vector3(3f, 0.06f, 0.5f), Iron, turn, "SpleefStationLight"), PropLook(false));
                    var lens = Lay(cell, "DeckLightGlow", top + Vector3.up * 0.066f, new Vector3(2.6f, 0.012f, 0.2f), LampCyan, turn, null);
                    if (!lampLook) lampLook = Mode.Material(ArenaKit.Glow(LampCyan, 2.2f));
                    lens.GetComponent<Renderer>().sharedMaterial = lampLook;
                }
                else if (pick < 0.2f)
                    Wear(Lay(cell, "Hatch", top + turn * new Vector3(1.7f, 0.015f, -1.5f), new Vector3(2.6f, 0.03f, 2.6f), Steel, turn, "SpleefStationHatch"),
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
                BuildMeteors(s);

                // black space, a hard white sun, earthshine from below
                Mode.Air(SunAngles, new Color(1f, 0.97f, 0.92f), 1.9f, new Color(0.01f, 0.012f, 0.02f), 0.0002f, new Color(0.004f, 0.005f, 0.012f),
                    new Color(0.2f, 0.24f, 0.34f), new Color(0.14f, 0.17f, 0.24f), new Color(0.14f, 0.26f, 0.46f), 1f);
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
                    Beam(s, "DeckStrut", c + corner * (half + 0.9f) + Vector3.down * 1.5f, c + corner * (r - 1.5f) + Vector3.up * (RingTop + 0.2f), 1.1f, Steel);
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
                if (ArenaKit.HasModel("SpleefStationEarth"))
                {
                    var earth = Far(Mode.Prop(s, "Earth", c + ToEarth * (EarthAway - EarthRadius - EarthClouds + EarthSize.y * 0.5f), EarthSize, Night, tilt,
                        "SpleefStationEarth", false));
                    var look = Look("CarParty/Spleef Station Earth", "SpleefStationEarth");
                    // its haze the colour of the air ring past the limb
                    if (look) look.SetColor("_Haze", new Color(0.42f, 0.68f, 1f));
                    Wear(earth, look);
                }
                if (ArenaKit.HasModel("SpleefStationAir"))
                {
                    var air = Far(Mode.Prop(s, "EarthAir", c + ToEarth * AirAway, AirSize, Night, tilt, "SpleefStationAir", false));
                    var look = Mode.Material(ArenaKit.Glow(new Color(0.42f, 0.68f, 1f, 0.22f), 1.5f));
                    foreach (var r in air.GetComponentsInChildren<Renderer>()) r.sharedMaterial = look;
                }
                if (ArenaKit.HasModel("SpleefStationMoon"))
                    Far(Mode.Prop(s, "Moon", c + MoonWay.normalized * 1050f, Vector3.one * 90f, Steel, null, "SpleefStationMoon", false));

                var sun = Ball(s, "Sun", Mode.Material(ArenaKit.Glow(new Color(1f, 0.97f, 0.9f, 1f), 7f)), 75f);
                sun.position = c - Quaternion.Euler(SunAngles) * Vector3.forward * 1250f;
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
                int side = Mode.ArenaSide;
                float middle = (side - 1) * 0.5f;
                scored.Clear();
                for (int i = 0; i < Mode.CellCount; i++)
                {
                    byte cell = net.Cell(i);
                    if (PartyModeNet.StateOf(cell) != PartyModeNet.Solid || IsLauncher(cell)) continue;
                    if (number == 0 && Mathf.Max(Mathf.Abs(i % side - middle), Mathf.Abs(i / side - middle)) <= StartKeepOff) continue;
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
                        close |= Mathf.Max(Mathf.Abs(other % side - index % side), Mathf.Abs(other / side - index / side)) < MeteorSpacing;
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
                return best / Mode.cellSize;
            }

            // every machine: a meteor for each cell the host marked, landing at the cell's deadline
            public override void Frame(PartyModeNet net, double now)
            {
                if (meteors[0] == null) return;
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
            }
        }
    }
}
