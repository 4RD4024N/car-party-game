using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Spleef with cars: a configurable floor hanging in the sky, each cell two car lengths
    /// across. A cell a car has driven off crumbles (it flashes) and is gone two seconds later; one a car sits on too
    /// long goes the same way. Fall through and you are out; the last car on the floor scores.
    /// The host decides the cells (<see cref="PartyModeNet"/>), every machine draws them and takes the gone ones out
    /// of its physics.
    /// </summary>
    public class SpleefMode : GameMode
    {
        [Header("Floor")]
        [SerializeField] Vector3 center = new(-500f, 300f, 400f);
        [SerializeField, Min(9)] int cellsPerSide = 25;
        [Tooltip("Two car lengths (a car is about 4 m).")]
        [SerializeField] float cellSize = 8f;
        [SerializeField] float cellThickness = 1f;

        [Header("Rules")]
        [Tooltip("Seconds from a car leaving a cell until the cell is gone.")]
        [SerializeField] float crumbleTime = 2f;
        [Tooltip("A car parked on one cell this long crumbles it too.")]
        [SerializeField] float campTime = 3f;
        [SerializeField] float fallDepth = 8f;

        [Header("Sudden death")]
        [Tooltip("Playing seconds before the outermost ring starts collapsing. Countdown does not count.")]
        [SerializeField, Min(1f)] float firstShrinkAfter = 35f;
        [SerializeField, Min(1f)] float shrinkInterval = 8f;
        [Tooltip("Warning time before a closing ring loses collision.")]
        [SerializeField, Min(1f)] float shrinkWarning = 4f;
        [SerializeField, Min(3)] int minimumSafeSide = 5;

        static readonly Color SolidA = new(0.36f, 0.78f, 0.95f);
        static readonly Color SolidB = new(0.30f, 0.66f, 0.90f);
        static readonly Color WarnColor = new(1f, 0.35f, 0.12f);

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, int> standingOn = new();
        readonly Dictionary<NetworkPlayer, double> standingSince = new();
        readonly Dictionary<int, double> crumbleAt = new();
        readonly List<int> expiredCells = new();
        readonly Dictionary<NetworkPlayer, Vector3> botTarget = new();
        readonly Dictionary<NetworkPlayer, float> botRethink = new();
        int startingPlayers;
        int closingRings;

        Transform root;
        GameObject[] cellObjects;
        Renderer[] cellRenderers;
        Material[] cellMaterials;
        byte[] shown;

        public override string DisplayName => "ÇÖKEN ZEMİN";
        public override string Instructions => "Geçtiğin kareler 2 saniyede çöker! Zemin dıştan daralır; son kalan kazanır. Süre biterse beraberlik.";
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));
        public override string Status
        {
            get
            {
                string pressure = closingRings < MaximumClosingRings
                    ? $"   ·   Daralma: {Seconds(Mathf.Max(0f, NextShrinkAt - Elapsed))} sn"
                    : "   ·   SON ALAN";
                return $"Ayakta: {alive.Count}   ·   {Seconds(TimeRemaining)} sn{pressure}";
            }
        }

        float Half => cellsPerSide * cellSize * 0.5f;
        int CellCount => cellsPerSide * cellsPerSide;
        int MaximumClosingRings => Mathf.Max(0, (cellsPerSide - Mathf.Max(3, minimumSafeSide)) / 2);
        float Elapsed => roundTimeLimit - TimeRemaining;
        float NextShrinkAt => firstShrinkAfter + closingRings * Mathf.Max(1f, shrinkInterval);

        // Do not award a falling last car a win while another falling car has just crossed the kill plane.
        bool Supported(NetworkPlayer player)
        {
            if (!player || !player.IsInWorld || player.TeleportPending || !player.Car || player.Car.GroundedWheelCount == 0) return false;
            int cell = CellAt(player.transform.position);
            var net = PartyModeNet.Instance;
            return cell >= 0 && net && PartyModeNet.StateOf(net.Cell(cell)) != PartyModeNet.Gone;
        }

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
            for (int i = 0; i < CellCount; i++)
            {
                byte cell = mine ? net.Cell(i) : PartyModeNet.Solid;
                int state = PartyModeNet.StateOf(cell);
                bool present = state != PartyModeNet.Gone;
                if (cellObjects[i].activeSelf != present) cellObjects[i].SetActive(present);
                if (state == PartyModeNet.Warning)
                {
                    // All machines derive urgency from the same deadline, including a late warning update.
                    double left = net.CellDeadline(i) - net.ServerNow;
                    float pulse = 0.5f + 0.5f * Mathf.Sin((float)(net.ServerNow * (left < 1 ? 12 : 5)));
                    var warning = ArenaKit.Lit(Color.Lerp(new Color(1f, 0.72f, 0.16f), WarnColor, Mathf.Round(pulse * 7f) / 7f));
                    if (cellRenderers[i].sharedMaterial != warning) cellRenderers[i].sharedMaterial = warning;
                }
                else if (shown[i] != cell)
                    cellRenderers[i].sharedMaterial = cellMaterials[i];
                shown[i] = cell;
            }
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            // Rank participants rather than dividing slot IDs: disconnected slots must not leave a gap in the ring.
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = players.FindIndex(p => p.Slot == slot);
            if (rank < 0) rank = 0;
            float angle = rank / (float)count * Mathf.PI * 2f;
            float radius = count == 1 ? 0f : Mathf.Min(3.5f, (cellsPerSide - 3) * 0.5f);
            int middle = cellsPerSide / 2;
            int x = Mathf.Clamp(middle + Mathf.RoundToInt(Mathf.Sin(angle) * radius), 1, cellsPerSide - 2);
            int z = Mathf.Clamp(middle + Mathf.RoundToInt(Mathf.Cos(angle) * radius), 1, cellsPerSide - 2);
            Vector3 position = CellCenter(z * cellsPerSide + x) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            closingRings = 0;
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
            double now = net.ServerNow;

            for (int n = alive.Count - 1; n >= 0; n--)
            {
                var p = alive[n];
                if (!p)
                {
                    alive.RemoveAt(n);
                    continue;
                }
                if (Fell(p, center.y - fallDepth))
                {
                    p.SetInWorld(false);
                    alive.RemoveAt(n);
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

            while (closingRings < MaximumClosingRings && Elapsed >= NextShrinkAt)
            {
                for (int i = 0; i < CellCount; i++)
                    if (RingOf(i) == closingRings) Crumble(i, now, shrinkWarning);
                closingRings++;
            }

            expiredCells.Clear();
            foreach (var pair in crumbleAt)
            {
                if (now < pair.Value) continue;
                expiredCells.Add(pair.Key);
                net.SetCell(pair.Key, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
            }
            foreach (int i in expiredCells) crumbleAt.Remove(i);
        }

        int RingOf(int index)
        {
            int x = index % cellsPerSide, z = index / cellsPerSide;
            return Mathf.Min(Mathf.Min(x, z), Mathf.Min(cellsPerSide - 1 - x, cellsPerSide - 1 - z));
        }

        void Crumble(int index, double now, float warning = -1f)
        {
            if (crumbleAt.ContainsKey(index)) return;
            var net = PartyModeNet.Instance;
            if (PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Solid) return;
            double deadline = now + (warning > 0f ? warning : crumbleTime);
            crumbleAt[index] = deadline;
            net.WarnCell(index, deadline);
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
            // Preserve the final board during results. BeginRound restores it before play resumes.
            // Multiple survivors at the hard deadline draw; an unsupported last car is still falling, not a winner.
            return alive.Count == 1 && Supported(alive[0]) ? new List<NetworkPlayer> { alive[0] } : new List<NetworkPlayer>();
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || MaximumClosingRings == 0) return (string.Empty, string.Empty);
            float elapsed = roundTimeLimit - gm.RoundTimeRemaining;
            if (elapsed >= firstShrinkAfter - 3f && elapsed < firstShrinkAfter)
                return ("ZEMİN DARALIYOR!", "Dış kenarlardan uzaklaş");
            if (elapsed >= firstShrinkAfter)
            {
                int ring = Mathf.FloorToInt((elapsed - firstShrinkAfter) / Mathf.Max(1f, shrinkInterval));
                float since = elapsed - firstShrinkAfter - ring * Mathf.Max(1f, shrinkInterval);
                if (ring < MaximumClosingRings && since < shrinkWarning)
                    return ("DIŞ HALKA ÇÖKÜYOR!", $"İçeri ilerle · {Seconds(shrinkWarning - since)} sn");
            }
            return (string.Empty, string.Empty);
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
