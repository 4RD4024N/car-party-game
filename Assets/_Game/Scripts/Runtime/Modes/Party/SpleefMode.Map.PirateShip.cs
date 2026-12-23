using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        // labels the host puts on a cannon patch's warning cells: a plain target, the low corner of a 2x2 patch, the middle of a 3x3
        public const int ShipTargetLabel = 2, ShipPatch2Label = 3, ShipPatch3Label = 4;
        /// <summary>Seconds a cannonball is in the air: it leaves the gun this long before its patch's deadline and lands on it</summary>
        public const float ShipCannonFlight = 3f;

        /// <summary>Korsan Gemisi: a galleon's deck; an enemy ship's volleys take patches. Balls and shadows: <see cref="SpleefShipRig"/></summary>
        sealed class PirateShipMap : Map
        {
            const float CannonFirst = 15f, CannonEvery = 12f, CannonStagger = 0.35f;
            const int CannonMinimumCells = 14, CannonSmallFloor = 60, CannonBigPatchCells = 110;

            // measures of the models (ArtSource/Maps/_build/SpleefPirateShip.py), made for the biggest floor
            const float ModelHalf = 100f, ModelWater = 46f, ModelHullLength = 16f, ModelStayLength = 260f;
            const float CastleDeck = 14f, PoopDeck = 26f, TopYard = 124f;
            const int EnemyGuns = 8;
            const float EnemyGunOut = 21f, EnemyGunHeight = 10f, EnemyGunFirst = -35f, EnemyGunStep = 10f;
            const float EnemyOff = 250f, EnemyYaw = -10f;

            const float DressShare = 0.09f;
            const int Waves = 46;

            static readonly Color PlankA = new(0.69f, 0.48f, 0.27f), PlankB = new(0.77f, 0.55f, 0.33f);
            static readonly Color Rope = new(0.71f, 0.65f, 0.52f);
            static readonly Color HoldWood = new(0.2f, 0.15f, 0.11f);
            static readonly Color Sea = new(0.07f, 0.26f, 0.42f);
            static readonly Color Sky = new(0.3f, 0.42f, 0.68f);

            // the map's own shaders (Resources/Shaders/SpleefShip*); without them the palette look stays
            const string DeckShader = "CarParty/Spleef Ship Deck", WoodShader = "CarParty/Spleef Ship Wood";
            const string RopeShader = "CarParty/Spleef Ship Rope", SeaShader = "CarParty/Spleef Ship Sea";

            int volleys;
            SpleefShipRig rig;
            readonly List<int> spots = new();
            readonly List<Vector2Int> taken = new();

            // plan scale with the floor's width; heights and masts shrink less so a small deck still has a tall ship round it
            float Plan => Mode.Half / ModelHalf;
            float Rise => Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(0.52f, 1f, Plan));
            float MastSize => Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(0.52f, 1f, Plan));

            public override string CellArt => "SpleefShipCell";
            public override string Ground => "Wood";
            public override Color CellColor(int x, int z) => Mode.Hash(x, z) < 0.5f ? PlankA : PlankB;
            // planks run along the ship; half the cells end for end
            public override Quaternion CellTurn(int x, int z) => Quaternion.Euler(0f, Mode.Hash(z, x) < 0.5f ? 180f : 0f, 0f);
            public override string TipKey => "mode.spleef.tip.ship";
            public override Material CellLook
            {
                get
                {
                    var look = Look(DeckShader, "SpleefShipDeck");
                    // nearer the hull's brown than the orange of new boards
                    if (look) look.SetColor("_BaseColor", new Color(0.78f, 0.8f, 0.86f));
                    return look;
                }
            }
            static Material Wood => Look(WoodShader, "SpleefShipWood");

            public override void DressCell(GameObject cell, int x, int z)
            {
                float pick = Mode.Hash(x * 3 + 11, z * 5 + 7);
                if (pick >= DressShare) return;
                bool coil = pick < DressShare * 0.55f;
                // in a corner
                float corner = Mode.cellSize * 0.5f - 1.25f;
                int quarter = (int)(Mode.Hash(z + 31, x + 17) * 4f);
                Vector3 size = coil ? new Vector3(1.6f, 0.24f, 1.6f) : new Vector3(1.8f, 0.1f, 1.8f);
                Vector3 at = cell.transform.position + new Vector3((quarter & 1) == 0 ? -corner : corner,
                    Mode.cellThickness * 0.5f + size.y * 0.5f + 0.004f, (quarter & 2) == 0 ? -corner : corner);
                var prop = Mode.Prop(cell.transform, coil ? "RopeCoil" : "Hatch", at, size, coil ? Rope : HoldWood,
                    Quaternion.Euler(0f, 90f * quarter, 0f), coil ? "SpleefShipRope" : "SpleefShipHatch", false);
                Vector3 parent = cell.transform.localScale;
                prop.transform.localScale = new Vector3(size.x / parent.x, size.y / parent.y, size.z / parent.z);
                Wear(prop, coil ? Look(RopeShader, "SpleefShipRope") : Wood);
            }

            // a model at its own size times scale (x, height, length), its origin at the point; look, if any, in place of the palette
            GameObject Part(Transform parent, string key, Vector3 at, float yaw, Vector3 scale, bool shadows = true, Material look = null)
            {
                var go = ArenaKit.Place(parent, key, at, Quaternion.Euler(0f, yaw, 0f));
                if (!go) return null;
                go.transform.localScale = scale;
                Wear(go, look);
                if (!shadows)
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }

            public override void BuildScenery()
            {
                var s = Mode.Scenery("PirateShip");
                Vector3 c = Mode.center;
                float half = Mode.Half, k = Plan, v = Rise, m = MastSize;
                float water = ModelWater * v;
                var wood = Wood;

                int runs = (Mode.ArenaSide + 1) / 2;
                float run = 2f * half / runs;
                var side = new Vector3(k, v, run / ModelHullLength);
                for (int i = 0; i < runs; i++)
                {
                    float z = -half + (i + 0.5f) * run;
                    Part(s, "SpleefShipHull", c + new Vector3(half, 0f, z), 0f, side, look: wood);
                    Part(s, "SpleefShipHull", c + new Vector3(-half, 0f, z), 180f, side, look: wood);
                }
                var castle = new Vector3(k, v, k);
                Part(s, "SpleefShipBow", c + Vector3.forward * half, 0f, castle, look: wood);
                Part(s, "SpleefShipStern", c + Vector3.back * half, 180f, castle, look: wood);

                // masts stand on the castles, sails bellied towards the bow; no shadows from them across the deck
                float foreZ = half + 42f * k, mainZ = -(half + 24f * k), mizzenZ = -(half + 74f * k);
                Part(s, "SpleefShipMast", c + new Vector3(0f, CastleDeck * v, foreZ), 0f, Vector3.one * m, false, wood);
                Part(s, "SpleefShipMast", c + new Vector3(0f, CastleDeck * v, mainZ), 0f, Vector3.one * m, false, wood);
                Part(s, "SpleefShipMast", c + new Vector3(0f, PoopDeck * v, mizzenZ), 0f, Vector3.one * (m * 0.68f), false, wood);
                var stay = new Vector3(1f, m, (foreZ - mainZ) / ModelStayLength);
                foreach (float x in new[] { -30f * m, 0f, 30f * m })
                    Part(s, "SpleefShipStay", c + new Vector3(x, CastleDeck * v + TopYard * m, mainZ), 0f, stay, false, wood);

                // the hold seen through the holes
                float hold = water - 3f;
                Mode.Prop(s, "HoldFloor", c + Vector3.down * (hold + 0.5f), new Vector3(2f * half, 1f, 2f * half), HoldWood, shadows: false);
                int heaps = 5 + Mode.ArenaSide / 3;
                for (int i = 0; i < heaps; i++)
                {
                    float x = (Mode.Hash(i, 91) - 0.5f) * 2f * (half - 14f), z = (Mode.Hash(91, i) - 0.5f) * 2f * (half - 14f);
                    Part(s, "SpleefShipCargo", c + new Vector3(x, -hold, z), 90f * (int)(Mode.Hash(i + 3, 17) * 4f),
                        Vector3.one * Mathf.Lerp(1.2f, 2.2f, Mode.Hash(i, i + 5)), false, wood);
                }

                Mode.Sheet(s, "Sea", water + 0.25f, 3000f, Sea, 1f);
                WearSea(s.Find("Sea"));
                for (int i = 0; i < Waves; i++)
                {
                    float angle = Mode.Hash(i, 53) * Mathf.PI * 2f, reach = Mathf.Lerp(half + 140f, 950f, Mode.Hash(53, i));
                    var at = new Vector3(Mathf.Cos(angle) * reach, -water, Mathf.Sin(angle) * reach);
                    if (Mathf.Abs(at.x) < half + 30f && Mathf.Abs(at.z) < half + 200f * k) continue;
                    float size = Mathf.Lerp(0.8f, 1.8f, Mode.Hash(i + 7, i));
                    Part(s, "SpleefShipWave", c + at, Mathf.Lerp(-25f, 25f, Mode.Hash(i, i + 29)), new Vector3(size, size * 0.8f, size), false);
                }
                Part(s, "SpleefShipIsland", c + new Vector3(-640f, -water, 330f), 40f, Vector3.one * 1.4f, false);
                Part(s, "SpleefShipIsland", c + new Vector3(-360f, -water, -720f), 200f, Vector3.one * 0.9f, false);
                Part(s, "SpleefShipIsland", c + new Vector3(560f, -water, 690f), 115f, new Vector3(1.1f, 0.8f, 1.1f), false);

                // the enemy lies off the starboard side, broadside on
                Vector3 enemyAt = c + new Vector3(half + EnemyOff, -water, 20f * k);
                var enemyTurn = Quaternion.Euler(0f, EnemyYaw, 0f);
                var enemy = Part(s, "SpleefShipEnemy", enemyAt, EnemyYaw, Vector3.one, false, wood);
                var muzzles = new Vector3[EnemyGuns];
                for (int i = 0; i < EnemyGuns; i++)
                    muzzles[i] = enemyAt + enemyTurn * new Vector3(-EnemyGunOut, EnemyGunHeight, EnemyGunFirst + EnemyGunStep * i);
                rig = new GameObject("ShipRig").AddComponent<SpleefShipRig>();
                rig.transform.SetParent(s, false);
                rig.Build(Mode, Mode.cellSize, muzzles, enemyTurn * Vector3.left, enemy ? enemy.transform : null);

                // late afternoon, the sun low behind the enemy
                Mode.Air(new Vector3(24f, -112f, 0f), new Color(1f, 0.8f, 0.56f), 1.45f, new Color(0.93f, 0.77f, 0.6f), 0.0007f,
                    Sky, new Color(0.44f, 0.5f, 0.66f), new Color(0.8f, 0.66f, 0.52f), new Color(0.26f, 0.23f, 0.24f), 1f);
            }

            // the sea sheet's flat glow swapped for the map's own water, in the map's sea and sky colours
            static void WearSea(Transform sheet)
            {
                var look = Look(SeaShader, "SpleefShipSea");
                var r = sheet ? sheet.GetComponent<Renderer>() : null;
                if (!look || !r) return;
                look.SetColor("_BaseColor", Sea);
                look.SetColor("_SkyColor", Sky);
                look.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
                r.sharedMaterial = look;
            }

            public override void Dispose() => rig = null;

            public override void ServerBeginRound(PartyModeNet net) => volleys = 0;

            // a volley every CannonEvery seconds of the round clock from CannonFirst on
            public override void ServerTick(PartyModeNet net, double now)
            {
                float elapsed = Mode.Elapsed;
                int due = elapsed < CannonFirst ? 0 : 1 + Mathf.FloorToInt((elapsed - CannonFirst) / CannonEvery);
                if (volleys >= due) return;
                volleys = due;
                Fire(net);
            }

            void Fire(PartyModeNet net)
            {
                int side = Mode.ArenaSide, solid = 0;
                for (int i = 0; i < side * side; i++)
                    if (Mode.CellSolid(i)) solid++;
                if (solid < CannonMinimumCells) return;
                int shots = solid < CannonSmallFloor ? 2 : Mathf.Min(4, Random.Range(2, 4) + (side - 13) / 8);
                taken.Clear();
                for (int n = 0; n < shots; n++)
                {
                    int size = solid >= CannonBigPatchCells && Random.value < 0.5f ? 3 : 2;
                    if (!Pick(size, taken.Count == 0, out int x, out int z))
                    {
                        size = 2;
                        if (!Pick(size, taken.Count == 0, out x, out z)) break;
                    }
                    // each ball a little after the last: the patch's deadline is its landing
                    float warning = ShipCannonFlight + taken.Count * CannonStagger;
                    int anchor = size == 3 ? Mode.CellIndex(x + 1, z + 1) : Mode.CellIndex(x, z);
                    for (int dz = 0; dz < size; dz++)
                        for (int dx = 0; dx < size; dx++)
                        {
                            int i = Mode.CellIndex(x + dx, z + dz);
                            Mode.CrumbleCell(i, warning);
                            if (PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Warning) continue;
                            int label = i != anchor ? ShipTargetLabel : size == 3 ? ShipPatch3Label : ShipPatch2Label;
                            net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Warning, label));
                        }
                    taken.Add(new Vector2Int(2 * x + size, 2 * z + size));
                }
                Debug.Log($"[CarParty] Spleef Ship: volley of {taken.Count} at {Mode.Elapsed:0}s");
            }

            // low corner of a whole size x size patch of solid cells, well away from the volley's other patches; the first one by a car if it can be
            bool Pick(int size, bool byCar, out int x, out int z)
            {
                int side = Mode.ArenaSide, apart = Mathf.Max(4, side / 3);
                Gather(size, byCar, apart);
                if (spots.Count == 0 && byCar) Gather(size, false, apart);
                if (spots.Count == 0) Gather(size, false, 3);
                x = z = 0;
                if (spots.Count == 0) return false;
                int spot = spots[Random.Range(0, spots.Count)];
                x = spot % side;
                z = spot / side;
                return true;
            }

            void Gather(int size, bool byCar, int apart)
            {
                int side = Mode.ArenaSide;
                spots.Clear();
                for (int z = 0; z + size <= side; z++)
                    for (int x = 0; x + size <= side; x++)
                        if (Whole(x, z, size) && Apart(x, z, size, apart) && (!byCar || ByCar(x, z, size))) spots.Add(z * side + x);
            }

            bool Whole(int x, int z, int size)
            {
                for (int dz = 0; dz < size; dz++)
                    for (int dx = 0; dx < size; dx++)
                        if (!Mode.CellSolid(Mode.CellIndex(x + dx, z + dz))) return false;
                return true;
            }

            // patch middles in half cells
            bool Apart(int x, int z, int size, int apart)
            {
                foreach (var t in taken)
                    if (Mathf.Max(Mathf.Abs(2 * x + size - t.x), Mathf.Abs(2 * z + size - t.y)) < 2 * apart) return false;
                return true;
            }

            bool ByCar(int x, int z, int size)
            {
                foreach (var p in Mode.alive)
                {
                    if (!p) continue;
                    int cell = Mode.CellAt(p.transform.position);
                    if (cell < 0) continue;
                    int cx = cell % Mode.ArenaSide, cz = cell / Mode.ArenaSide;
                    if (cx >= x - 2 && cx < x + size + 2 && cz >= z - 2 && cz < z + size + 2) return true;
                }
                return false;
            }

            public override bool CenterText(double now, out HudText main, out HudText sub)
            {
                float left = rig ? rig.VolleyLeft : 0f;
                bool incoming = left > 0f;
                main = incoming ? new HudText("hud.spleef.cannon") : default;
                sub = incoming ? new HudText("hud.spleef.cannon.sub", Mathf.Ceil(left)) : default;
                return incoming;
            }
        }
    }
}
