using System.Linq;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The collapsing floor's <b>Opera Sahnesi</b>, built in code on every machine alike: an empty opera house at night.
    /// <list type="bullet">
    /// <item>The floor is a T (<see cref="OperaCarved"/>): the wide stage on +z (all columns, the upper rows; 25 x 12 on the
    /// biggest floor), a thrust runway down the middle on -z (7 x 12), scaled down with smaller rooms. The floor's middle
    /// (where the closing rings end) is where they meet, so the last ground is always whole and joined.</item>
    /// <item>The edge is a drop: the stalls lie 28 m below (the kill plane at -8 is 20 m above them), under the proscenium,
    /// the curtains and four tiers of gold balconies. Solid (invisible) walls behind the curtains stop a car before it can pass through them.</item>
    /// <item>Trapdoors: every <see cref="OperaTrapEvery"/> s the host marks <see cref="OperaTrapCells"/> cells (near the cars
    /// rather than far away), which drop <see cref="OperaTrapWarning"/> s later under a follow spot.</item>
    /// <item>The chandelier: at mid-round the host marks a 3 x 3 patch where cars are; <see cref="OperaFallWarning"/> s of
    /// gathering shadow later it hits and takes those cells.</item>
    /// </list>
    /// Everything that moves is in <see cref="SpleefOperaRig"/>, which reads the marks from the cells' labels.
    /// </summary>
    public partial class SpleefMode
    {
        /// <summary>The opera's number in the mode's arena list.</summary>
        const int OperaArena = 2;
        /// <summary>The screen name, for the mode's name list.</summary>
        const string OperaArenaName = "Opera Sahnesi";
        /// <summary>A line for the mode's instructions on this arena.</summary>
        const string OperaTip = " Spot ışığının vurduğu kareler 2 saniyede düşer; avizenin gölgesinden kaç!";

        // The labels the host puts on a warning cell (plain crumbling carries 0, a launcher 1 and only while solid).
        public const int OperaTrapLabel = 2, OperaFallLabel = 3, OperaFallCentreLabel = 4;

        public const float OperaTrapEvery = 15f, OperaTrapWarning = 2f;
        const int OperaTrapCells = 3;
        const int OperaTrapSpacing = 2;
        const int OperaMinimumCells = 12;
        const float OperaFallWarning = 3f;

        // The house, at the biggest floor's size (metres; OperaScale scales the plan and the heights with the floor).
        const float OperaPit = -28f;
        const float OperaCeiling = 72f;
        const float OperaWing = 10f;
        const float OperaWallOut = 30f;
        const float OperaBack = 60f;

        float operaNextTrap;
        bool operaChandelierDone;
        SpleefOperaRig operaRig;

        static readonly Color OperaPlank = new(0.6f, 0.45f, 0.28f), OperaPlankB = new(0.54f, 0.4f, 0.24f);
        static readonly Color OperaDarkRed = new(0.2f, 0.05f, 0.06f);
        static readonly Color OperaCarpet = new(0.26f, 0.05f, 0.06f);
        static readonly Color OperaBlack = new(0.06f, 0.05f, 0.05f);
        static readonly Color OperaGold = new(0.82f, 0.64f, 0.2f);
        static readonly Color OperaWood = new(0.2f, 0.14f, 0.09f);
        static readonly Color OperaSteel = new(0.12f, 0.12f, 0.14f);

        // ================= The T =================

        // The first row of the stage. A 25 floor: rows 13..24 the stage, 1..12 the runway; row 0 never was.
        int OperaStageRow => (ArenaSide + 1) / 2;
        int OperaRunwayCells => Mathf.RoundToInt(ArenaSide * 7f / 25f) | 1;
        float OperaStageFront => OperaStageRow * cellSize - Half;
        float OperaRunwayTip => cellSize - Half;
        float OperaRunwayHalf => OperaRunwayCells * cellSize * 0.5f;
        float OperaScale => Half / 100f;

        /// <summary>Is this cell outside the T? (Host, for <see cref="CarveFloor"/>.)</summary>
        bool OperaCarved(int index)
        {
            int x = index % ArenaSide, z = index / ArenaSide;
            if (z >= OperaStageRow) return false;
            return z < 1 || Mathf.Abs(x - ArenaSide / 2) > OperaRunwayCells / 2;
        }

        /// <summary>Starts on the stage, in an oval round its middle, facing in.</summary>
        Pose OperaSpawnPose(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            float angle = rank / (float)count * Mathf.PI * 2f;
            int rows = ArenaSide - OperaStageRow;
            float middleZ = OperaStageRow + (rows - 1) * 0.5f;
            float acrossX = count == 1 ? 0f : Mathf.Min(5f, (ArenaSide - 3) * 0.5f);
            float acrossZ = count == 1 ? 0f : Mathf.Min(3.5f, (rows - 2) * 0.5f);
            int x = Mathf.Clamp(ArenaSide / 2 + Mathf.RoundToInt(Mathf.Sin(angle) * acrossX), 1, ArenaSide - 2);
            int z = Mathf.Clamp(Mathf.RoundToInt(middleZ + Mathf.Cos(angle) * acrossZ), OperaStageRow, ArenaSide - 2);
            Vector3 position = CellCenter(z * ArenaSide + x) + Vector3.up * 0.6f;
            Vector3 stageMiddle = center + new Vector3(0f, 0f, (middleZ + 0.5f) * cellSize - Half);
            Vector3 toMiddle = stageMiddle - position;
            return new Pose(position, ArenaKit.Flat(toMiddle.sqrMagnitude > 0.01f ? toMiddle : Vector3.back));
        }

        // Planks run the same way on every cell; half are turned end for end so the hinges and tape are no wallpaper.
        Quaternion OperaCellTurn(int x, int z) => Quaternion.Euler(0f, Hash(z, x) < 0.5f ? 180f : 0f, 0f);
        Color OperaCellColor(int x, int z) => (x + z) % 2 == 0 ? OperaPlank : OperaPlankB;

        // ================= The twists (host) =================

        void OperaBeginRound()
        {
            operaNextTrap = OperaTrapEvery;
            operaChandelierDone = false;
        }

        // Mid-round, or the middle of the floor's closing if that is sooner: small floors do not last the half.
        float OperaChandelierAt => Mathf.Min(roundTimeLimit * 0.5f, firstShrinkAfter + MaximumClosingRings * 0.5f * Mathf.Max(1f, shrinkInterval));

        void OperaTick(PartyModeNet net, double now)
        {
            if (Elapsed >= operaNextTrap)
            {
                operaNextTrap += OperaTrapEvery;
                OperaMarkTrapdoors(net, now);
            }
            if (!operaChandelierDone && Elapsed >= OperaChandelierAt - OperaFallWarning)
            {
                operaChandelierDone = true;
                OperaDropChandelier(net, now);
            }
        }

        bool OperaFree(PartyModeNet net, int index) =>
            PartyModeNet.StateOf(net.Cell(index)) == PartyModeNet.Solid && !IsLauncher(net.Cell(index)) && !crumbleAt.ContainsKey(index);

        void OperaMarkTrapdoors(PartyModeNet net, double now)
        {
            // The cells near a car come first (with enough luck in it that no one spot is sure), a little apart.
            var ranked = Enumerable.Range(0, CellCount).Where(i => OperaFree(net, i))
                .Select(i => (index: i, score: Random.value * 3f - Mathf.Min(8f, OperaCellsToNearestCar(i)) * 0.35f))
                .OrderByDescending(c => c.score).ToList();
            if (ranked.Count < OperaMinimumCells) return;
            var chosen = new int[OperaTrapCells];
            int n = 0;
            foreach (var (index, _) in ranked)
            {
                if (n == OperaTrapCells) break;
                bool close = false;
                for (int k = 0; k < n; k++)
                    close |= Mathf.Max(Mathf.Abs(chosen[k] % ArenaSide - index % ArenaSide), Mathf.Abs(chosen[k] / ArenaSide - index / ArenaSide)) < OperaTrapSpacing;
                if (!close) chosen[n++] = index;
            }
            for (int k = 0; k < n; k++)
            {
                Crumble(chosen[k], now, OperaTrapWarning);
                net.SetCell(chosen[k], PartyModeNet.MakeCell(PartyModeNet.Warning, OperaTrapLabel));
            }
            Debug.Log($"[CarParty] Spleef Opera: {n} trapdoors marked at {Elapsed:0}s");
        }

        float OperaCellsToNearestCar(int index)
        {
            Vector3 at = Flat(CellCenter(index));
            float best = float.MaxValue;
            foreach (var p in alive)
                if (p) best = Mathf.Min(best, Vector3.Distance(at, Flat(p.transform.position)));
            return best / cellSize;
        }

        void OperaDropChandelier(PartyModeNet net, double now)
        {
            // The whole patch standing, cars in it, not about to go with the next ring.
            int best = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < CellCount; i++)
            {
                if (!OperaFree(net, i)) continue;
                int x = i % ArenaSide, z = i / ArenaSide;
                if (x < 1 || z < 1 || x > ArenaSide - 2 || z > ArenaSide - 2) continue;
                int standing = 0;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (PartyModeNet.StateOf(net.Cell((z + dz) * ArenaSide + x + dx)) == PartyModeNet.Solid) standing++;
                float score = standing + Random.value * 1.5f;
                foreach (var p in alive)
                    if (p && Vector3.Distance(Flat(CellCenter(i)), Flat(p.transform.position)) < cellSize * 1.6f) score += 4f;
                if (RingOf(i) <= closingRings + 1) score -= 8f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            if (best < 0) return;
            int bx = best % ArenaSide, bz = best / ArenaSide;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int i = (bz + dz) * ArenaSide + bx + dx;
                    if (PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Solid) continue; // already going: it goes by its own clock
                    Crumble(i, now, OperaFallWarning);
                    net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Warning, i == best ? OperaFallCentreLabel : OperaFallLabel));
                }
            Debug.Log($"[CarParty] Spleef Opera: chandelier coming down on cell {best} at {Elapsed:0}s");
        }

        /// <summary>The chandelier's warning, while it is coming: it goes before the floor's own lines.</summary>
        bool OperaCenterText(out string main, out string sub)
        {
            main = sub = string.Empty;
            if (!operaRig || operaRig.ChandelierLeft <= 0f) return false;
            main = "AVİZE DÜŞÜYOR!";
            sub = $"Gölgeden kaç · {Seconds(operaRig.ChandelierLeft)} sn";
            return true;
        }

        // ================= The house (every machine) =================

        Vector3 OAt(float x, float y, float z) => center + new Vector3(x, y, z);

        // For looks: no collider, no shadow (the roof and walls must not put the stage in the dark).
        GameObject OProp(Transform parent, string name, Vector3 world, Vector3 size, Color color, Quaternion? turn = null, string art = null)
        {
            var go = ArenaKit.Box(parent, name, world, size, color, turn, collider: false, art: art);
            var c = go.GetComponent<Collider>();
            if (c) c.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // A span between two corners (x0..x1, y0..y1, z0..z1).
        GameObject OSpan(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, Color color) =>
            OProp(parent, name, OAt((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), color);

        // Only a collider: what stops a car going through a curtain or a wall.
        void OSolid(Transform parent, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var go = ArenaKit.Box(parent, "Stop", OAt((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), Color.black);
            go.GetComponent<Renderer>().enabled = false;
        }

        void OperaHouse()
        {
            var s = new GameObject("OperaHouse").transform;
            s.SetParent(root, false);
            float k = OperaScale;
            float top = OperaCeiling * k;
            float wing = Half + OperaWing * k;              // the stage's side curtains
            float wallX = Half + OperaWallOut * k;          // the auditorium's side walls
            float backZ = Half + OperaWing * k;             // the stage's back curtain
            float hallZ = -(Half + OperaBack * k);          // the auditorium's back wall
            float front = OperaStageFront;
            float tip = OperaRunwayTip;
            float runway = OperaRunwayHalf;

            OperaShell(s, k, top, wing, wallX, backZ, hallZ, front);
            OperaCurtains(s, k, top, wing, backZ, front);
            OperaBalconies(s, k, wallX, hallZ, front);
            OperaStalls(s, k, runway, wallX, hallZ, tip, front);
            OperaUnderStage(s, k, wing, backZ, front, tip, runway);
            OperaFootlights(s, front, tip, runway);
            OperaStops(s, top, wing, wallX, backZ, hallZ, front);

            // The follow spots on a truss in front of the house's top tier, the rig, the air.
            float lampY = top - 8f * k;
            float lampZ = -Half * 0.55f;
            OSpan(s, "Truss", -32f * k, 32f * k, lampY + 1.2f, lampY + 2.2f, lampZ - 0.6f, lampZ + 0.6f, OperaSteel);
            foreach (float x in new[] { -24f * k, 24f * k })
                OSpan(s, "TrussHanger", x - 0.2f, x + 0.2f, lampY + 2.2f, top + 0.2f, lampZ - 0.2f, lampZ + 0.2f, OperaSteel);
            var lamps = new[] { OAt(-14f * k, lampY, lampZ), OAt(0f, lampY, lampZ), OAt(14f * k, lampY, lampZ) };

            // Clear of the proscenium's header when hauled across under it, the lowest house included.
            float openingTop = OperaPit + (top - OperaPit) * 0.83f;
            float hang = Mathf.Min(27f, openingTop - 3.5f);
            operaRig = new GameObject("OperaRig").AddComponent<SpleefOperaRig>();
            operaRig.transform.SetParent(s, false);
            operaRig.Build(this, center, cellSize, top, hang, OperaPit, Half, front, new Vector3(0f, 0f, front + cellSize), lamps);

            // The house lights at their lowest: warm on the balconies, a red glow on the curtain. No shadows from any.
            OperaGlow(s, OAt(-wallX * 0.7f, 22f * k, hallZ * 0.45f), new Color(1f, 0.72f, 0.45f), 110f * k + 30f, 1.2f, 40f * k + 10f);
            OperaGlow(s, OAt(wallX * 0.7f, 22f * k, hallZ * 0.45f), new Color(1f, 0.72f, 0.45f), 110f * k + 30f, 1.2f, 40f * k + 10f);
            OperaGlow(s, OAt(0f, 34f * k, backZ - 26f * k), new Color(1f, 0.32f, 0.22f), 120f * k + 30f, 1f, 40f * k + 10f);

            // Night in the house: a low warm key from the front of house, dim plum all round, dark haze.
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            var air = at.AddComponent<DriftAtmosphere>();
            air.Configure(new Vector3(52f, 0f, 0f), new Color(1f, 0.86f, 0.72f), 0.6f, new Color(0.07f, 0.03f, 0.035f), 0.002f,
                new Color(0.03f, 0.015f, 0.02f), new Color(0.3f, 0.2f, 0.24f), new Color(0.42f, 0.26f, 0.2f), new Color(0.22f, 0.08f, 0.08f), 0.95f);
            air.ClearToSky().Within(700f);
        }

        static void OperaGlow(Transform parent, Vector3 at, Color color, float range, float brightness, float distance)
        {
            var light = new GameObject("HouseLight").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = at;
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = brightness * distance * distance;
            light.shadows = LightShadows.None;
        }

        // ---------------- Walls, roof, floors ----------------

        void OperaShell(Transform s, float k, float top, float wing, float wallX, float backZ, float hallZ, float front)
        {
            float low = OperaPit - 2f;
            float high = top + 0.2f;
            float stageWall = wing + 5f * k;
            float stageBack = backZ + 5f * k;
            // Past the walls' top into the roof, past their foot under the floors: no two planes the same.
            OSpan(s, "WallBack", -wallX - 1f, wallX + 1f, low, high, hallZ - 1f, hallZ, OperaDarkRed);
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * wallX, b = side * (wallX + 1f);
                OSpan(s, "WallSide", Mathf.Min(a, b), Mathf.Max(a, b), low, high, hallZ, front, OperaDarkRed);
                float c = side * stageWall, d = side * (stageWall + 1f);
                OSpan(s, "StageWall", Mathf.Min(c, d), Mathf.Max(c, d), low, high, front, stageBack, OperaBlack);
            }
            OSpan(s, "StageBack", -stageWall - 1f, stageWall + 1f, low, high, stageBack, stageBack + 1f, OperaBlack);
            OSpan(s, "Roof", -wallX - 2f, wallX + 2f, top, top + 1f, hallZ - 2f, stageBack + 2f, OperaBlack);
            // The carpet of the house; the floor under the stage a little lower.
            OSpan(s, "Carpet", -wallX, wallX, OperaPit - 0.5f, OperaPit, hallZ, front, OperaCarpet);
            OSpan(s, "StagePit", -stageWall, stageWall, OperaPit - 0.9f, OperaPit - 0.4f, front, stageBack, OperaBlack);
        }

        void OperaCurtains(Transform s, float k, float top, float wing, float backZ, float front)
        {
            float height = top - OperaPit;
            float y = (top + OperaPit) * 0.5f;
            // The model's front is its local +z. The back curtain faces the audience (-z).
            OProp(s, "CurtainBack", OAt(0f, y, backZ), new Vector3(2f * (wing + 3f * k), height, 6f * k), Color.red,
                Quaternion.Euler(0f, 180f, 0f), "SpleefOperaCurtain");
            float length = backZ - front;
            foreach (float side in new[] { -1f, 1f })
                OProp(s, "CurtainWing", OAt(side * wing, y, front + length * 0.5f), new Vector3(length, height, 6f * k), Color.red,
                    Quaternion.Euler(0f, -90f * side, 0f), "SpleefOperaCurtain");
            // The proscenium astride the stage's front edge: its opening is 110 of its 130 half width.
            OProp(s, "Proscenium", OAt(0f, y, front), new Vector3(260f * k, height, 11.2f * k), OperaGold, null, "SpleefOperaArch");
        }

        void OperaBalconies(Transform s, float k, float wallX, float hallZ, float front)
        {
            float tierHeight = 12f * k, depth = 8f * k;
            const float Gap = 0.05f;
            float sideFrom = hallZ + depth + Gap, sideTo = front - 5.6f * k - 1f;
            float sideLength = sideTo - sideFrom;
            int sideBays = Mathf.Max(1, Mathf.CeilToInt(sideLength / (40f * k)));
            int backBays = Mathf.Max(1, Mathf.CeilToInt(2f * wallX / (40f * k)));
            foreach (float tier in new[] { 8f, 24f, 40f, 56f })
            {
                float y = tier * k + tierHeight * 0.5f;
                for (int n = 0; n < sideBays; n++)
                {
                    float z = sideFrom + (n + 0.5f) * sideLength / sideBays;
                    foreach (float side in new[] { -1f, 1f })
                        OProp(s, "Balcony", OAt(side * (wallX - Gap - depth * 0.5f), y, z), new Vector3(sideLength / sideBays, tierHeight, depth), OperaGold,
                            Quaternion.Euler(0f, -90f * side, 0f), "SpleefOperaBalcony");
                }
                for (int n = 0; n < backBays; n++)
                {
                    float x = -wallX + (n + 0.5f) * 2f * wallX / backBays;
                    OProp(s, "Balcony", OAt(x, y, hallZ + Gap + depth * 0.5f), new Vector3(2f * wallX / backBays, tierHeight, depth), OperaGold, null,
                        "SpleefOperaBalcony");
                }
            }
        }

        void OperaStalls(Transform s, float k, float runway, float wallX, float hallZ, float tip, float front)
        {
            float height = 8f * k;
            float y = OperaPit + 0.005f + height * 0.5f;
            float aisle = 4f * k;
            float rearZ = hallZ + 10f * k;
            void Block(float x0, float x1, float z0, float z1)
            {
                int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / (60f * k)));
                int nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / (29.5f * k)));
                for (int a = 0; a < nx; a++)
                    for (int b = 0; b < nz; b++)
                    {
                        float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
                        OProp(s, "Seats", OAt(x0 + (a + 0.5f) * w, y, z0 + (b + 0.5f) * d), new Vector3(w - aisle * 0.5f, height, d - aisle * 0.25f), OperaCarpet, null,
                            "SpleefOperaSeats");
                    }
            }
            Block(runway + aisle, wallX - 10f * k, rearZ, front - aisle);
            Block(-wallX + 10f * k, -runway - aisle, rearZ, front - aisle);
            Block(-runway - aisle * 0.5f, runway + aisle * 0.5f, rearZ, tip - aisle);
        }

        // ---------------- Under the boards, the edge's fascia, the footlights ----------------

        void OperaUnderStage(Transform s, float k, float wing, float backZ, float front, float tip, float runway)
        {
            const float Foot = OperaPit - 0.4f, Head = -1.4f;
            float step = 24f * k;
            for (float x = -Half + step * 0.5f; x < Half; x += step)
                for (float z = front + step * 0.5f; z < Half; z += step)
                    OSpan(s, "Post", x - 0.4f, x + 0.4f, Foot, Head, z - 0.4f, z + 0.4f, OperaWood);
            for (float x = -runway + step * 0.5f; x < runway; x += step)
                for (float z = tip + step * 0.5f; z < front; z += step)
                    OSpan(s, "Post", x - 0.4f, x + 0.4f, OperaPit, Head, z - 0.4f, z + 0.4f, OperaWood);

            // The fascia: the walls under the stage's front edge and the runway's sides and tip.
            const float In = 0.12f, Out = 0.4f, FasciaTop = -0.3f; // its top inside the ledge, its inside just behind the ledge's
            OSpan(s, "Fascia", -Half, -runway - Out, OperaPit, FasciaTop, front - Out, front - In, OperaDarkRed);
            OSpan(s, "Fascia", runway + Out, Half, OperaPit, FasciaTop, front - Out, front - In, OperaDarkRed);
            OSpan(s, "Fascia", -runway - Out, -runway - In, OperaPit, FasciaTop, tip - In, front - In, OperaDarkRed);
            OSpan(s, "Fascia", runway + In, runway + Out, OperaPit, FasciaTop, tip - In, front - In, OperaDarkRed);
            OSpan(s, "Fascia", -runway - Out, runway + Out, OperaPit, FasciaTop, tip - Out, tip - In, OperaDarkRed);
            // Its gold band, a little proud, a metre under the boards.
            const float BandOut = 0.46f, Band0 = -1.5f, Band1 = -0.95f;
            OSpan(s, "FasciaBand", -Half, -runway - BandOut, Band0, Band1, front - BandOut, front - Out, OperaGold);
            OSpan(s, "FasciaBand", runway + BandOut, Half, Band0, Band1, front - BandOut, front - Out, OperaGold);
            OSpan(s, "FasciaBand", -runway - BandOut, -runway - Out, Band0, Band1, tip - Out, front - BandOut, OperaGold);
            OSpan(s, "FasciaBand", runway + Out, runway + BandOut, Band0, Band1, tip - Out, front - BandOut, OperaGold);
            OSpan(s, "FasciaBand", -runway - BandOut, runway + BandOut, Band0, Band1, tip - BandOut, tip - Out, OperaGold);
        }

        void OperaFootlights(Transform s, float front, float tip, float runway)
        {
            const float In = 0.1f, Reach = 1.1f, Low = -0.35f, Top = -0.1f;
            // The ledge the lights stand on: along the stage's front either side, along the runway's sides and round its tip.
            OSpan(s, "Ledge", -Half, -runway - Reach - 0.05f, Low, Top, front - Reach, front - In, OperaGold);
            OSpan(s, "Ledge", runway + Reach + 0.05f, Half, Low, Top, front - Reach, front - In, OperaGold);
            OSpan(s, "Ledge", -runway - Reach, -runway - In, Low, Top, tip, front - In, OperaGold);
            OSpan(s, "Ledge", runway + In, runway + Reach, Low, Top, tip, front - In, OperaGold);
            OSpan(s, "Ledge", -runway - Reach, runway + Reach, Low, Top, tip - Reach, tip - In, OperaGold);

            // Each light's front is its local +z, towards the boards; no bottom face, 5 mm over the ledge.
            float y = Top + 0.005f + 0.35f;
            var size = new Vector3(1.6f, 0.7f, 0.7f);
            const float Set = 0.6f;
            void Lamp(float x, float z, float yaw) =>
                OProp(s, "Footlight", OAt(x, y, z), size, OperaGold, Quaternion.Euler(0f, yaw, 0f), "SpleefOperaFootlight");
            for (float x = runway + cellSize * 0.5f; x < Half; x += cellSize)
            {
                Lamp(x, front - Set, 0f);
                Lamp(-x, front - Set, 0f);
            }
            for (float z = tip + cellSize * 0.5f; z < front; z += cellSize)
            {
                Lamp(runway + Set, z, -90f);
                Lamp(-runway - Set, z, 90f);
            }
            for (float x = -runway + cellSize * 0.5f; x < runway; x += cellSize)
                Lamp(x, tip - Set, 0f);
        }

        // ---------------- What stops a car ----------------

        void OperaStops(Transform s, float top, float wing, float wallX, float backZ, float hallZ, float front)
        {
            const float Thick = 2f;
            float low = -fallDepth - 4f;
            OSolid(s, -wallX - Thick, wallX + Thick, low, top, backZ - 2f - Thick, backZ - 2f);
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (wing - 2f), b = side * (wing - 2f + Thick);
                OSolid(s, Mathf.Min(a, b), Mathf.Max(a, b), low, top, front - 3f, backZ - 2f);
                float c = side * wallX, d = side * (wallX + Thick);
                OSolid(s, Mathf.Min(c, d), Mathf.Max(c, d), low, top, hallZ - Thick, front);
                // The pier, from the side curtain to the hall's wall.
                OSolid(s, Mathf.Min(a, d), Mathf.Max(a, d), low, top, front - 3f, front - 1f);
            }
            OSolid(s, -wallX - Thick, wallX + Thick, low, top, hallZ - Thick, hallZ);
        }
    }
}
