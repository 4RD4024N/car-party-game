using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>10×10 floor of cells: shuffle, reveal a picked number, vanish the cells without it; the last car standing scores.</summary>
    public partial class NumberFloorMode : GameMode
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
        [Tooltip("Seconds less for the shuffle and the reveal with every number picked, down to the shortest below.")]
        [SerializeField] float quickerEachTime = 0.25f;
        [SerializeField] float shortestShuffle = 2.5f;
        [SerializeField] float shortestReveal = 2.5f;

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
        float phaseEnds, phaseStarted;
        int picked;
        int cycle;
        byte[] labels;
        readonly Dictionary<NetworkPlayer, int> survivedPicks = new();

        Transform root;
        GameObject[] cellObjects;
        Renderer[] cellRenderers;
        TextMesh[] cellLabels;
        // the number each label shows (-1: not set yet); asking the label itself makes a string every time
        int[] cellNumbers;
        static readonly string[] Digits = { string.Empty, "1", "2", "3", "4" };
        Material[] fadeMaterials;
        Material[] cellMaterials;
        float[] flickerOffset;

        public override string DisplayName => Loc.T("mode.number.name");
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override string Instructions => Loc.T("mode.number.rules");
        // the first car gone must not hand the round to the other, which crosses the fall line a frame later
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, picks) in survivedPicks)
                if (p && picks > 0) yield return ("feat.number.picks", "featunit.number.picks", p, picks);
        }

        int CellCount => Floor.Count;
        float Half => Floor.Hex ? Floor.Half : cellsPerSide * cellSize * 0.5f;
        float ShuffleTimeNow => Mathf.Max(Mathf.Min(shortestShuffle, shuffleTime), shuffleTime - quickerEachTime * cycle);
        float RevealTimeNow => Mathf.Max(Mathf.Min(shortestReveal, revealTime), revealTime - quickerEachTime * cycle);

        bool Supported(NetworkPlayer player)
        {
            if (!player || !player.IsInWorld || player.TeleportPending || !player.Car || player.Car.GroundedWheelCount == 0) return false;
            if (!OverFloor(player.transform.position)) return false;
            var net = PartyModeNet.Instance;
            return net && PartyModeNet.StateOf(net.Cell(CellAt(player.transform.position))) != PartyModeNet.Gone;
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            if (fadeMaterials != null) foreach (var m in fadeMaterials) if (m) Destroy(m);
            DisposeScenery();
            cellObjects = null;
            fallers.Clear();
        }

        void BuildFloor()
        {
            root = ArenaKit.Root("NumberFloorArena");
            cellObjects = new GameObject[CellCount];
            cellRenderers = new Renderer[CellCount];
            cellLabels = new TextMesh[CellCount];
            cellNumbers = new int[CellCount];
            System.Array.Fill(cellNumbers, -1);
            fadeMaterials = new Material[CellCount];
            cellMaterials = new Material[CellCount];
            flickerOffset = new float[CellCount];
            var random = new System.Random(5);
            for (int i = 0; i < CellCount; i++)
            {
                Vector3 c = CellCenter(i);
                var cell = Floor.Lay(root, $"Cell_{i}", c + Vector3.down * 0.5f, 1f, CellColor, CellTurn, CellArt(i));
                cellObjects[i] = cell;
                cellRenderers[i] = ArenaKit.Look(cell);
                cellMaterials[i] = cellRenderers[i].sharedMaterial;
                cellLabels[i] = ArenaKit.Label(root, $"Number_{i}", c + Vector3.up * 0.06f, CellTurn * Quaternion.Euler(90f, 0f, 0f), "", 0.19f, Color.white);
                cellLabels[i].fontSize = 128;
                flickerOffset[i] = (float)random.NextDouble() * 10f;
            }
            // tyre sound, marks and feel of what the floor is made of
            string ground = Arena switch { LakeArena => "Wood", IceArena => "LakeIce", _ => "Asphalt" };
            if (Surfaces.DriveSurfaces.Registry.Find(ground) is { } kind) Surfaces.DriveSurfaceTag.Set(root.gameObject, kind);
            else Debug.LogError($"[CarParty] Number floor: no drive surface named {ground}.");
            BuildScenery();
            Surfaces.DriveSurfaces.Forget();
        }

        void Update()
        {
            if (cellObjects == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && net.CellCount == CellCount;
            LetFallersThrough();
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
                    fallersDue |= present;
                    cellLabels[i].gameObject.SetActive(present);
                }
                if (!present) continue;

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
                if (cellNumbers[i] != number)
                {
                    cellNumbers[i] = number;
                    label.text = number <= 0 ? string.Empty : number < Digits.Length ? Digits[number] : number.ToString();
                    label.color = NumberColors[Mathf.Clamp(number, 0, 4)];
                }

                if (state == PartyModeNet.Fading)
                {
                    fadeMaterials[i] ??= ArenaKit.Fade(FadeColor);
                    float progress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.01f, vanishTime));
                    float alpha = 0.55f + 0.45f * Mathf.Cos(progress * Mathf.PI * 2f * 3f);
                    var colour = FadeColor;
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

        // a car already dropping through a hole when the cells come back would be shut in among them: the floor lets it fall on
        const float FallerBelow = 0.35f;
        readonly HashSet<NetworkPlayer> fallers = new();
        readonly List<NetworkPlayer> landed = new();
        bool fallersDue;

        void LetFallersThrough()
        {
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.Car) continue;
                Vector3 at = p.transform.position;
                bool under = p.IsInWorld && OverFloor(at) && at.y < CellCenter(CellAt(at)).y - FallerBelow;
                if (under && (fallers.Add(p) || fallersDue)) PassFloor(p, true);
            }
            fallersDue = false;
            if (fallers.Count == 0) return;
            landed.Clear();
            foreach (var p in fallers)
                if (!p || !p.Car || !p.IsInWorld || p.transform.position.y > center.y) landed.Add(p);
            foreach (var p in landed)
            {
                fallers.Remove(p);
                if (p && p.Car) PassFloor(p, false);
            }
        }

        // ignored pairs are forgotten when a collider is switched off, so they are set again whenever cells return
        void PassFloor(NetworkPlayer player, bool pass)
        {
            var hull = player.Car.GetComponentsInChildren<Collider>();
            foreach (var cell in cellObjects)
            {
                if (!cell || !cell.activeInHierarchy) continue;
                foreach (var floorPart in cell.GetComponentsInChildren<Collider>())
                    foreach (var part in hull)
                        if (part.enabled && floorPart.enabled) Physics.IgnoreCollision(part, floorPart, pass);
            }
        }

        public override Pose GetSpawnPose(int slot)
        {
            int count = Mathf.Max(8, NetworkPlayer.All.Count);
            float angle = (slot % count) / (float)count * Mathf.PI * 2f;
            Vector3 ring = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (Half * 0.55f);
            Vector3 position = CellCenter(CellAt(ring)) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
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
            survivedPicks.Clear();
            botTargets.Clear();
            botReaction.Clear();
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
            phaseStarted = Time.time;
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
                if (!Fell(p, FallLine)) continue;
                p.SetInWorld(false);
                alive.Remove(p);
            }

            if (phase == Idle || Time.time < phaseEnds) return;
            switch (phase)
            {
                case Shuffle:
                    // the fallen are out by now, so whoever is still up outlasted the last number
                    if (cycle > 0)
                        foreach (var p in alive)
                            if (p && p.IsInWorld) survivedPicks[p] = survivedPicks.GetValueOrDefault(p) + 1;
                    Pick(net);
                    StartPhase(Reveal, RevealTimeNow);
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
                    StartPhase(Shuffle, ShuffleTimeNow);
                    break;
            }
        }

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

        // host, for bots: the cell each heads for (kept unless another is clearly better) and reading time per number
        readonly Dictionary<NetworkPlayer, (int cycle, int cell)> botTargets = new();
        readonly Dictionary<NetworkPlayer, float> botReaction = new();

        // bots: on the reveal to the nearest picked cell (shared cells count for less); in the shuffle to the cell nearest the middle, never across a hole
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!alive.Contains(bot) || labels == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            Vector3 hold = position + bot.transform.forward * 0.5f;
            if (phase is Reveal or Vanish)
            {
                if (!botReaction.TryGetValue(bot, out float reaction))
                    botReaction[bot] = reaction = (Random.Range(0.25f, 0.7f) - Aggression(bot) * 0.15f) * BotDriver.ReactionScale;
                if (phase == Reveal && Time.time - phaseStarted < reaction) return BotGoal.DriveTo(hold, 0f).Precisely();
                botTargets.TryGetValue(bot, out var kept);
                int current = kept.cycle == cycle && kept.cell >= 0 && kept.cell < CellCount && labels[kept.cell] == picked ? kept.cell : -1;
                float currentScore = current >= 0 ? TargetScore(bot, position, current) : float.MaxValue;
                int best = current;
                float bestScore = currentScore - cellSize;
                for (int i = 0; i < CellCount; i++)
                {
                    if (labels[i] != picked || i == current) continue;
                    float score = TargetScore(bot, position, i);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }
                int safe = 0;
                for (int i = 0; i < CellCount; i++) if (labels[i] == picked) safe++;
                if (best >= 0 && safe < alive.Count(p => p && p.IsInWorld) && Aggression(bot) > 0.5f && phase == Reveal)
                {
                    Vector3 c = CellCenter(best);
                    var holder = alive.FirstOrDefault(p => p && p != bot && (p.transform.position - c).sqrMagnitude < cellSize * cellSize * 0.3f);
                    if (holder)
                    {
                        botTargets[bot] = (cycle, best);
                        float gap = Flat(holder.transform.position - position).magnitude;
                        return gap < 3f ? BotGoal.DriveTo(c, 0f).Precisely() : BotGoal.DriveTo(holder.transform.position, 9f);
                    }
                }
                if (best >= 0)
                {
                    botTargets[bot] = (cycle, best);
                    float d = Flat(CellCenter(best) - position).magnitude;
                    float pace = d < cellSize ? 0f : d > cellSize * 4f ? 20f : d > cellSize * 2f ? 14f : 10f;
                    return BotGoal.DriveTo(CellCenter(best), pace, boost: d > cellSize * 4f).Precisely();
                }
            }
            if (!OverFloor(position)) return BotGoal.DriveTo(center, 6f);
            int here = CellAt(position);
            // each to its own spot; all to the middle would shove each other off
            Vector3 anchor = center + Quaternion.Euler(0f, bot.Slot * 45f, 0f) * Vector3.forward * (cellSize * 1.5f);
            int step = StepToward(here, anchor);
            if (step == here) return BotGoal.DriveTo(Flat(CellCenter(here) - position).magnitude < 1.5f ? hold : CellCenter(here), 0f).Precisely();
            return BotGoal.DriveTo(CellCenter(step), 6f);
        }

        float TargetScore(NetworkPlayer bot, Vector3 position, int cell)
        {
            Vector3 c = CellCenter(cell);
            float mine = Flat(c - position).magnitude;
            bool taken = alive.Any(p => p && p != bot && (p.transform.position - c).sqrMagnitude < cellSize * cellSize * 0.3f);
            bool claimed = botTargets.Any(t => t.Key && t.Key != bot && t.Value.cycle == cycle && t.Value.cell == cell
                                               && Flat(c - t.Key.transform.position).magnitude < mine);
            return mine + (taken ? cellSize * 2f : 0f) + (claimed ? cellSize * 2f : 0f);
        }

        // breadth-first to the reachable cell nearest the anchor
        int StepToward(int start, Vector3 anchor)
        {
            if (start < 0 || start >= CellCount) return start;
            var net = PartyModeNet.Instance;
            var from = new int[CellCount];
            for (int i = 0; i < CellCount; i++) from[i] = -2;
            from[start] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            int goal = start;
            float goalDistance = Flat(CellCenter(start) - anchor).magnitude;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                float distance = Flat(CellCenter(c) - anchor).magnitude;
                if (distance < goalDistance - 0.1f)
                {
                    goalDistance = distance;
                    goal = c;
                }
                foreach (int next in Floor.Beside(c))
                {
                    if (from[next] != -2 || (net && PartyModeNet.StateOf(net.Cell(next)) == PartyModeNet.Gone)) continue;
                    from[next] = c;
                    queue.Enqueue(next);
                }
            }
            int stepCell = goal;
            while (from[stepCell] >= 0 && from[stepCell] != start) stepCell = from[stepCell];
            return stepCell;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // HUD as data: replicated state only (task M-03)

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        int hudPhase = -1, hudCycle;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        static int SafeCells(PartyModeNet net)
        {
            int pick = net.Pick, safe = 0;
            for (int i = 0; i < net.CellCount; i++)
            {
                byte cell = net.Cell(i);
                if (PartyModeNet.LabelOf(cell) == pick && PartyModeNet.StateOf(cell) != PartyModeNet.Gone) safe++;
            }
            return safe;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet) hudCycle = 0;
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            if (!quiet) RaceHudKit.RaiseFalls(hudFell);
            var net = PartyModeNet.Instance;
            int phase = net ? net.Phase : Idle;
            if (phase == Reveal && hudPhase != Reveal) hudCycle++;
            hudPhase = phase;
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (player) hud.EliminationRow(ref entry);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.number." + Arena;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            var net = PartyModeNet.Instance;
            if (!net) return;
            switch (net.Phase)
            {
                case Shuffle: into.Chips.Add(new HudChip(HudChipKind.Event, "hud.number.shuffle", net.PhaseRemaining)); break;
                case Reveal: into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.number.reveal", net.PhaseRemaining)); break;
                case Vanish: into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.number.vanish")); break;
            }
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            hud.EliminationPlate(local, into);
            if (!local || !local.IsInWorld) return;
            var net = PartyModeNet.Instance;
            into.Sub = net && net.Phase is Reveal or Vanish ? new HudText("hud.number.safe", SafeCells(net))
                : new HudText("hud.number.round", Mathf.Max(1, hudCycle + (net && net.Phase == Shuffle ? 1 : 0)));
        }

        // number in its colour (its key in the tables carries it)
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!net) return default;
            switch (net.Phase)
            {
                case Shuffle:
                    return (new HudText("hud.number.pick." + (1 + Mathf.FloorToInt(Time.time * 8.3f) % 4)), new HudText("hud.number.picking"));
                case Reveal:
                {
                    int n = Mathf.Clamp(net.Pick, 1, 4);
                    return (new HudText("hud.number.pick." + n), new HudText("hud.number.go", n, Mathf.Ceil(net.PhaseRemaining * 10f) / 10f));
                }
                case Vanish:
                    return (new HudText("hud.number.pick." + Mathf.Clamp(net.Pick, 1, 4)), new HudText("hud.number.vanishing"));
            }
            return default;
        }
    }
}
