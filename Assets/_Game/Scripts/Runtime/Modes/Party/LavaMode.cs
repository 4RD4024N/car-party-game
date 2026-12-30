using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Rising lava: a stepped crater, the lava climbs it in steps (a quiet spell, then a rise over the next level). Up the ramps,
    /// shove the others down; a car the lava reaches is out, the last one left wins. The lava's height comes from one phase the host
    /// starts with play (PartyModeNet), so every machine draws it from the same clock</summary>
    [DefaultExecutionOrder(200)]
    public partial class LavaMode : GameMode
    {
        [Header("Crater")]
        [SerializeField] Vector3 center = new(5000f, 300f, -1200f);
        [Tooltip("How far under the lava's surface a car's middle may sink before it burns (m). Higher burns sooner.")]
        [SerializeField] float burnAbove = 0.25f;

        const int LavaPhase = 7;

        // the levels' tops (m over the crater floor) and half widths; the lava's steps rise just over each
        const float GroundTop = 0f, Tier1Top = 4f, Tier2Top = 8f, PeakTop = 12f;
        const float GroundHalf = 56f, Tier1Half = 32f, Tier2Half = 18f, PeakHalf = 6f, CraterHalf = 66f;

        /// <summary>(seconds into the round, lava height): a quiet spell, then a rise over the next level</summary>
        static readonly Vector2[] Steps =
        {
            new(0f, -1.5f), new(20f, -1.5f), new(32f, GroundTop + 1f),
            new(55f, GroundTop + 1f), new(66f, Tier1Top + 1f),
            new(88f, Tier1Top + 1f), new(98f, Tier2Top + 1f),
            new(118f, Tier2Top + 1f), new(130f, PeakTop + 1.5f),
        };
        float LavaTotal => Climb ? ClimbLava : Steps[^1].x + 60f;

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float> aliveFor = new();
        int startingPlayers;
        bool playing;

        public override string DisplayName => Loc.T("mode.lava.name");
        public override string Instructions => Loc.T(Recipe != null ? "mode.lava.rules." + Recipe.name : Climb ? "mode.lava.rules.climb" : "mode.lava.rules");
        public override bool AllowsMutators => false;
        public override bool BotsUseGrid => false;
        public override string MapOptionKey(int option) => "map.lava." + Mathf.Abs(option) % Maps;
        public override bool IsRoundOver => TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1);

        Vector3 W(float x, float y, float z) => center + new Vector3(x, y, z);

        /// <summary>The lava's height over the crater floor this many seconds in</summary>
        public static float LevelAt(float seconds)
        {
            if (seconds <= Steps[0].x) return Steps[0].y;
            for (int i = 1; i < Steps.Length; i++)
            {
                if (seconds > Steps[i].x) continue;
                var a = Steps[i - 1];
                var b = Steps[i];
                float t = Mathf.InverseLerp(a.x, b.x, seconds);
                return Mathf.Lerp(a.y, b.y, t * t * (3f - 2f * t));
            }
            return Steps[^1].y;
        }

        /// <summary>Seconds to the next rise's start (0 while it rises), and whether one is still to come</summary>
        static bool NextRise(float seconds, out float wait, out bool rising)
        {
            wait = 0f;
            rising = false;
            for (int i = 1; i < Steps.Length; i++)
            {
                var a = Steps[i - 1];
                var b = Steps[i];
                if (b.y <= a.y || seconds > b.x) continue;
                if (seconds >= a.x)
                {
                    rising = true;
                    return true;
                }
                wait = a.x - seconds;
                return true;
            }
            return false;
        }

        /// <summary>Seconds of lava so far, as every machine sees it; 0 before play</summary>
        float LavaSeconds()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            if (!net || !gm || gm.Mode != this || net.Phase != LavaPhase) return 0f;
            return Mathf.Max(0f, LavaTotal - net.PhaseRemaining);
        }

        public float Level => Climb && LavaSeconds() > 0f ? PartyModeNet.Instance.LavaLevel : LevelHere(LavaSeconds());

        float LevelHere(float seconds) => Climb ? LavaClimbPath.LavaStart : LevelAt(seconds);

        public override Pose GetSpawnPose(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            if (Climb) return ClimbSpawn(rank);
            float angle = (rank + 0.5f) / count * Mathf.PI * 2f;
            // the first ramps run out along the axes: never put a car on one
            float offAxis = Mathf.Repeat(angle + Mathf.PI * 0.25f, Mathf.PI * 0.5f) - Mathf.PI * 0.25f;
            if (Mathf.Abs(offAxis) < 0.3f) angle += (offAxis < 0f ? -1f : 1f) * (0.3f - Mathf.Abs(offAxis));
            const float radius = (Tier1Half + GroundHalf) * 0.5f;
            var at = W(Mathf.Sin(angle) * radius, 0.6f, Mathf.Cos(angle) * radius);
            // side on to the middle, so everybody sets off round the crater looking for a ramp
            var toMiddle = center - at;
            return new Pose(at, ArenaKit.Flat(Vector3.Cross(Vector3.up, toMiddle)));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            if (Climb) TimeRemaining = ClimbTime;
            putBackAt.Clear();
            botWay.Clear();
            alive.Clear();
            alive.AddRange(players.Where(p => p));
            RestartClimb();
            aliveFor.Clear();
            startingPlayers = alive.Count;
            playing = false;
            hudRiseShown = -1;
            var net = PartyModeNet.Instance;
            if (!net) return;
            net.ResetCells(0);
            net.ClearFalls();
            net.SetLava(LavaClimbPath.LavaStart, 0f);
            net.ClearItems();
            net.SetPhase(0, 0f);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(LavaPhase, LavaTotal);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net) return;
            if (Climb) RunClimb(net, deltaTime);
            float level = center.y + Level;
            for (int n = alive.Count - 1; n >= 0; n--)
            {
                var p = alive[n];
                if (!p)
                {
                    alive.RemoveAt(n);
                    continue;
                }
                if (!p.IsInWorld || p.TeleportPending) continue;
                Vector3 at = p.Car && p.Car.Body ? p.Car.Body.worldCenterOfMass : p.transform.position;
                if (at.y < level + burnAbove || Fell(p, center.y - 12f) || Recipe != null && OffRoad(at))
                {
                    net.Boom(new Vector3(at.x, Mathf.Max(at.y, level), at.z), 2.2f);
                    p.SetInWorld(false);
                    alive.RemoveAt(n);
                    continue;
                }
                aliveFor[p] = aliveFor.GetValueOrDefault(p) + deltaTime;
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => alive.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            // on an endless road the highest one wins should time ever run out
            if (Climb && alive.Count > 1 && Highest() is { } highest) return new List<NetworkPlayer> { highest };
            // the last one up wins; several still up when time runs out (or none) is a draw
            return alive.Count == 1 && alive[0] ? new List<NetworkPlayer> { alive[0] } : new List<NetworkPlayer>();
        }

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, seconds) in aliveFor)
                if (p && seconds > 0f) yield return ("feat.lava.alive", "featunit.lava.alive", p, seconds);
        }

        // bots are on their way out: straight for the top
        public override BotGoal GetBotGoal(NetworkPlayer bot) =>
            !playing || !alive.Contains(bot) ? BotGoal.None : Climb ? ClimbGoal(bot) : BotGoal.DriveTo(W(0f, PeakTop, 0f), 12f);

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player && player.IsInWorld ? Loc.T("mode.lava.climb") : Loc.T("mode.lava.burnt");

        // HUD from replicated state: cars left, the next rise, the call when it comes

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        int hudRiseShown = -1;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            if (!quiet) RaceHudKit.RaiseFalls(hudFell);
            float seconds = LavaSeconds();
            int step = -1;
            if (Climb)
            {
                if (seconds >= LavaClimbPath.LavaWait) step = 1;
            }
            else
            for (int i = 1; i < Steps.Length; i++)
                if (Steps[i].y > Steps[i - 1].y && seconds >= Steps[i - 1].x) step = i;
            if (step != hudRiseShown && step >= 0 && !quiet)
                HudEvents.Raise(HudEvent.Center(new HudText("hud.lava.rise"), new HudText(Climb ? "hud.lava.rise.climb" : "hud.lava.rise.sub")));
            hudRiseShown = step;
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
            into.MapKey = MapOptionKey(MapChoice);
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            if (Climb) ClimbObjective(into);
            else if (!NextRise(LavaSeconds(), out float wait, out bool rising)) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.lava.top"));
            else if (rising) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.lava.rising"));
            else into.Chips.Add(new HudChip(wait < 5f ? HudChipKind.Warning : HudChipKind.Event, "hud.lava.next", wait));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            hud.EliminationPlate(local, into);
            if (Climb) KeepBest(local);
            if (Climb && local && local.IsInWorld) into.Sub = new HudText("hud.lava.under", Mathf.Max(0f, Mathf.Floor(OverLava(local))));
        }

        HudThreat.Pace hudPace;

        /// <summary>The climb: the lava close below, drawn behind the car.</summary>
        public override void FillHudThreats(NetworkPlayer local, List<HudThreat> into)
        {
            if (!Climb || !local || !local.IsInWorld || LavaSeconds() < LavaClimbPath.LavaWait) return;
            float over = OverLava(local);
            if (over >= 7f) return;
            float near = Mathf.InverseLerp(7f, 0.5f, over);
            into.Add(new HudThreat
            {
                Icon = HudIcon.Boost, Position = local.transform.position - local.transform.forward, Near = near, Beat = hudPace.Step(near), Words = "hud.lava.near",
            });
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (Climb || !local || !local.IsInWorld) return;
            into.Add(new HudArrow { Icon = HudIcon.Flag, Position = W(0f, PeakTop + 1f, 0f), Team = -1, Primary = true, OnScreen = true });
        }
    }
}
