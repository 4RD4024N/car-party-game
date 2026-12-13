using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        /// <summary>
        /// Antik Tapınak: a stone court hung over a jungle gorge, its floor cut by channels from the start.
        /// Every so often the temple springs a trap: a few slabs shake and drop. Models from ArtSource/Maps/_build/SpleefTemple.py
        /// </summary>
        sealed class TempleMap : Map
        {
            // label the host puts on a warning cell its trap took (plain crumbling 0; launcher 1 only while solid): how every machine tells a trap
            const int TrapLabel = 2;
            const float FirstTrapAfter = 15f, TrapEvery = 13f, TrapWarning = 2.5f;
            const int TrapSpacing = 3, MinimumCells = 12, MaximumTraps = 5;

            // shares of the models' boxes, from SpleefTemple_report.json: the court's level from the bottom, the guardian's eyes, the water's face
            const float PyramidFloor = 0.45f, GateFloor = 0.6889f, CliffFloor = 0.666f;
            const float EyeAcross = 0.1333f, EyeUp = 0.2538f, EyeOut = 0.26f;
            const float FallsTop = 0.9117f, FallsHalfWidth = 0.0375f;
            // the water's face along the box's depth, in even steps from the box's bottom up to FallsTop
            static readonly float[] FallsDepth =
            {
                0.3395f, 0.403f, 0.3108f, 0.3263f, 0.246f, 0.2314f, 0.2518f, 0.1193f, 0.1402f, 0.1068f, 0.1014f, 0.0961f, 0.03f, 0.0595f,
                -0.0462f, -0.0694f, -0.0831f,
            };

            const float PierOut = 9f;
            const float MistDepth = 58f;
            const int FoamPerFall = 6;
            const float FoamFallTime = 5f;

            static readonly Color Stone = new(0.55f, 0.5f, 0.42f), StoneB = new(0.5f, 0.46f, 0.4f);
            static readonly Color Footing = new(0.36f, 0.33f, 0.28f);
            static readonly Color Mist = new(0.9f, 0.82f, 0.64f);
            static readonly Color EyeIdle = new(0.2f, 0.75f, 0.6f), EyeHot = new(1f, 0.42f, 0.08f);
            static readonly Color DustLight = new(0.78f, 0.72f, 0.58f, 0.55f), DustDark = new(0.56f, 0.5f, 0.4f, 0.7f);

            // the map's own shaders: weathered slabs (a mossier copy for the mossy ones), the standing stonework, the cliffs and falls
            const string StoneShader = "CarParty/Spleef Temple Stone", RuinShader = "CarParty/Spleef Temple Ruin";
            static readonly int FlareId = Shader.PropertyToID("_Flare"), MossId = Shader.PropertyToID("_Moss"),
                MossRimId = Shader.PropertyToID("_MossRim"), WearId = Shader.PropertyToID("_Wear"), CellHalfId = Shader.PropertyToID("_CellHalf"),
                CellSizeId = Shader.PropertyToID("_CellSize"), GridOriginId = Shader.PropertyToID("_GridOrigin"),
                ScaleId = Shader.PropertyToID("_Scale"), MossUpId = Shader.PropertyToID("_MossUp"), StreaksId = Shader.PropertyToID("_Streaks"),
                CracksId = Shader.PropertyToID("_Cracks");

            // host
            float playStart = float.NaN;
            int sprung;
            readonly List<int> candidates = new();
            readonly int[] chosen = new int[MaximumTraps];

            // every machine
            readonly int[] trapped = new int[MaximumTraps];
            readonly ParticleSystem[] puffs = new ParticleSystem[MaximumTraps], grit = new ParticleSystem[MaximumTraps];
            readonly Transform[] dust = new Transform[MaximumTraps];
            readonly List<(Transform streak, Transform cliff, float phase, float across)> foam = new();
            Material eyeLook, foamLook;
            int trapsShown;
            double trapEnds;
            float eyeHeat, flareShown;

            public override string TipKey => "mode.spleef.tip.temple";
            // the cells are plain boxes until DressCell puts their models on, so this only matters to a cell drawn with a model from the start
            public override Material CellLook => StoneLook(false);
            public override string Ground => "Stone";

            // null when the shader is missing: the palette stays
            Material StoneLook(bool mossy)
            {
                var look = Look(StoneShader, mossy ? "SpleefTempleStoneMoss" : "SpleefTempleStone");
                if (!look) return null;
                look.SetFloat(CellHalfId, (Mode.cellSize - 0.08f) * 0.5f);
                look.SetFloat(CellSizeId, Mode.cellSize);
                look.SetVector(GridOriginId, Mode.center - new Vector3(Mode.Half, 0f, Mode.Half));
                look.SetFloat(MossId, mossy ? 1f : 0.3f);
                look.SetFloat(MossRimId, mossy ? 0.6f : 0f);
                look.SetFloat(WearId, mossy ? 0.3f : 0.6f);
                return look;
            }

            // the cliffs' rock is coarser, streaked harder, less moss up top
            static Material RuinLook(bool cliff)
            {
                var look = Look(RuinShader, cliff ? "SpleefTempleCliff" : "SpleefTempleRuin");
                if (!look) return null;
                look.SetFloat(ScaleId, cliff ? 2.5f : 1f);
                look.SetFloat(MossUpId, cliff ? 0.3f : 0.55f);
                look.SetFloat(StreaksId, cliff ? 0.8f : 0.6f);
                look.SetFloat(CracksId, cliff ? 0.7f : 0.5f);
                return look;
            }

            static readonly (string shader, string name)[] Glowing =
            {
                (StoneShader, "SpleefTempleStone"), (StoneShader, "SpleefTempleStoneMoss"), (RuinShader, "SpleefTempleRuin"), (RuinShader, "SpleefTempleCliff"),
            };

            static void SetFlare(float flare)
            {
                foreach (var (shader, name) in Glowing)
                    if (Look(shader, name) is { } look && look) look.SetFloat(FlareId, flare);
            }
            public override Color CellColor(int x, int z) => (x + z) % 2 == 0 ? Stone : StoneB;

            string CellModel(int x, int z)
            {
                int m = Mode.ArenaSide / 2;
                int dx = Mathf.Abs(x - m), dz = Mathf.Abs(z - m);
                // a carved slab every third cell both ways, the two patterns in turn
                if (dx % 3 == 0 && dz % 3 == 0) return (dx + dz) / 3 % 2 == 0 ? "SpleefTempleCellCross" : "SpleefTempleCellRings";
                return Mode.Hash(x + 11, z + 23) < 0.35f ? "SpleefTempleCellMoss" : "SpleefTempleCell";
            }

            public override void DressCell(GameObject cell, int x, int z)
            {
                int m = Mode.ArenaSide / 2;
                bool relief = Mathf.Abs(x - m) % 3 == 0 && Mathf.Abs(z - m) % 3 == 0;
                string model = CellModel(x, z);
                ArenaKit.Dress(cell, model);
                Wear(cell, StoneLook(model == "SpleefTempleCellMoss"));
                float pick = Mode.Hash(x + 31, z + 17);
                if (relief || pick > 0.22f) return;
                bool rubble = pick < 0.08f;
                string key = rubble ? "SpleefTempleRubble" : "SpleefTempleTuft";
                if (!ArenaKit.HasModel(key)) return;
                // low, in a corner: clear of the launcher ring, nothing for a wheel to miss
                var size = rubble ? new Vector3(2.2f, 0.42f, 1.55f) : new Vector3(1.6f, 0.37f, 1.6f);
                int corner = (int)(Mode.Hash(z + 5, x + 9) * 4f);
                float reach = Mode.cellSize * 0.5f - 1.3f;
                Vector3 at = cell.transform.position + new Vector3(corner % 2 == 0 ? -reach : reach,
                    (Mode.cellThickness + size.y) * 0.5f, corner < 2 ? -reach : reach);
                var prop = Mode.Prop(Mode.root, rubble ? "Rubble" : "Tuft", at, size, Stone,
                    Quaternion.Euler(0f, Mode.Hash(x + 3, z + 41) * 360f, 0f), key);
                prop.transform.SetParent(cell.transform, true);
            }

            // temple plan: channels round the sanctuary's corners, slots in the outer courts, a well on each diagonal; the middle 9 x 9 and the
            // causeways on both axes stay whole (checked for every odd side 13..25: one piece, at most 14.4% gone)
            public override bool Carved(int x, int z)
            {
                int m = Mode.ArenaSide / 2;
                int dx = Mathf.Abs(x - m), dz = Mathf.Abs(z - m);
                int d = Mathf.Max(dx, dz), s = Mathf.Min(dx, dz);
                if (d == 5) return s >= 3;
                if (d == 8) return s == 3 || s == 4;
                if (d == 11) return s == 1 || s == 2 || s == 6 || s == 7;
                return dx == dz && (d == 7 || d == 10);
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
                    if (PartyModeNet.StateOf(net.Cell(i)) == PartyModeNet.Solid && !IsLauncher(net.Cell(i))) candidates.Add(i);
                if (candidates.Count < MinimumCells) return;
                int want = Mathf.Clamp(candidates.Count / 70 + 1, 3, MaximumTraps), n = 0;
                int side = Mode.ArenaSide;
                while (n < want)
                {
                    int best = -1;
                    float bestScore = float.MinValue;
                    foreach (int i in candidates)
                    {
                        bool close = false;
                        for (int k = 0; k < n; k++)
                            close |= Mathf.Max(Mathf.Abs(chosen[k] % side - i % side), Mathf.Abs(chosen[k] / side - i / side)) < TrapSpacing;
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
                return best / Mode.cellSize;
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

                // guardians' eyes: jade at rest, flaring while the trap grinds
                eyeHeat = Mathf.MoveTowards(eyeHeat, found > 0 ? 1f : 0f, Time.deltaTime * (found > 0 ? 6f : 0.9f));
                if (eyeLook)
                {
                    float flicker = 1f + 0.22f * eyeHeat * Mathf.Sin(Time.time * 31f);
                    ArenaKit.SetGlow(eyeLook, Color.Lerp(EyeIdle, EyeHot, eyeHeat), Mathf.Lerp(0.7f, 3.4f, eyeHeat) * flicker);
                }
                // the floor's glyphs and the jade on the stonework wake with them
                if (flareShown != eyeHeat) SetFlare(flareShown = eyeHeat);

                foreach (var (streak, cliff, phase, across) in foam)
                {
                    if (!streak || !cliff) continue;
                    float t = Mathf.Repeat(Time.time / FoamFallTime + phase, 1f);
                    // from the lip down into the mist, gathering speed
                    int rows = FallsDepth.Length - 1;
                    float row = Mathf.Lerp(rows, rows * 0.2f, t * (0.6f + 0.4f * t));
                    int lower = Mathf.Min(Mathf.FloorToInt(row), rows - 1);
                    float depth = Mathf.Lerp(FallsDepth[lower], FallsDepth[lower + 1], row - lower);
                    streak.position = cliff.TransformPoint(new Vector3(across * FallsHalfWidth, row / rows * FallsTop - 0.5f, depth + 0.012f));
                }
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
                foam.Clear();
                eyeLook = foamLook = null;
                trapsShown = 0;
                trapEnds = 0;
                eyeHeat = 0f;
                SetFlare(flareShown = 0f);
            }

            public override void BuildScenery()
            {
                Dispose();
                var s = Mode.Scenery("Temple");
                float half = Mode.ArenaSide * Mode.cellSize * 0.5f;
                // the stonework grows with the floor, though less than it: 13 cells 0.65, 25 cells 1
                float k = Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(52f, 100f, half));
                var rng = new System.Random(Mode.ArenaSide * 31 + 7);
                eyeLook = Mode.Material(ArenaKit.Glow(EyeIdle, 0.7f));

                float back = Pyramid(s, half, k);
                Court(s, half, k, rng);
                Gorge(s, Mathf.Max(half + 110f, back + 40f), rng);
                TrapDust(s);
                // late sun from over the gate, low and gold through the haze
                Mode.Air(new Vector3(30f, 35f, 0f), new Color(1f, 0.8f, 0.53f), 1.55f, new Color(0.87f, 0.76f, 0.55f), 0.003f,
                    new Color(0.74f, 0.72f, 0.6f), new Color(0.6f, 0.62f, 0.56f), new Color(0.74f, 0.62f, 0.44f), new Color(0.3f, 0.33f, 0.24f), 1f);
            }

            // a model at its box, weathered by the map's shader (not the vines and clouds); nothing where the model is missing
            GameObject Part(Transform parent, string key, Vector3 position, Vector3 size, Quaternion turn, bool shadows = true)
            {
                if (!ArenaKit.HasModel(key)) return null;
                var go = Mode.Prop(parent, key, position, size, Stone, turn, key, shadows);
                if (key != "SpleefTempleVines" && key != "SpleefTempleCloud") Wear(go, RuinLook(key.StartsWith("SpleefTempleCliff")));
                return go;
            }

            // stepped pyramid past the +Z edge, its stair terrace level with the floor across a gap; returns how far its back is from the middle
            float Pyramid(Transform s, float half, float k)
            {
                Vector3 c = Mode.center;
                var size = new Vector3(141.6f, 100f, 111.6f) * k;
                float z = half + 2f + size.z * 0.5f;
                float foot = (0.5f - PyramidFloor) * size.y - size.y * 0.5f;
                var turn = Quaternion.Euler(0f, 180f, 0f);
                Part(s, "SpleefTemplePyramid", c + new Vector3(0f, (0.5f - PyramidFloor) * size.y, z), size, turn);
                // its lowest tier carried on down into the mist
                float deep = MistDepth + 4f + foot;
                Mode.Prop(s, "PyramidFooting", c + new Vector3(0f, foot - deep * 0.5f, z), new Vector3(140f * k, deep, 110f * k), Footing, shadows: false);

                // the terrace is 33 to 43.8 m in front of the pyramid's middle
                float guardian = 0.7f + 0.6f * k;
                foreach (float side in new[] { -1f, 1f })
                    Guardian(s, c + new Vector3(side * 25f * k, 0f, z - 38.4f * k), turn, guardian);
                float curtain = 1.1f + 0.5f * k;
                foreach (float x in new[] { -38f, -17f, 17f, 38f })
                    Part(s, "SpleefTempleVines", c + new Vector3(x * k, -6.9f * curtain - 0.3f, z - 43.8f * k - 0.45f * curtain),
                        new Vector3(12f, 13.8f, 0.8f) * curtain, turn, false);
                return z + size.z * 0.5f;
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

            // piers out of the gorge all round the court, a column or a guardian on each; the gate on the -Z side
            void Court(Transform s, float half, float k, System.Random rng)
            {
                Vector3 c = Mode.center;
                float off = half + PierOut;
                int n = Mathf.Max(3, Mathf.RoundToInt(2f * half / 26f));
                int guard = Mathf.Max(1, n / 3);
                var gate = new Vector3(30.2f, 90f, 6.2f) * (0.75f + 0.35f * k);
                for (int side = 0; side < 4; side++)
                {
                    // side 0 looks out to -Z (the gate's), 2 to +Z (the pyramid's)
                    var turn = Quaternion.Euler(0f, side * 90f, 0f);
                    Vector3 outward = turn * Vector3.back, along = turn * Vector3.right;
                    for (int i = 0; i < n; i++)
                    {
                        float a = -off + 2f * off * i / n;
                        float roll = (float)rng.NextDouble(), big = 0.95f + 0.25f * (float)rng.NextDouble();
                        if (side == 2 && Mathf.Abs(a) < 56f * k + 6f) continue;
                        if (side == 0 && Mathf.Abs(a) < gate.x * 0.5f + 6f) continue;
                        Vector3 top = c + outward * off + along * a + Vector3.down * 0.6f;
                        Part(s, "SpleefTemplePier", top + Vector3.down * 35f, new Vector3(7.5f, 70f, 7.5f), turn);
                        var spin = Quaternion.Euler(0f, roll * 360f, 0f);
                        if (i == guard || i == n - guard) Guardian(s, top, Quaternion.LookRotation(-outward), 0.95f);
                        else if (i == 0 || roll < 0.45f)
                            Part(s, "SpleefTempleColumn", top + Vector3.up * 7.125f * big, new Vector3(3.7f, 14.25f, 3.7f) * big, spin);
                        else if (roll < 0.8f)
                            Part(s, "SpleefTempleColumnBroken", top + Vector3.up * 4.1f * big, new Vector3(3.2f, 8.2f, 3.3f) * big, spin);
                    }
                }
                Part(s, "SpleefTempleGate", c + new Vector3(0f, (0.5f - GateFloor) * gate.y, -off), gate, Quaternion.identity);
            }

            // jungle cliffs in a ring facing the court (two with a waterfall, the sun's side further off), mist and cloud below
            void Gorge(Transform s, float ring, System.Random rng)
            {
                Vector3 c = Mode.center;
                for (int i = 0; i < 8; i++)
                {
                    float angle = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    bool falls = i == 1 || i == 6;
                    float reach = ring * (i == 3 || i == 4 ? 1.4f : 1f) * (0.95f + 0.15f * (float)rng.NextDouble());
                    var size = new Vector3(reach * 0.92f, 166f * (1.1f + 0.25f * (float)rng.NextDouble()), 63f);
                    var cliff = Part(s, falls ? "SpleefTempleCliffFalls" : "SpleefTempleCliff",
                        c + dir * (reach + size.z * 0.5f) + Vector3.up * (0.5f - CliffFloor) * size.y, size, Quaternion.LookRotation(-dir), false);
                    if (falls && cliff) Falls(s, cliff.transform);
                }

                Mode.Sheet(s, "Mist", MistDepth, ring * 5f, Mist, 1f);
                for (int i = 0; i < 18; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f, reach = ring * 0.95f * Mathf.Sqrt((float)rng.NextDouble());
                    float big = 1.2f + 1.6f * (float)rng.NextDouble();
                    float depth = Mathf.Lerp(36f, MistDepth - 5f, (float)rng.NextDouble());
                    Part(s, "SpleefTempleCloud", c + new Vector3(Mathf.Sin(angle) * reach, -depth, Mathf.Cos(angle) * reach),
                        new Vector3(60f, 8.6f, 35f) * big, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), false);
                }
            }

            // foam sliding down a waterfall's face (moved in Frame)
            void Falls(Transform s, Transform cliff)
            {
                if (!foamLook) foamLook = Mode.Material(ArenaKit.Glow(new Color(1f, 0.98f, 0.92f, 0.85f), 1.05f));
                for (int i = 0; i < FoamPerFall; i++)
                {
                    var streak = Mode.Prop(s, "Foam", cliff.position, new Vector3(1.3f + 0.5f * (i % 3), 7f + 2.5f * (i % 2), 0.3f), Color.white,
                        cliff.rotation, shadows: false);
                    var look = streak.GetComponent<Renderer>();
                    look.sharedMaterial = foamLook;
                    look.receiveShadows = false;
                    foam.Add((streak.transform, cliff, i * 0.618f % 1f, ((i + 0.5f) / FoamPerFall * 2f - 1f) * 0.8f));
                }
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
                float across = Mode.cellSize * 0.85f;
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
