using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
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
    /// is out. Fewer cells carry the picked number each time, and the shuffle and the reveal get shorter. The last car
    /// standing (on a cell, not still falling) scores.
    /// </summary>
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
        readonly Dictionary<NetworkPlayer, int> survivedPicks = new(); // numbers each car outlasted this round (for the match's titles)

        Transform root;
        GameObject[] cellObjects;
        Renderer[] cellRenderers;
        TextMesh[] cellLabels;
        Material[] fadeMaterials;
        Material[] cellMaterials;
        float[] flickerOffset;

        public override string DisplayName => "SAYI KAPMACA";
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override string Instructions => ArenaName + ": Ekrandaki sayı yazan kareye geç! Diğer kareler yok olur, her turda süre kısalır. Son kalan kazanır.";
        // The last car standing wins only once it really stands: when the floor goes from under two cars they cross the
        // fall line a frame or two apart, and the first one gone must not hand the round to the other, falling too.
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, picks) in survivedPicks)
                if (p && picks > 0) yield return ("Sayı Ustası", "tur", p, picks);
        }

        int CellCount => cellsPerSide * cellsPerSide;
        float Half => IsHive ? HiveHalf : cellsPerSide * cellSize * 0.5f;
        float ShuffleTimeNow => Mathf.Max(Mathf.Min(shortestShuffle, shuffleTime), shuffleTime - quickerEachTime * cycle);
        float RevealTimeNow => Mathf.Max(Mathf.Min(shortestReveal, revealTime), revealTime - quickerEachTime * cycle);

        // On its wheels over a cell that is still there (not in the air, not over a hole, not off the floor).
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
                Quaternion tilt = CellTilt(i);
                var cell = ArenaKit.Box(root, $"Cell_{i}", c - tilt * Vector3.up * 0.5f, new Vector3(cellSize - 0.08f, 1f, cellSize - 0.08f), CellColor, CellTurn(i),
                    art: CellArt(i));
                cellObjects[i] = cell;
                cellRenderers[i] = ArenaKit.Look(cell);
                cellMaterials[i] = cellRenderers[i].sharedMaterial;
                cellLabels[i] = ArenaKit.Label(root, $"Number_{i}", c + tilt * Vector3.up * 0.06f, DigitTurn(i) * Quaternion.Euler(90f, 0f, 0f), "", 0.19f, Color.white);
                cellLabels[i].fontSize = 128; // the digit fills most of the cell, still crisp
                flickerOffset[i] = (float)random.NextDouble() * 10f;
            }
            BuildScenery();
        }

        Vector3 CellCenter(int index) => CellPosition(index % cellsPerSide, index / cellsPerSide);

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

        public override Pose GetSpawnPose(int slot)
        {
            int count = Mathf.Max(8, NetworkPlayer.All.Count);
            float angle = (slot % count) / (float)count * Mathf.PI * 2f;
            Vector3 ring = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (Half * 0.55f);
            // In the middle of a cell, never astride the seam between two.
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
                    // Whoever is still up as the next number comes outlasted the last one (the fallen are out by now).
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

        // Host, for bots: the cell each is heading for this pick (kept unless another is clearly better: no dithering
        // between two alike), and how long each takes to read a new number.
        readonly Dictionary<NetworkPlayer, (int cycle, int cell)> botTargets = new();
        readonly Dictionary<NetworkPlayer, float> botReaction = new();

        // Bots: on the reveal, after a moment to read it, to the nearest cell with the picked number (one another car
        // sits on counts for less); in the shuffle, over the cells still there to the one nearest the middle, best placed
        // for whatever comes next - never across a hole.
        // No map of the arena for bots: the floor falls away as it goes.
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
                float bestScore = currentScore - cellSize; // another has to be a cell's length better to switch to it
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
                // Fewer safe cells than cars: the bold ones go for one a rival is on and shove it off.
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
                    // Quick across the floor (the later numbers show for less time), careful onto the cell itself.
                    float pace = d < cellSize ? 0f : d > cellSize * 4f ? 20f : d > cellSize * 2f ? 14f : 10f;
                    return BotGoal.DriveTo(CellCenter(best), pace, boost: d > cellSize * 4f).Precisely();
                }
            }
            if (!OverFloor(position)) return BotGoal.DriveTo(center, 6f);
            int here = CellAt(position);
            // Between the numbers: each to its own spot near the middle (all to the middle would only shove each other off).
            Vector3 anchor = center + Quaternion.Euler(0f, bot.Slot * 45f, 0f) * Vector3.forward * (cellSize * 1.5f);
            int step = StepToward(here, anchor);
            if (step == here) return BotGoal.DriveTo(Flat(CellCenter(here) - position).magnitude < 1.5f ? hold : CellCenter(here), 0f).Precisely();
            return BotGoal.DriveTo(CellCenter(step), 6f);
        }

        // How far a cell is for a bot (lower is better), with one another car already sits on counted further: it
        // will be crowded, and the bot shoved off.
        float TargetScore(NetworkPlayer bot, Vector3 position, int cell)
        {
            Vector3 c = CellCenter(cell);
            float mine = Flat(c - position).magnitude;
            bool taken = alive.Any(p => p && p != bot && (p.transform.position - c).sqrMagnitude < cellSize * cellSize * 0.3f);
            // Another bot already going for it this cycle, and nearer: it will be there first.
            bool claimed = botTargets.Any(t => t.Key && t.Key != bot && t.Value.cycle == cycle && t.Value.cell == cell
                                               && Flat(c - t.Key.transform.position).magnitude < mine);
            return mine + (taken ? cellSize * 2f : 0f) + (claimed ? cellSize * 2f : 0f);
        }

        // The next cell on the way (breadth-first over the cells still there) to the reachable one nearest
        // <paramref name="anchor"/>; the cell itself when it is that one, or when nothing better is in reach.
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
                int x = c % cellsPerSide, z = c / cellsPerSide;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= cellsPerSide || nz >= cellsPerSide) continue;
                    int next = nz * cellsPerSide + nx;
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

        // ================= The HUD as data (every machine, replicated state only; task M-03) =================
        // The phase, the number picked and the cells are the party net's; standing is being in the world. The rounds
        // of the floor are counted here from the reveals this machine sees.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        int hudPhase = -1, hudCycle;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        // The cells still standing that carry the number picked.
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

        // Up top: how many still stand, and the phase - shuffling, the number picked (with its seconds), the floor going.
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

        // The number, big, in its colour for as long as it matters (its key in the tables carries the colour).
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
