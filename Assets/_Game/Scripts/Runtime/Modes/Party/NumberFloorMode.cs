using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A 10×10 floor of cells a little bigger than a car, every ten seconds:
    /// Shuffle (4.5 s): 1-2-3-4 flash at random on the screen and come and go on every cell.
    /// Reveal (4 s): one number is picked and shown; each cell keeps the number it shows now. The cells that fell last
    /// time come back at this moment, so no cell is ever out of reach for good.
    /// Vanish (1.5 s): the cells without that number fade out and in, then are gone - and whoever is on them falls and
    /// is out. Fewer cells carry the picked number each time. The last car standing scores.
    /// </summary>
    public class NumberFloorMode : GameMode
    {
        public const int Idle = 0, Shuffle = 1, Reveal = 2, Vanish = 3;

        [Header("Floor")]
        [SerializeField] Vector3 center = new(-500f, 300f, -100f);
        [SerializeField] int cellsPerSide = 10;
        [Tooltip("About 1.25 car lengths.")]
        [SerializeField] float cellSize = 5f;
        [SerializeField] float fallDepth = 6f;

        [Header("Timing")]
        [SerializeField] float shuffleTime = 4.5f;
        [SerializeField] float revealTime = 4f;
        [SerializeField] float vanishTime = 1.5f;

        [Header("Difficulty")]
        [Tooltip("Cells with the picked number in the first round of picks; fewer each time after.")]
        [SerializeField] int firstSafeCells = 40;
        [SerializeField] int safeCellsLessEachTime = 6;
        [SerializeField] int fewestSafeCells = 2;

        static readonly Color[] NumberColors =
        {
            Color.white,
            new(1f, 0.32f, 0.3f),
            new(0.3f, 0.62f, 1f),
            new(1f, 0.85f, 0.2f),
            new(0.35f, 0.9f, 0.42f),
        };
        static readonly Color CellColor = new(0.9f, 0.9f, 0.92f);

        readonly List<NetworkPlayer> alive = new();
        int startingPlayers;
        int phase;
        float phaseEnds;
        int picked;
        int cycle;
        byte[] labels;

        Transform root;
        GameObject[] cellObjects;
        Renderer[] cellRenderers;
        TextMesh[] cellLabels;
        Material[] fadeMaterials;
        Material[] cellMaterials;
        float[] flickerOffset;

        public override string DisplayName => "SAYI KAPMACA";
        public override string Instructions => "Ekrandaki sayı yazan kareye geç! Diğer kareler yok olur, son kalan kazanır.";
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);
        public override string Status => $"Ayakta: {alive.Count}   ·   Tur {cycle + 1}";

        int CellCount => cellsPerSide * cellsPerSide;
        float Half => cellsPerSide * cellSize * 0.5f;

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildFloor();

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            if (fadeMaterials != null) foreach (var m in fadeMaterials) if (m) Destroy(m);
            cellObjects = null; // Update waits for a floor again
        }

        // ================= Floor (every machine) =================

        void BuildFloor()
        {
            root = ArenaKit.Root("NumberFloorArena");
            cellObjects = new GameObject[CellCount];
            cellRenderers = new Renderer[CellCount];
            cellLabels = new TextMesh[CellCount];
            fadeMaterials = new Material[CellCount];
            cellMaterials = new Material[CellCount];
            flickerOffset = new float[CellCount];
            var random = new System.Random(5);
            for (int i = 0; i < CellCount; i++)
            {
                Vector3 c = CellCenter(i);
                var cell = ArenaKit.Box(root, $"Cell_{i}", c - Vector3.up * 0.5f, new Vector3(cellSize - 0.08f, 1f, cellSize - 0.08f), CellColor,
                    art: "NumberCell");
                cellObjects[i] = cell;
                cellRenderers[i] = ArenaKit.Look(cell);
                cellMaterials[i] = cellRenderers[i].sharedMaterial;
                cellLabels[i] = ArenaKit.Label(root, $"Number_{i}", c + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f), "", 0.19f, Color.white);
                cellLabels[i].fontSize = 128; // the digit fills most of the cell, still crisp
                flickerOffset[i] = (float)random.NextDouble() * 10f;
            }
            ArenaKit.Box(root, "Abyss", center - Vector3.up * 50f, new Vector3(Half * 4f, 1f, Half * 4f), new Color(0.1f, 0.06f, 0.16f), collider: false);
        }

        Vector3 CellCenter(int index)
        {
            int x = index % cellsPerSide, z = index / cellsPerSide;
            return center + new Vector3((x + 0.5f) * cellSize - Half, 0f, (z + 0.5f) * cellSize - Half);
        }

        void Update()
        {
            if (cellObjects == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && net.CellCount == CellCount;
            int netPhase = mine ? net.Phase : Idle;
            float remaining = mine ? net.PhaseRemaining : 0f;
            for (int i = 0; i < CellCount; i++)
            {
                byte cell = mine ? net.Cell(i) : PartyModeNet.Solid;
                int state = PartyModeNet.StateOf(cell);
                bool present = state != PartyModeNet.Gone;
                if (cellObjects[i].activeSelf != present)
                {
                    cellObjects[i].SetActive(present);
                    cellLabels[i].gameObject.SetActive(present);
                }
                if (!present) continue;

                // The number on it: flickering in the shuffle, fixed from the reveal on.
                int number = 0;
                if (netPhase == Shuffle)
                {
                    float t = Time.time * 2.2f + flickerOffset[i];
                    int step = Mathf.FloorToInt(t);
                    bool on = Mathf.Repeat(t, 1f) < 0.6f;
                    number = on ? 1 + (int)((uint)(step * 2654435761u + i * 40503u) >> 7) % 4 : 0;
                }
                else if (netPhase is Reveal or Vanish)
                {
                    number = PartyModeNet.LabelOf(cell);
                }
                var label = cellLabels[i];
                string text = number > 0 ? number.ToString() : string.Empty;
                if (label.text != text) label.text = text;
                label.color = NumberColors[Mathf.Clamp(number, 0, 4)];

                // Fading: out and in for the whole vanish (three times), then gone.
                if (state == PartyModeNet.Fading)
                {
                    fadeMaterials[i] ??= ArenaKit.Fade(CellColor);
                    float progress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.01f, vanishTime));
                    float alpha = 0.55f + 0.45f * Mathf.Cos(progress * Mathf.PI * 2f * 3f);
                    var colour = CellColor;
                    colour.a = Mathf.Clamp01(alpha * (1f - progress * 0.5f));
                    ArenaKit.SetColor(fadeMaterials[i], colour);
                    if (cellRenderers[i].sharedMaterial != fadeMaterials[i]) cellRenderers[i].sharedMaterial = fadeMaterials[i];
                }
                else if (cellRenderers[i].sharedMaterial != cellMaterials[i])
                {
                    cellRenderers[i].sharedMaterial = cellMaterials[i];
                }
            }
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!net) return base.CenterText(local);
            switch (net.Phase)
            {
                case Shuffle:
                {
                    int n = 1 + Mathf.FloorToInt(Time.time * 8.3f) % 4;
                    return ($"<size=140%><color=#{ColorUtility.ToHtmlStringRGB(NumberColors[n])}>{n}</color></size>", "Sayı seçiliyor...");
                }
                case Reveal:
                {
                    int n = Mathf.Clamp(net.Pick, 1, 4);
                    return ($"<size=180%><color=#{ColorUtility.ToHtmlStringRGB(NumberColors[n])}>{n}</color></size>",
                        $"{n} yazan kareye geç!   {net.PhaseRemaining:0.0} sn");
                }
                case Vanish:
                {
                    int n = Mathf.Clamp(net.Pick, 1, 4);
                    return ($"<size=180%><color=#{ColorUtility.ToHtmlStringRGB(NumberColors[n])}>{n}</color></size>", "Kareler yok oluyor!");
                }
            }
            return base.CenterText(local);
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            int count = Mathf.Max(8, NetworkPlayer.All.Count);
            float angle = (slot % count) / (float)count * Mathf.PI * 2f;
            Vector3 ring = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (Half * 0.55f);
            // In the middle of a cell, never astride the seam between two.
            Vector3 position = CellCenter(CellAt(ring)) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        int CellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int x = Mathf.Clamp(Mathf.FloorToInt((local.x + Half) / cellSize), 0, cellsPerSide - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((local.z + Half) / cellSize), 0, cellsPerSide - 1);
            return z * cellsPerSide + x;
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            cycle = 0;
            picked = 0;
            labels = new byte[CellCount];
            var net = PartyModeNet.Instance;
            if (net)
            {
                net.ResetCells(CellCount);
                net.SetPhase(Idle, 0f);
            }
            phase = Idle;
        }

        public override void OnPlayingStarted() => StartPhase(Shuffle, shuffleTime);

        void StartPhase(int value, float duration)
        {
            phase = value;
            phaseEnds = Time.time + duration;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(value, duration, picked);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!net) return;
            alive.RemoveAll(p => !p);
            foreach (var p in alive.ToList())
            {
                if (!Fell(p, center.y - fallDepth)) continue;
                p.SetInWorld(false);
                alive.Remove(p);
            }

            if (phase == Idle || Time.time < phaseEnds) return;
            switch (phase)
            {
                case Shuffle:
                    Pick(net);
                    StartPhase(Reveal, revealTime);
                    break;
                case Reveal:
                    for (int i = 0; i < CellCount; i++)
                        if (labels[i] != picked) net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Fading, labels[i]));
                    StartPhase(Vanish, vanishTime);
                    break;
                case Vanish:
                    for (int i = 0; i < CellCount; i++)
                        if (labels[i] != picked) net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
                        else net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Solid, 0));
                    cycle++;
                    StartPhase(Shuffle, shuffleTime);
                    break;
            }
        }

        // A new number; every cell comes back with a number on it, fewer of them with the picked one each time.
        void Pick(PartyModeNet net)
        {
            picked = Random.Range(1, 5);
            int safe = Mathf.Max(fewestSafeCells, firstSafeCells - safeCellsLessEachTime * cycle);
            safe = Mathf.Clamp(safe, 1, CellCount);
            var order = Enumerable.Range(0, CellCount).OrderBy(_ => Random.value).ToList();
            for (int n = 0; n < CellCount; n++)
            {
                int i = order[n];
                int label = n < safe ? picked : OtherThan(picked);
                labels[i] = (byte)label;
                net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Solid, label));
            }
        }

        static int OtherThan(int number)
        {
            int other = Random.Range(1, 4);
            return other >= number ? other + 1 : other;
        }

        public override void OnPlayerLeft(NetworkPlayer player) => alive.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            phase = Idle;
            var net = PartyModeNet.Instance;
            if (net)
            {
                net.SetPhase(Idle, 0f);
                net.ResetCells(CellCount);
            }
            return new List<NetworkPlayer>(alive.Where(p => p));
        }

        // Bots: on the reveal, to the nearest cell with the picked number; otherwise toward the middle.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!alive.Contains(bot) || labels == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            if (phase is Reveal or Vanish)
            {
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < CellCount; i++)
                {
                    if (labels[i] != picked) continue;
                    // A cell another car already sits on is worth less: it will be crowded (and shoved off).
                    Vector3 c = CellCenter(i);
                    bool taken = alive.Any(p => p && p != bot && (p.transform.position - c).sqrMagnitude < cellSize * cellSize * 0.3f);
                    float d = Vector3.Distance(c, position) + (taken ? cellSize * 2f : 0f);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                if (best >= 0) return BotGoal.DriveTo(CellCenter(best), bestDistance < cellSize ? 0f : 10f);
            }
            return BotGoal.DriveTo(center, Vector3.Distance(position, center) < cellSize * 2f ? 0f : 6f);
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            !player.IsInWorld ? "Düştün! Diğerlerini izle." : "Seçilen sayının yazdığı kareye geç!";
    }
}
