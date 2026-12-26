using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>Antik Tapınak: a court of six-sided stones over a bottomless pit in the jungle; traps drop a few of them now and then. Models: ArtSource/Maps/_build/SpleefTemple.py (buildings), SpleefTempleModels.py (stones, land, jungle, pit, parrots), SpleefTempleMaps.py (what is cut into the stones)</summary>
        sealed class TempleMap : Map
        {
            // label the host puts on a warning cell its trap took (plain crumbling 0): how every machine tells a trap
            const int TrapLabel = 2;
            const float FirstTrapAfter = 15f, TrapEvery = 13f, TrapWarning = 2.5f;
            const int TrapSpacing = 3, MinimumCells = 12, MaximumTraps = 5;

            // shares of the models' boxes, from SpleefTemple_report.json: the court's level from the bottom, the guardian's eyes, the water's face
            const float PyramidFloor = 0.45f, GateFloor = 0.6889f;
            const float EyeAcross = 0.1333f, EyeUp = 0.2538f, EyeOut = 0.26f;
            // the land's models are made with the pit's rim this far from the middle; the floor's outermost corners end Gap short of it, what stands on the rim is Terrace behind it
            const float RimModel = 60f, Gap = 3f, Terrace = 6f;
            // the stones' pitch the rims are modelled for
            const float RimPitch = 6f;

            static readonly Color Stone = new(0.58f, 0.555f, 0.5f), StoneB = new(0.5f, 0.485f, 0.45f);
            static readonly Color EyeIdle = new(0.2f, 0.75f, 0.6f), EyeHot = new(1f, 0.42f, 0.08f);
            static readonly Color DustLight = new(0.78f, 0.72f, 0.58f, 0.55f), DustDark = new(0.56f, 0.5f, 0.4f, 0.7f);

            // the map's own shaders: the floor's stones, the standing stonework, the land with its leaves, wood and falls
            const string StoneShader = "CarParty/Spleef Temple Stone", RuinShader = "CarParty/Spleef Temple Ruin", GorgeShader = "CarParty/Spleef Temple Gorge",
                DarkShader = "CarParty/Spleef Temple Dark";
            static readonly int FlareId = Shader.PropertyToID("_Flare"), CourseId = Shader.PropertyToID("_Course"), AbyssId = Shader.PropertyToID("_Abyss"), HazeAbyssId = Shader.PropertyToID("_HazeAbyss"),
                ShapeId = Shader.PropertyToID("_Shape"), KindsId = Shader.PropertyToID("_Kinds");

            // host
            float playStart = float.NaN;
            int sprung;
            readonly List<int> candidates = new();
            readonly int[] chosen = new int[MaximumTraps];

            // every machine
            readonly int[] trapped = new int[MaximumTraps];
            readonly ParticleSystem[] puffs = new ParticleSystem[MaximumTraps], grit = new ParticleSystem[MaximumTraps];
            readonly Transform[] dust = new Transform[MaximumTraps];
            Material eyeLook;
            int trapsShown;
            double trapEnds;
            float eyeHeat, flareShown;

            public override string TipKey => "mode.spleef.tip.temple";
            public override FloorPlan Layout => Mode.Hexagons;
            public override Color DustColor => DustLight;
            public override Material CellLook => StoneLook;
            public override string Ground => "Stone";
            // out of sight before it is out
            public override float FallDepth => 30f;

            // null when a shader is missing: the palette stays
            Material StoneLook
            {
                get
                {
                    var look = Look(StoneShader, "SpleefTempleStone");
                    if (!look) return null;
                    if (!look.GetTexture(KindsId))
                    {
                        look.SetTexture(ShapeId, Resources.Load<Texture2D>("Party/SpleefTempleStoneShape"));
                        look.SetTexture(KindsId, Resources.Load<Texture2D>("Party/SpleefTempleStoneKinds"));
                    }
                    return look;
                }
            }

            // courses of blocks on what is built of them; columns and guardians are carved
            Material RuinLook(bool built)
            {
                var look = Look(RuinShader, built ? "SpleefTempleBuilt" : "SpleefTempleRuin");
                if (!look) return null;
                look.SetFloat(CourseId, built ? 2.2f : 0f);
                look.SetFloat(AbyssId, Mode.center.y);
                return look;
            }

            Material GorgeLook
            {
                get
                {
                    var look = Look(GorgeShader, "SpleefTempleGorge");
                    if (look) look.SetFloat(AbyssId, Mode.center.y);
                    return look;
                }
            }

            static readonly (string shader, string name)[] Glowing =
            {
                (StoneShader, "SpleefTempleStone"), (RuinShader, "SpleefTempleRuin"), (RuinShader, "SpleefTempleBuilt"),
            };

            static void SetFlare(float flare)
            {
                foreach (var (shader, name) in Glowing)
                    if (Look(shader, name) is { } look && look) look.SetFloat(FlareId, flare);
            }
            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Stone : StoneB;

            // steps from the middle, and how far along its side of that ring
            (int ring, int along) Place(int x, int z)
            {
                int m = Mode.ArenaSide / 2, q = x - m, r = z - m, s = -q - r;
                int ring = Mathf.Max(Mathf.Abs(q), Mathf.Max(Mathf.Abs(r), Mathf.Abs(s)));
                // the two smaller ones add up to the largest: 0 on an axis, half the ring in the middle of a side
                int along = Mathf.Min(Mathf.Abs(q), Mathf.Min(Mathf.Abs(r), Mathf.Abs(s)));
                return (ring, along);
            }

            // the pictures of SpleefTempleMaps.py. Few are carved, so the floor stays calm
            const int Plain = 0, Sun = 1;

            public override int CellPicture(int x, int z)
            {
                var (ring, along) = Place(x, z);
                if (ring == 0) return Sun;
                // on the corners of every sixth ring, the rest plain
                return ring % 6 == 0 && along == 0 ? Sun : Plain;
            }

            public override void DressCell(Transform props, Vector3 top, int x, int z)
            {
                if (CellPicture(x, z) >= Sun || Mode.Hash(x + 31, z + 17) > 0.14f) return;
                // low, by a corner, nothing for a wheel to miss
                var aside = Quaternion.Euler(0f, 60f * (int)(Mode.Hash(z + 5, x + 9) * 6f), 0f) * Vector3.forward * (Mode.CellPitch * 0.5f - 0.6f);
                var fern = ArenaKit.Place(props, "SpleefTempleFern", top + aside, Quaternion.Euler(0f, Mode.Hash(x + 3, z + 41) * 360f, 0f));
                if (fern) Wear(fern, GorgeLook);
            }

            // temple plan: a channel cut through the middle of every side of two rings and a well either side of it further out; the middle
            // nine across and the six causeways stay whole
            public override bool Carved(int x, int z)
            {
                var (ring, along) = Place(x, z);
                return ring switch
                {
                    5 => along == 2,
                    8 => along == 4,
                    11 => along is 3 or 5,
                    14 => along == 5,
                    _ => false,
                };
            }

            public override void ServerBeginRound(PartyModeNet net)
            {
                playStart = float.NaN;
                sprung = 0;
            }

            // traps by the round clock, counted from the first playing frame (a scaled round starts its clock elsewhere)
            public override void ServerTick(PartyModeNet net, double now)
            {
                if (float.IsNaN(playStart)) playStart = Mode.Elapsed;
                if (Mode.Elapsed - playStart < FirstTrapAfter + sprung * TrapEvery) return;
                sprung++;
                SpringTrap(net);
            }

            // 3 to 5 solid cells by the floor that is left, apart from each other, likelier near a car
            void SpringTrap(PartyModeNet net)
            {
                candidates.Clear();
                for (int i = 0; i < Mode.CellCount; i++)
                    if (Mode.CellSolid(i)) candidates.Add(i);
                if (candidates.Count < MinimumCells) return;
                int want = Mathf.Clamp(candidates.Count / 70 + 1, 3, MaximumTraps), n = 0;
                while (n < want)
                {
                    int best = -1;
                    float bestScore = float.MinValue;
                    foreach (int i in candidates)
                    {
                        bool close = false;
                        for (int k = 0; k < n; k++)
                            close |= Mode.Floor.Steps(chosen[k], i) < TrapSpacing;
                        if (close) continue;
                        float score = Random.value * 3f - Mathf.Min(8f, CellsToNearestCar(i)) * 0.35f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = i;
                        }
                    }
                    if (best < 0) break;
                    chosen[n++] = best;
                }
                for (int k = 0; k < n; k++)
                {
                    Mode.CrumbleCell(chosen[k], TrapWarning);
                    if (PartyModeNet.StateOf(net.Cell(chosen[k])) == PartyModeNet.Warning)
                        net.SetCell(chosen[k], PartyModeNet.MakeCell(PartyModeNet.Warning, TrapLabel));
                }
                Debug.Log($"[CarParty] Spleef Temple: trap {sprung} takes {n} slabs");
            }

            float CellsToNearestCar(int index)
            {
                Vector3 at = Flat(Mode.CellCenter(index));
                float best = float.MaxValue;
                foreach (var p in Mode.alive)
                    if (p) best = Mathf.Min(best, Vector3.Distance(at, Flat(p.transform.position)));
                return best / Mode.CellPitch;
            }

            // the trap is read off the cells (label and deadline), so it looks the same on the host and on clients
            public override void Frame(PartyModeNet net, double now)
            {
                int found = 0;
                double ends = 0;
                for (int i = 0; i < Mode.CellCount && found < MaximumTraps; i++)
                {
                    byte c = net.Cell(i);
                    if (PartyModeNet.StateOf(c) != PartyModeNet.Warning || PartyModeNet.LabelOf(c) != TrapLabel) continue;
                    double deadline = net.CellDeadline(i);
                    if (deadline <= now) continue;
                    trapped[found++] = i;
                    if (deadline > ends) ends = deadline;
                }
                trapEnds = ends;
                if (found > 0 && trapsShown == 0)
                    SoundBank.PlayBig(SoundBank.Crunch, Mode.CellCenter(trapped[0]), 0.9f, 40f, 300f);
                trapsShown = found;

                for (int k = 0; k < MaximumTraps; k++)
                {
                    bool on = k < found;
                    if (on && dust[k]) dust[k].position = Mode.CellCenter(trapped[k]);
                    Emit(puffs[k], on);
                    Emit(grit[k], on);
                }

                if (found > 0) startledUntil = Time.time + FlightAfterTrap;
                foreach (var bird in birds)
                {
                    if (!bird.body) continue;
                    if (bird.sits) bird.aloft = Mathf.MoveTowards(bird.aloft, Time.time < startledUntil ? 1f : 0f, Time.deltaTime * 0.45f);
                    Fly(bird, Time.time);
                }

                // guardians' eyes: jade at rest, flaring while the trap grinds
                eyeHeat = Mathf.MoveTowards(eyeHeat, found > 0 ? 1f : 0f, Time.deltaTime * (found > 0 ? 6f : 0.9f));
                if (eyeLook)
                {
                    float flicker = 1f + 0.22f * eyeHeat * Mathf.Sin(Time.time * 31f);
                    ArenaKit.SetGlow(eyeLook, Color.Lerp(EyeIdle, EyeHot, eyeHeat), Mathf.Lerp(0.7f, 3.4f, eyeHeat) * flicker);
                }
                Wake(now);
                // the floor's glyphs and the jade on the stonework wake with them
                if (flareShown != eyeHeat) SetFlare(flareShown = eyeHeat);
            }

            static void Emit(ParticleSystem system, bool on)
            {
                if (!system) return;
                var emission = system.emission;
                if (emission.enabled != on) emission.enabled = on;
            }

            public override bool CenterText(double now, out HudText main, out HudText sub)
            {
                float left = (float)(trapEnds - now);
                if (left <= 0f || left > TrapWarning + 1f) return base.CenterText(now, out main, out sub);
                main = new HudText("hud.spleef.trap");
                sub = new HudText("hud.spleef.trap.sub", Mathf.Ceil(left));
                return true;
            }

            public override void Dispose()
            {
                eyeLook = null;
                colossusHead = colossusArm = null;
                colossusEyes = null;
                Shader.SetGlobalVector(HazeAbyssId, Vector4.zero);
                birds.Clear();
                perches.Clear();
                startledUntil = 0f;
                trapsShown = 0;
                trapEnds = 0;
                eyeHeat = 0f;
                SetFlare(flareShown = 0f);
            }

            public override void BuildScenery()
            {
                Dispose();
                var s = Mode.Scenery("Temple");
                // the floor's flat sides look to the pyramid and the gate, its corners to either side
                float half = Mode.ArenaSide / 2 * Mode.CellPitch * 0.8660254f + Mode.CellPitch * 0.5f * HexCells.Along;
                // the stonework grows with the floor, though less than it: 17 cells 0.56, 29 cells 0.91
                float k = Mathf.Lerp(0.56f, 0.91f, Mathf.InverseLerp(45f, 76f, half));
                var rng = new System.Random(Mode.ArenaSide * 31 + 7);
                eyeLook = Mode.Material(ArenaKit.Glow(EyeIdle, 0.7f));

                float rim = half + Gap;
                Pyramid(s, rim, k);
                Court(s, rim, k, rng);
                Colossus(s, rim);
                Jungle(s, rim);
                Parrots(s, rim, k, rng);
                TrapDust(s);
                // clear morning over the jungle: the sun from beside the gate, blue air between the hills
                Mode.Air(new Vector3(40f, 38f, 0f), new Color(1f, 0.93f, 0.8f), 1.75f, new Color(0.66f, 0.79f, 0.84f), 0.0019f,
                    new Color(0.42f, 0.66f, 0.86f), new Color(0.56f, 0.66f, 0.76f), new Color(0.56f, 0.6f, 0.56f), new Color(0.27f, 0.32f, 0.25f), 1f);
                Mode.root.GetComponentInChildren<DriftAtmosphere>().Sky(SkyStyle.Day);
            }

            // a model at its box, weathered by the map's shader (not the vines); nothing where the model is missing
            GameObject Part(Transform parent, string key, Vector3 position, Vector3 size, Quaternion turn, bool shadows = true)
            {
                if (!ArenaKit.HasModel(key)) return null;
                var go = Mode.Prop(parent, key, position, size, Stone, turn, key, shadows);
                if (key != "SpleefTempleVines") Wear(go, RuinLook(key is "SpleefTemplePyramid" or "SpleefTempleGate"));
                return go;
            }

            // stepped pyramid on the pit's +Z rim, its stair terrace level with the court
            void Pyramid(Transform s, float rim, float k)
            {
                Vector3 c = Mode.center;
                var size = new Vector3(141.6f, 100f, 111.6f) * k;
                float z = rim - 1.5f + size.z * 0.5f;
                var turn = Quaternion.Euler(0f, 180f, 0f);
                Part(s, "SpleefTemplePyramid", c + new Vector3(0f, (0.5f - PyramidFloor) * size.y, z), size, turn);

                // the terrace is 33 to 43.8 m in front of the pyramid's middle
                float guardian = 0.7f + 0.6f * k;
                foreach (float side in new[] { -1f, 1f })
                    Guardian(s, c + new Vector3(side * 25f * k, 0f, z - 38.4f * k), turn, guardian);
            }

            // a guardian standing on a point, and its two eyes (one glowing material for them all)
            void Guardian(Transform s, Vector3 foot, Quaternion turn, float scale)
            {
                var size = new Vector3(6f, 13f, 5f) * scale;
                var statue = Part(s, "SpleefTempleStatue", foot + Vector3.up * size.y * 0.5f, size, turn);
                if (!statue) return;
                foreach (float side in new[] { -1f, 1f })
                {
                    var eye = Mode.Prop(s, "GuardianEye", statue.transform.TransformPoint(new Vector3(side * EyeAcross, EyeUp, EyeOut)),
                        new Vector3(0.72f, 0.52f, 0.08f) * scale, EyeIdle, turn, shadows: false);
                    var look = eye.GetComponent<Renderer>();
                    look.sharedMaterial = eyeLook;
                    look.receiveShadows = false;
                }
            }

            // the seated giant in the jungle past one side of the court; its joints where SpleefTempleColossus.py has them
            const int ColossusSide = 5;
            const float ColossusScale = 1.15f, WakeEvery = 27f, WakeLasts = 11f, WakeFirst = 9f;
            static readonly Vector3 Neck = new(0f, 26.2f, -2.6f), Shoulder = new(8.7f, 24.2f, -2.3f);
            static readonly Color GiantEye = new(1f, 0.52f, 0.12f);
            Transform colossusHead, colossusArm;
            Material colossusEyes;
            int wakeHeard = -1;

            void Colossus(Transform s, float rim)
            {
                if (!ArenaKit.HasModel("SpleefTempleColossusBody")) return;
                Vector3 outward = Quaternion.Euler(0f, ColossusSide * 60f, 0f) * Vector3.back;
                var hub = new GameObject("Colossus").transform;
                hub.SetParent(s, false);
                hub.SetPositionAndRotation(Mode.center + outward * (rim + Terrace + 15f) + Vector3.down * 1.5f, Quaternion.LookRotation(-outward));
                hub.localScale = Vector3.one * ColossusScale;
                Transform Joint(string key, Vector3 at)
                {
                    var joint = new GameObject(key).transform;
                    joint.SetParent(hub, false);
                    joint.localPosition = at;
                    var model = ArenaKit.Place(joint, key, joint.position, joint.rotation);
                    if (model) Wear(model, RuinLook(false));
                    return joint;
                }
                Joint("SpleefTempleColossusBody", Vector3.zero);
                colossusHead = Joint("SpleefTempleColossusHead", Neck);
                colossusArm = Joint("SpleefTempleColossusArm", Shoulder);
                var eyes = ArenaKit.Place(colossusHead, "SpleefTempleColossusEyes", colossusHead.position, colossusHead.rotation);
                colossusEyes = Mode.Material(ArenaKit.Glow(GiantEye, 0.12f));
                if (eyes)
                    foreach (var r in eyes.GetComponentsInChildren<Renderer>())
                    {
                        r.sharedMaterial = colossusEyes;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                wakeHeard = -1;
                Wake(0);
            }

            // by the shared clock, so everybody sees it wake at once: the eyes first, then the head looks over the court and the hand comes off the knee
            void Wake(double now)
            {
                if (!colossusHead) return;
                double t = now + WakeEvery - WakeFirst;
                int turn = (int)(t / WakeEvery);
                float at = (float)(t - turn * (double)WakeEvery);
                bool awake = turn > 0 && at < WakeLasts;
                float Rise(float from, float to, float back, float end) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(back, end, at)));
                float eyes = awake ? Rise(0f, 1.2f, WakeLasts - 1.6f, WakeLasts) : 0f;
                float moved = awake ? Rise(0.8f, 3.6f, 7.2f, WakeLasts - 0.6f) : 0f;
                float side = Mode.Hash(turn, 5) < 0.5f ? -1f : 1f;
                // looks to one side, then slowly across
                float look = side * Mathf.Lerp(1f, -0.7f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.8f, 6.8f, at)));
                // stone on stone: it shudders while it moves
                float grind = moved > 0.02f && moved < 0.98f ? Mathf.Sin(at * 47f) * 0.12f : 0f;
                colossusHead.localRotation = Quaternion.Euler(14f * moved, 26f * look * moved + grind, 0f);
                colossusArm.localRotation = Quaternion.Euler(-34f * moved + grind, 0f, 5f * moved);
                ArenaKit.SetGlow(colossusEyes, GiantEye, Mathf.Lerp(0.12f, 2.6f + 0.3f * Mathf.Sin(at * 9f), eyes));
                if (!awake || wakeHeard == turn) return;
                wakeHeard = turn;
                if (at < 1f) SoundBank.PlayBig(SoundBank.Crunch, colossusHead.position, 0.7f, 50f, 320f);
            }

            // columns and guardians along the pit's rim; the gate on the -Z side, the way out of the jungle behind it
            void Court(Transform s, float rim, float k, System.Random rng)
            {
                Vector3 c = Mode.center;
                float off = rim + Terrace, reach = off * HexCells.Along * 0.5f;
                int n = Mathf.Max(3, Mathf.RoundToInt(2f * reach / 19f));
                var gate = new Vector3(30.2f, 90f, 6.2f) * (0.75f + 0.35f * k);
                for (int side = 0; side < 6; side++)
                {
                    // side 0 looks out to -Z (the gate's), 3 to +Z (the pyramid's)
                    var turn = Quaternion.Euler(0f, side * 60f, 0f);
                    Vector3 outward = turn * Vector3.back, along = turn * Vector3.right;
                    for (int i = 0; i < n; i++)
                    {
                        float a = -reach + 2f * reach * i / n;
                        float roll = (float)rng.NextDouble(), big = 0.95f + 0.25f * (float)rng.NextDouble();
                        Vector3 foot = c + outward * off + along * a;
                        // clear of the pyramid and of the gate
                        if (foot.z > c.z + rim - 8f && Mathf.Abs(foot.x - c.x) < 70.8f * k + 6f) continue;
                        if (side == 0 && Mathf.Abs(a) < gate.x * 0.5f + 5f) continue;
                        if (side == ColossusSide && Mathf.Abs(a) < 15f) continue;
                        var spin = Quaternion.Euler(0f, roll * 360f, 0f);
                        if (i == 0) Guardian(s, foot, Quaternion.LookRotation(ArenaKit.Flat(c - foot) * Vector3.forward), 0.95f);
                        else if (roll < 0.5f)
                            Part(s, "SpleefTempleColumn", foot + Vector3.up * 7.125f * big, new Vector3(3.7f, 14.25f, 3.7f) * big, spin);
                        else if (roll < 0.85f)
                            Part(s, "SpleefTempleColumnBroken", foot + Vector3.up * 4.1f * big, new Vector3(3.2f, 8.2f, 3.3f) * big, spin);
                        if (i > 0 && roll < 0.5f) perches.Add(foot + Vector3.up * 14.25f * big);
                    }
                }
                Part(s, "SpleefTempleGate", c + new Vector3(0f, (0.5f - GateFloor) * gate.y, -off), gate, Quaternion.identity);
            }

            // the pit going down into the dark, the land from its rim up to the cliffs and what grows on it (in six parts: only those in view are drawn)
            void Jungle(Transform s, float rim)
            {
                Vector3 c = Mode.center;
                float grown = rim / RimModel;
                // the air's haze stays out of the pit, or it would lie on the black like water
                Shader.SetGlobalVector(HazeAbyssId, new Vector4(c.x, c.y, c.z, rim * HexCells.Along + 1f));
                Vector3 whole = Vector3.one * grown, wide = new(grown, 1f, grown);
                // the rim is the court's own outline: the stones sit in it like a key in its lock
                var fitted = new Vector3(Mode.CellPitch / RimPitch, 1f, Mode.CellPitch / RimPitch);
                Land(s, "SpleefTempleRimVines" + Mode.ArenaSide, fitted, GorgeLook);
                Land(s, "SpleefTempleRim" + Mode.ArenaSide, fitted, RuinLook(true));
                Land(s, "SpleefTempleDark", wide, Look(DarkShader, "SpleefTempleDark"));
                Land(s, "SpleefTempleLand", whole, GorgeLook);
                for (int k = 0; k < 6; k++) Land(s, "SpleefTempleJungle" + k, whole, GorgeLook);

                // the parapet goes on upwards unseen: a car slides along it and goes down where the stones are gone, it never lands in the jungle
                Mode.Floor.Fence(s, c, 38f, 30f);
            }

            void Land(Transform s, string key, Vector3 scale, Material look)
            {
                var part = ArenaKit.Place(s, key, Mode.center, Quaternion.identity);
                if (!part) return;
                part.transform.localScale = scale;
                Wear(part, look);
                foreach (var r in part.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // macaws: some circle over the court in twos and threes, some sit on the columns until a trap goes off
            sealed class Bird
            {
                public Transform body, left, right;
                public Vector3 seat, centre;
                public float round, pace, phase, height, aloft;
                public bool sits;
            }

            const int Flying = 7, Sitting = 4;
            const float FlightAfterTrap = 9f;
            readonly List<Bird> birds = new();
            readonly List<Vector3> perches = new();
            float startledUntil;

            void Parrots(Transform s, float rim, float k, System.Random rng)
            {
                float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
                if (!ArenaKit.HasModel("SpleefTempleParrot")) return;
                for (int i = 0; i < Flying + Mathf.Min(Sitting, perches.Count); i++)
                {
                    bool sits = i >= Flying;
                    int flock = i / 3;
                    var bird = new Bird
                    {
                        sits = sits, aloft = sits ? 0f : 1f, phase = sits ? R(0f, 6.28f) : flock * 2.1f + i % 3 * 0.09f,
                        round = sits ? R(0.35f, 0.6f) * rim : (0.55f + 0.22f * flock) * rim + i % 3 * 2.2f, pace = 11f + (sits ? R(0f, 3f) : flock),
                        height = sits ? R(14f, 20f) : 13f + flock * 4f + i % 3 * 0.9f, centre = Mode.center,
                    };
                    if (sits)
                    {
                        int pick = rng.Next(perches.Count);
                        bird.seat = perches[pick];
                        perches.RemoveAt(pick);
                    }
                    var body = ArenaKit.Place(s, "SpleefTempleParrot", Mode.center, Quaternion.identity);
                    var left = ArenaKit.Place(body.transform, "SpleefTempleParrotWingL", Mode.center, Quaternion.identity);
                    var right = ArenaKit.Place(body.transform, "SpleefTempleParrotWingR", Mode.center, Quaternion.identity);
                    if (!left || !right) return;
                    left.transform.localPosition = right.transform.localPosition = new Vector3(0f, 0.08f, 0.12f);
                    body.transform.localScale = Vector3.one * 1.25f;
                    foreach (var r in body.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    (bird.body, bird.left, bird.right) = (body.transform, left.transform, right.transform);
                    birds.Add(bird);
                    Fly(bird, 0f);
                }
                perches.Clear();
            }

            static Vector3 OnRound(Bird b, float time)
            {
                float turn = b.phase + time * b.pace / b.round;
                return b.centre + new Vector3(Mathf.Cos(turn) * b.round, b.height + Mathf.Sin(time * 0.5f + b.phase * 3f) * 1.6f, Mathf.Sin(turn) * b.round * 0.8f);
            }

            static void Fly(Bird b, float time)
            {
                Vector3 at = OnRound(b, time), next = OnRound(b, time + 0.1f);
                float up = Mathf.SmoothStep(0f, 1f, b.aloft);
                Vector3 seat = b.seat + Vector3.up * 0.3f;
                var way = Quaternion.LookRotation(next - at) * Quaternion.Euler(0f, 0f, 16f);
                // seated: upright, looking about
                var rest = Quaternion.LookRotation(ArenaKit.Flat(b.centre - b.seat) * Vector3.forward) * Quaternion.Euler(-38f, Mathf.Round(Mathf.Sin(time * 0.7f + b.phase)) * 24f, 0f);
                b.body.SetPositionAndRotation(b.sits ? Vector3.Lerp(seat, at, up) : at, b.sits ? Quaternion.Slerp(rest, way, Mathf.Clamp01(up * 6f)) : way);
                // a few beats, then a glide
                float beat = Mathf.Clamp01(Mathf.Sin(time * 0.9f + b.phase * 5f) * 3f + 1.4f);
                float open = Mathf.Clamp01(b.aloft * 12f), flap = Mathf.Sin(time * 15f + b.phase * 7f) * 38f * beat + 8f;
                b.left.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-72f, 0f, open), Mathf.Lerp(62f, -flap, open));
                b.right.localRotation = Quaternion.Euler(0f, Mathf.Lerp(72f, 0f, open), Mathf.Lerp(-62f, flap, open));
            }

            // per trap slot: dust puffing off the slab's top and grit trickling from under it
            void TrapDust(Transform s)
            {
                for (int k = 0; k < MaximumTraps; k++)
                {
                    dust[k] = new GameObject($"TrapDust_{k}").transform;
                    dust[k].SetParent(s, false);
                    puffs[k] = Dust(dust[k], "Puffs", true);
                    grit[k] = Dust(dust[k], "Grit", false);
                }
            }

            ParticleSystem Dust(Transform parent, string name, bool up)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = up ? Vector3.up * 0.2f : Vector3.down * (Mode.cellThickness + 0.1f);
                var system = go.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (!FxLibrary.Dress(system, FxKind.Smoke, 0.2f))
                {
                    Object.Destroy(go);
                    return null;
                }
                var main = system.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 90;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSpeed = up ? new ParticleSystem.MinMaxCurve(0.4f, 1.4f) : new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
                main.startSize = up ? new ParticleSystem.MinMaxCurve(0.9f, 1.9f) : new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(DustLight, DustDark);
                main.gravityModifier = up ? -0.03f : 1.1f;
                var shape = system.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.rotation = new Vector3(up ? -90f : 90f, 0f, 0f);
                float across = Mode.CellPitch * 0.8f;
                shape.scale = new Vector3(across, across, 0.1f);
                var emission = system.emission;
                emission.enabled = false;
                emission.rateOverTime = up ? 22f : 34f;
                var fade = system.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                system.Play();
                return system;
            }
        }
    }
}
