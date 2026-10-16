using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Minecraft spleef with cars: a floor of at least 25×25 cells hanging in the sky, each cell two car lengths
    /// across. A cell a car has driven off crumbles (it flashes) and is gone two seconds later; one a car sits on too
    /// long goes the same way. Fall through and you are out; the last car on the floor scores.
    /// The host decides the cells (<see cref="PartyModeNet"/>), every machine draws them and takes the gone ones out
    /// of its physics.
    /// </summary>
    public class SpleefMode : GameMode
    {
        [Header("Floor")]
        [SerializeField] Vector3 center = new(-500f, 300f, 400f);
        [SerializeField, Min(25)] int cellsPerSide = 25;
        [Tooltip("Two car lengths (a car is about 4 m).")]
        [SerializeField] float cellSize = 8f;
        [SerializeField] float cellThickness = 1f;

        [Header("Rules")]
        [Tooltip("Seconds from a car leaving a cell until the cell is gone.")]
        [SerializeField] float crumbleTime = 2f;
        [Tooltip("A car parked on one cell this long crumbles it too.")]
        [SerializeField] float campTime = 3f;
        [SerializeField] float fallDepth = 8f;

        static readonly Color SolidA = new(0.36f, 0.78f, 0.95f);
        static readonly Color SolidB = new(0.30f, 0.66f, 0.90f);
        static readonly Color WarnColor = new(1f, 0.35f, 0.12f);

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, int> standingOn = new();
        readonly Dictionary<NetworkPlayer, float> standingSince = new();
        readonly Dictionary<int, float> crumbleAt = new();
        readonly Dictionary<NetworkPlayer, Vector3> botTarget = new();
        readonly Dictionary<NetworkPlayer, float> botRethink = new();
        int startingPlayers;

        Transform root;
        GameObject[] cellObjects;
        Renderer[] cellRenderers;
        Material[] cellMaterials;
        byte[] shown;

        public override string DisplayName => "ÇÖKEN ZEMİN";
        public override string Instructions => "Geçtiğin kareler 2 saniyede çöküyor! Durma, düşme, son kalan kazanır.";
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);
        public override string Status => $"Ayakta: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        float Half => cellsPerSide * cellSize * 0.5f;
        int CellCount => cellsPerSide * cellsPerSide;

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildFloor();

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            cellObjects = null; // Update waits for a floor again
        }

        // ================= Floor (every machine) =================

        void BuildFloor()
        {
            root = ArenaKit.Root("SpleefArena");
            cellObjects = new GameObject[CellCount];
            cellRenderers = new Renderer[CellCount];
            cellMaterials = new Material[CellCount];
            shown = new byte[CellCount];
            for (int z = 0; z < cellsPerSide; z++)
            for (int x = 0; x < cellsPerSide; x++)
            {
                int i = z * cellsPerSide + x;
                var cell = ArenaKit.Box(root, $"Cell_{x}_{z}", CellCenter(i) - Vector3.up * cellThickness * 0.5f,
                    new Vector3(cellSize - 0.08f, cellThickness, cellSize - 0.08f), (x + z) % 2 == 0 ? SolidA : SolidB, art: "SpleefCell");
                cellObjects[i] = cell;
                cellRenderers[i] = ArenaKit.Look(cell);
                cellMaterials[i] = cellRenderers[i].sharedMaterial;
            }
            // A rim far below so the fall is seen against something (no collider).
            ArenaKit.Box(root, "Abyss", center - Vector3.up * 60f, new Vector3(Half * 3f, 1f, Half * 3f), new Color(0.08f, 0.1f, 0.18f), collider: false);
        }

        public Vector3 CellCenter(int index)
        {
            int x = index % cellsPerSide, z = index / cellsPerSide;
            return center + new Vector3((x + 0.5f) * cellSize - Half, 0f, (z + 0.5f) * cellSize - Half);
        }

        /// <summary>The floor cell under a point (-1 off the floor).</summary>
        public int CellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int x = Mathf.FloorToInt((local.x + Half) / cellSize);
            int z = Mathf.FloorToInt((local.z + Half) / cellSize);
            if (x < 0 || z < 0 || x >= cellsPerSide || z >= cellsPerSide) return -1;
            return z * cellsPerSide + x;
        }

        void Update()
        {
            if (cellObjects == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && net.CellCount == CellCount;
            float flash = Mathf.PingPong(Time.time * 6f, 1f);
            for (int i = 0; i < CellCount; i++)
            {
                byte cell = mine ? net.Cell(i) : PartyModeNet.Solid;
                int state = PartyModeNet.StateOf(cell);
                bool present = state != PartyModeNet.Gone;
                if (cellObjects[i].activeSelf != present) cellObjects[i].SetActive(present);
                if (state == PartyModeNet.Warning)
                    cellRenderers[i].sharedMaterial = flash > 0.5f ? ArenaKit.Lit(WarnColor) : cellMaterials[i];
                else if (shown[i] != cell)
                    cellRenderers[i].sharedMaterial = cellMaterials[i];
                shown[i] = cell;
            }
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            // A ring in the middle, everyone a few cells from everyone else.
            int count = Mathf.Max(1, NetworkPlayer.All.Count);
            float angle = (slot % Mathf.Max(count, 8)) / (float)Mathf.Max(count, 8) * Mathf.PI * 2f;
            float radius = cellSize * 3.5f;
            Vector3 ring = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            // In the middle of a cell, never astride the seam between two.
            int cell = CellAt(ring);
            Vector3 position = (cell >= 0 ? CellCenter(cell) : ring) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            standingOn.Clear();
            standingSince.Clear();
            crumbleAt.Clear();
            botTarget.Clear();
            botRethink.Clear();
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!net) return;
            float now = Time.time;
            alive.RemoveAll(p => !p);

            foreach (var p in alive.ToList())
            {
                if (Fell(p, center.y - fallDepth))
                {
                    p.SetInWorld(false);
                    alive.Remove(p);
                    continue;
                }
                int cell = CellAt(p.transform.position);
                standingOn.TryGetValue(p, out int previous);
                bool known = standingOn.ContainsKey(p);
                if (!known || cell != previous)
                {
                    // Off a cell: it starts to go.
                    if (known && previous >= 0) Crumble(previous, now);
                    standingOn[p] = cell;
                    standingSince[p] = now;
                }
                else if (cell >= 0 && now - standingSince[p] > campTime)
                {
                    // Parked: the cell under it goes too.
                    Crumble(cell, now);
                    standingSince[p] = now;
                }
            }

            foreach (var pair in crumbleAt.ToList())
            {
                if (now < pair.Value) continue;
                crumbleAt.Remove(pair.Key);
                net.SetCell(pair.Key, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
            }
        }

        void Crumble(int index, float now)
        {
            if (crumbleAt.ContainsKey(index)) return;
            var net = PartyModeNet.Instance;
            if (PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Solid) return;
            crumbleAt[index] = now + crumbleTime;
            net.SetCell(index, PartyModeNet.MakeCell(PartyModeNet.Warning, 0));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            standingOn.Remove(player);
            standingSince.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            crumbleAt.Clear();
            // The floor comes back whole between rounds, so nobody is put down over a hole next time.
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
            return new List<NetworkPlayer>(alive.Where(p => p));
        }

        // Bots: keep moving to a solid cell a few cells away, away from the edges and the gaps.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!net || !alive.Contains(bot)) return BotGoal.None;
            float now = Time.time;
            botTarget.TryGetValue(bot, out Vector3 target);
            int targetCell = CellAt(target);
            bool stale = !botTarget.ContainsKey(bot) || now > botRethink.GetValueOrDefault(bot)
                         || targetCell < 0 || PartyModeNet.StateOf(net.Cell(targetCell)) != PartyModeNet.Solid
                         || Vector3.Distance(Flat(bot.transform.position), Flat(target)) < cellSize;
            if (stale)
            {
                target = PickSolid(bot.transform.position, net);
                botTarget[bot] = target;
                botRethink[bot] = now + Random.Range(1.2f, 2.2f);
            }
            return BotGoal.DriveTo(target, 12f);
        }

        Vector3 PickSolid(Vector3 from, PartyModeNet net)
        {
            Vector3 best = center;
            float bestScore = float.MinValue;
            for (int tries = 0; tries < 24; tries++)
            {
                int i = Random.Range(0, CellCount);
                if (PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Solid) continue;
                Vector3 c = CellCenter(i);
                float distance = Vector3.Distance(Flat(c), Flat(from));
                if (distance < cellSize * 1.5f || distance > cellSize * 7f) continue;
                float score = -Vector3.Distance(Flat(c), Flat(center)) * 0.3f + Random.value * 10f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.IsInWorld ? "Hep hareket et: geçtiğin ve üstünde beklediğin kareler çöker!" : "Düştün! Diğerlerini izle.";
    }
}
