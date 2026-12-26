using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;

namespace CarParty.Modes
{
    public partial class SpleefMode
    {
        // labels the host puts on a cannon patch's warning cells: a plain target, the low corner of a 2x2 patch, a patch of one
        public const int ShipTargetLabel = 2, ShipPatch2Label = 3, ShipPatch1Label = 4;
        /// <summary>Seconds a cannonball is in the air: it leaves the gun this long before its patch's deadline and lands on it</summary>
        public const float ShipCannonFlight = 3f;

        /// <summary>Korsan Gemisi: a galleon's deck; an enemy ship's volleys take patches. Balls and shadows: <see cref="SpleefShipRig"/></summary>
        sealed class PirateShipMap : Map
        {
            const float CannonFirst = 15f, CannonEvery = 12f, CannonStagger = 0.35f;
            const float BigPatchShare = 0.75f;
            const int CannonMinimumCells = 12, CannonSmallFloor = 45, CannonBigPatchCells = 70;

            // measures of the models (ArtSource/Maps/_build/SpleefPirateShip.py), made for the biggest floor
            const float ModelHalf = 100f, ModelWater = 30f, ModelStayLength = 260f;
            const float QuarterDeck = 14f, TopYard = 124f, Castles = 170f;
            const float ForeMast = 62f, MainMast = -55f, MizzenMast = -118f, MastRound = 2.7f;
            // along a side, as shares of the floor's half: the bulwark stands here, between them the deck is open to the sea
            static readonly Vector2[] Rails = { new(-1f, -0.78f), new(-0.56f, -0.34f), new(-0.1f, 0.1f), new(0.34f, 0.56f), new(0.78f, 1f) };
            const float RailTop = 2.2f, SideThick = 2.4f, SideDeep = 12f;
            const int EnemyGuns = 8;
            const float EnemyGunOut = 21f, EnemyGunHeight = 10f, EnemyGunFirst = -35f, EnemyGunStep = 10f;
            const float EnemyOff = 250f, EnemyYaw = -10f;

            const float DressShare = 0.09f;
            const int Waves = 46;

            static readonly Color PlankA = new(0.69f, 0.48f, 0.27f), PlankB = new(0.77f, 0.55f, 0.33f);
            static readonly Color Rope = new(0.71f, 0.65f, 0.52f);
            static readonly Color HoldWood = new(0.2f, 0.15f, 0.11f);
            static readonly Color Sea = new(0.05f, 0.38f, 0.5f);
            static readonly Color Sky = new(0.3f, 0.56f, 0.86f);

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

            // half the deck's width by how far along the ship (both as shares of the floor's half): widest a little aft, drawn in to the bow
            static float Beam(float along) => along > -0.1f
                ? 0.605f * (1f - 0.36f * Mathf.Pow((along + 0.1f) / 1.1f, 2.4f))
                : 0.605f * (1f - 0.22f * Mathf.Pow((-0.1f - along) / 0.9f, 2f));

            public override System.Func<Vector3, bool> Stands
            {
                get
                {
                    float half = Mode.Half;
                    return p => Mathf.Abs(p.x) <= Beam(Mathf.Clamp(p.z / half, -1f, 1f)) * half;
                }
            }

            public override int Split => 9;
            public override string Ground => "Wood";
            public override Color CellColor(int x, int z) => Mode.Hash(x, z) < 0.5f ? PlankA : PlankB;
            // planks run along the ship; half the cells end for end
            // planks run on from block to block
            public override float CellTurn(int x, int z) => 0f;
            // a ship is narrow: longer than the other maps' floors for as many cars
            public override FloorPlan Layout => Mode.ShipSquares;
            public override string TipKey => "mode.spleef.tip.ship";
            public override Color DustColor => new(0.72f, 0.58f, 0.4f, 0.5f);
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

            public override void DressCell(Transform props, Vector3 top, int x, int z)
            {
                float pick = Mode.Hash(x * 3 + 11, z * 5 + 7);
                if (pick >= DressShare) return;
                bool coil = pick < DressShare * 0.55f;
                // in a corner
                float corner = Mode.cellSize * 0.5f - 1.25f;
                int quarter = (int)(Mode.Hash(z + 31, x + 17) * 4f);
                Vector3 size = coil ? new Vector3(1.6f, 0.24f, 1.6f) : new Vector3(1.8f, 0.1f, 1.8f);
                Vector3 at = top + new Vector3((quarter & 1) == 0 ? -corner : corner,
                    size.y * 0.5f + 0.004f, (quarter & 2) == 0 ? -corner : corner);
                var prop = Mode.Prop(props, coil ? "RopeCoil" : "Hatch", at, size, coil ? Rope : HoldWood,
                    Quaternion.Euler(0f, 90f * quarter, 0f), coil ? "SpleefShipRope" : "SpleefShipHatch", false);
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
                float half = Mode.Half, k = Plan, v = Rise;
                float water = ModelWater * v;
                var wood = Wood;

                Part(s, "SpleefShipGalleon", c, 0f, new Vector3(k, v, k), look: wood);
                Solids(s, half, k, v);

                // sails bellied towards the bow; no shadows from them across the deck
                Part(s, "SpleefShipMast", c + new Vector3(0f, 0f, ForeMast * k), 0f, Vector3.one * v, false, wood);
                Part(s, "SpleefShipMast", c + new Vector3(0f, 0f, MainMast * k), 0f, Vector3.one * v, false, wood);
                Part(s, "SpleefShipMast", c + new Vector3(0f, QuarterDeck * v, MizzenMast * k), 0f, Vector3.one * (v * 0.68f), false, wood);
                var stay = new Vector3(1f, v, (ForeMast - MainMast) * k / ModelStayLength);
                foreach (float x in new[] { -30f * v, 0f, 30f * v })
                    Part(s, "SpleefShipStay", c + new Vector3(x, TopYard * v, MainMast * k), 0f, stay, false, wood);

                // the hold seen through the holes
                float hold = 33f * v;
                int heaps = 5 + Mode.ArenaSide / 3;
                for (int i = 0; i < heaps; i++)
                {
                    float z = (Mode.Hash(91, i) - 0.5f) * 1.5f * half, x = (Mode.Hash(i, 91) - 0.5f) * 1.6f * (Beam(z / half) * half - 12f);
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

                // a clear trade-wind day, the sun half way down behind the enemy
                Mode.Air(new Vector3(38f, -112f, 0f), new Color(1f, 0.92f, 0.76f), 1.5f, new Color(0.72f, 0.85f, 0.94f), 0.0005f,
                    Sky, new Color(0.5f, 0.64f, 0.84f), new Color(0.74f, 0.76f, 0.74f), new Color(0.34f, 0.32f, 0.3f), 1f);
                Mode.root.GetComponentInChildren<Fx.DriftAtmosphere>().MistAt(c.y - water);
            }

            // what the ship is to a car: her sides under the deck's edge, the bulwarks, the castles' walls and the masts
            void Solids(Transform parent, float half, float k, float v)
            {
                var hold = new GameObject("ShipSolids").transform;
                hold.SetParent(parent, false);
                hold.position = Mode.center;
                const int steps = 24;
                for (int i = 0; i < steps; i++) Side(-1f + 2f * i / steps, -1f + 2f * (i + 1) / steps, -SideDeep, -0.3f);
                foreach (var rail in Rails)
                    for (int i = 0; i < 3; i++)
                        Side(Mathf.Lerp(rail.x, rail.y, i / 3f), Mathf.Lerp(rail.x, rail.y, (i + 1) / 3f), -0.4f, RailTop * v);

                // taller than their decks: nobody waits the round out up there
                float fore = Beam(1f) * half + 3f, aft = Beam(-1f) * half + 3f, deep = (Castles - ModelHalf) * k, tall = 60f;
                Block("Forecastle", new Vector3(0f, tall * 0.5f - SideDeep, half + deep * 0.5f), new Vector3(2f * fore, tall, deep), Quaternion.identity);
                Block("Sterncastle", new Vector3(0f, tall * 0.5f - SideDeep, -half - deep * 0.5f), new Vector3(2f * aft, tall, deep), Quaternion.identity);
                foreach (float z in new[] { ForeMast, MainMast })
                {
                    var mast = new GameObject("MastSolid");
                    mast.transform.SetParent(hold, false);
                    mast.transform.localPosition = new Vector3(0f, 12f, z * k);
                    var round = mast.AddComponent<CapsuleCollider>();
                    round.radius = MastRound * v;
                    round.height = 52f;
                }

                void Side(float from, float to, float low, float high)
                {
                    var a = new Vector2(Beam(from) * half, from * half);
                    var b = new Vector2(Beam(to) * half, to * half);
                    Vector2 run = b - a, middle = (a + b) * 0.5f;
                    foreach (int s in new[] { -1, 1 })
                    {
                        var turn = Quaternion.LookRotation(new Vector3(s * run.x, 0f, run.y));
                        Block("ShipSide", new Vector3(s * middle.x, (low + high) * 0.5f, middle.y) + turn * Vector3.right * (s * (SideThick * 0.5f + 0.3f)),
                            new Vector3(SideThick, high - low, run.magnitude + 0.4f), turn);
                    }
                }

                void Block(string name, Vector3 at, Vector3 size, Quaternion turn)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(hold, false);
                    go.transform.localPosition = at;
                    go.transform.localRotation = turn;
                    go.AddComponent<BoxCollider>().size = size;
                }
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
                    int size = solid >= CannonBigPatchCells && Random.value < BigPatchShare ? 2 : 1;
                    if (!Pick(size, taken.Count == 0, out int x, out int z))
                    {
                        size = 1;
                        if (!Pick(size, taken.Count == 0, out x, out z)) break;
                    }
                    // each ball a little after the last: the patch's deadline is its landing
                    float warning = ShipCannonFlight + taken.Count * CannonStagger;
                    int anchor = Mode.CellIndex(x, z);
                    for (int dz = 0; dz < size; dz++)
                        for (int dx = 0; dx < size; dx++)
                        {
                            int i = Mode.CellIndex(x + dx, z + dz);
                            Mode.CrumbleCell(i, warning);
                            if (PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Warning) continue;
                            int label = i != anchor ? ShipTargetLabel : size == 2 ? ShipPatch2Label : ShipPatch1Label;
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
