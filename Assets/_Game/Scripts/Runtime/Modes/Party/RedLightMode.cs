using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>Medusa: drive up to her while she looks away. When her eyes kindle she is turning round; whoever moves while she looks is turned to stone and goes
    /// back to the start. First over the goal at her feet scores. The host owns her phase (PartyModeNet.SetPhase) and judges movement from the speed it sees.</summary>
    public partial class RedLightMode : GameMode
    {
        [Header("Map")]
        [SerializeField] Vector3 center = new(-2600f, 300f, -1400f);

        [Header("Her eyes: away (green), turning (amber), on the players (red)")]
        [SerializeField] Vector2 greenSeconds = new(2.2f, 6f);
        [SerializeField] float amberSeconds = 1.5f;
        [SerializeField] Vector2 redSeconds = new(2.5f, 4.5f);
        [Tooltip("Seconds into her look before moving counts (braking, the network's delay).")]
        [SerializeField] float grace = 0.4f;
        [Tooltip("Moving faster than this while she looks (m/s) for a moment is caught.")]
        [SerializeField] float stillSpeed = 1.6f;
        [Tooltip("Rolling further than this (m) over one look, however slowly, is caught too: no creeping up on her.")]
        [SerializeField] float creepDistance = 1.8f;
        [Tooltip("The chance that she only pretends and turns away again (never twice in a row).")]
        [SerializeField, Range(0f, 1f)] float fakeOutChance = 0.25f;
        [SerializeField] float caughtStall = 1.4f;
        [Tooltip("Seconds the others get to finish once the first car is in.")]
        [SerializeField] float afterFirst = 15f;

        public const int Idle = 0, Green = 1, Amber = 2, Red = 3;

        /// <summary>The phase's pick when she only pretended to turn</summary>
        const int FakeOut = 1;

        readonly List<NetworkPlayer> finished = new();
        readonly Dictionary<NetworkPlayer, float> movingFor = new();
        readonly Dictionary<NetworkPlayer, float> stalledUntil = new();
        readonly Dictionary<NetworkPlayer, int> caughtCount = new();
        // where each car stood when she began this look: rolling far from it is moving, however slowly
        readonly Dictionary<NetworkPlayer, Vector3> redAnchor = new();
        float phaseEndsAt, phaseStartedAt;
        int phase;
        bool playing, lastAmberFaked;

        int shownPhase = -1;

        public override string DisplayName => Loc.T("mode.redlight.name");

        public override string Instructions =>
            Loc.T("mode.redlight.rules");

        // who crossed the line, and how far up the strip everyone was at the end (ModeValue 0..100 %)
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("feat.redlight.finish", "featunit.redlight.finish", p, 1f);
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p && p.ModeValue > 0))
                yield return ("feat.redlight.progress", "featunit.redlight.progress", p, p.ModeValue);
        }

        public override bool IsRoundOver
        {
            get
            {
                if (TimeRemaining <= 0f) return true;
                if (!playing) return false;
                var racing = (Players ?? new List<NetworkPlayer>()).Where(p => p && p.IsInWorld).ToList();
                return racing.Count > 0 && racing.All(finished.Contains);
            }
        }

        /// <summary>A color of SplashStone: whose car it was and which way it stood.</summary>
        static int StoneCode(int slot, float yaw) => Mathf.Abs(slot) | (Mathf.RoundToInt(Mathf.Repeat(yaw, 360f)) << 8);

        /// <summary>This machine: when its own car was last turned to stone (Time.time), for the HUD; below 0 never.</summary>
        public float StonedAt { get; private set; } = -1f;

        void OnEnable() => PartyModeNet.Splashed += OnSplash;
        void OnDisable() => PartyModeNet.Splashed -= OnSplash;

        void OnSplash(byte kind, Vector3 point, float size, int color)
        {
            if (kind != PartyModeNet.SplashStone || !medusa) return;
            var caught = NetworkPlayer.All.FirstOrDefault(p => p && p.Slot == (color & 255));
            bool mine = caught && caught == NetworkPlayer.Local;
            if (mine) StonedAt = Time.time;
            medusa.Petrify(caught ? caught.Car : null, point, color >> 8, mine);
        }

        void Update()
        {
            if (!medusa) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            int now = mine && gm.State == GameState.Playing ? net.Phase : Idle;
            if (now != shownPhase)
            {
                if (shownPhase >= 0 && mine)
                {
                    if (now == Green) SoundBank.Play2D(SoundBank.Go, 0.5f);
                    else if (now == Amber) SoundBank.Play2D(SoundBank.Hiss, 0.9f);
                    else if (now == Red) SoundBank.Play2D(SoundBank.Gaze, 0.85f);
                }
                shownPhase = now;
            }
            medusa.Look(now);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            finished.Clear();
            movingFor.Clear();
            stalledUntil.Clear();
            caughtCount.Clear();
            redAnchor.Clear();
            StonedAt = -1f;
            playing = false;
            lastAmberFaked = false;
            SetLight(Idle, 0f);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            SetLight(Green, Random.Range(greenSeconds.y * 0.8f, greenSeconds.y * 1.2f));
        }

        void SetLight(int value, float seconds, int picked = 0)
        {
            phase = value;
            phaseStartedAt = Time.time;
            phaseEndsAt = Time.time + seconds;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(value, seconds, picked);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing) return;
            float now = Time.time;
            if (now >= phaseEndsAt)
            {
                if (phase == Green) SetLight(Amber, amberSeconds);
                else if (phase == Amber)
                {
                    // now and then she turns away again; her turning itself is never judged, so braking costs little
                    lastAmberFaked = !lastAmberFaked && Random.value < fakeOutChance;
                    if (lastAmberFaked) SetLight(Green, Random.Range(greenSeconds.x, greenSeconds.y), FakeOut);
                    else SetLight(Red, Random.Range(redSeconds.x, redSeconds.y));
                }
                else SetLight(Green, Random.Range(greenSeconds.x, greenSeconds.y));
            }
            bool watching = phase == Red && now - phaseStartedAt >= grace;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                if (stalledUntil.TryGetValue(p, out float until))
                {
                    if (now < until) continue;
                    stalledUntil.Remove(p);
                    p.SetInputEnabled(true);
                }
                if (p.TeleportPending || finished.Contains(p))
                {
                    redAnchor.Remove(p);
                    continue;
                }
                if (OffRoute(p.transform.position))
                {
                    SendBack(p, false);
                    continue;
                }
                if (PastFinish(p.transform.position))
                {
                    finished.Add(p);
                    p.SetModeValue(100);
                    if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                    continue;
                }
                p.SetModeValue(RoutePercent(p.transform.position));

                if (!watching)
                {
                    movingFor[p] = 0f;
                    redAnchor.Remove(p);
                    continue;
                }
                Vector3 velocity = p.Car ? p.Car.Velocity : Vector3.zero;
                velocity.y = 0f;
                float moving = movingFor.GetValueOrDefault(p);
                moving = velocity.magnitude > stillSpeed ? moving + deltaTime : Mathf.Max(0f, moving - deltaTime * 2f);
                movingFor[p] = moving;
                // creeping under the speed limit still adds up: a few metres over one look is moving
                Vector3 position = p.transform.position;
                if (!redAnchor.TryGetValue(p, out Vector3 anchor)) redAnchor[p] = anchor = position;
                Vector3 crept = position - anchor;
                crept.y = 0f;
                if (moving > 0.15f || crept.sqrMagnitude > creepDistance * creepDistance) SendBack(p, true);
            }
        }

        // caught moving or off the road: back to the start, held a moment
        void SendBack(NetworkPlayer p, bool caught)
        {
            var net = PartyModeNet.Instance;
            if (caught && net) net.Splash(PartyModeNet.SplashStone, p.transform.position, 3f, StoneCode(p.Slot, p.transform.eulerAngles.y));
            caughtCount[p] = caughtCount.GetValueOrDefault(p) + (caught ? 1 : 0);
            movingFor[p] = 0f;
            redAnchor.Remove(p);
            PlaceAtSpawn(p);
            p.SetModeValue(0);
            p.SetInputEnabled(false);
            stalledUntil[p] = Time.time + caughtStall;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finished.Remove(player);
            movingFor.Remove(player);
            stalledUntil.Remove(player);
            caughtCount.Remove(player);
            redAnchor.Remove(player);
            botReaction.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var p in stalledUntil.Keys.Where(p => p)) p.SetInputEnabled(true);
            stalledUntil.Clear();
            SetLight(Idle, 0f);
            if (finished.Count > 0) return new List<NetworkPlayer> { finished[0] };
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = all.Count > 0 ? all.Max(p => p.ModeValue) : 0;
            return best > 0 ? all.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            return through >= 0 ? 1000f - through : player ? player.ModeValue : 0f;
        }


        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudLastPhase = -1;
        float hudStalledAt = -1f;

        public override HudArchetype HudLayout => HudArchetype.Race;

        /// <summary>Any machine: what she does as the HUD shows it: Green (away), Amber (turning), Red (looking), or Idle outside a round</summary>
        public int HudLight
        {
            get
            {
                var net = PartyModeNet.Instance;
                var gm = GameManager.Instance;
                return net && gm && gm.Mode == this && gm.State == GameState.Playing ? net.Phase : Idle;
            }
        }

        static bool Over(NetworkPlayer p) => p && p.ModeValue >= 100;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(Over).OrderBy(p => hud.DoneAt(p) < 0f ? float.MaxValue : hud.DoneAt(p)));
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld && !Over(p)).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet)
            {
                hudStalledAt = -1f;
                hudLastPhase = -1;
            }
            var local = NetworkPlayer.Local;
            var net = PartyModeNet.Instance;
            int phase = net ? net.Phase : Idle;
            if (!quiet && hudLastPhase == Amber && phase == Green && net.Pick == FakeOut && local && !Over(local))
                HudEvents.Raise(HudEvent.Center(new HudText("hud.redlight.fakeout"), new HudText("hud.redlight.fakeout.sub")));
            hudLastPhase = phase;

            bool anyOver = NetworkPlayer.All.Any(p => hud.DoneAt(p) >= 0f);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool over = Over(p);
                bool newlyOver = over && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, over);
                if (newlyOver && !quiet)
                {
                    HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                    if (!anyOver && p != local && local && !Over(local))
                        HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                            new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                    anyOver = true;
                }
                if (!hud.Stalled(p) || quiet || !p.IsInWorld) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Eye, p));
                if (p != local) continue;
                hudStalledAt = Time.time;
                HudEvents.Raise(HudEvent.Center(new HudText(StonedLately ? "hud.redlight.caught" : "hud.redlight.fell"), new HudText("hud.redlight.caught.sub")));
            }
        }

        bool StonedLately => StonedAt >= 0f && Time.time - StonedAt < caughtStall + 0.5f;

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var order = HudOrder();
            int index = order.IndexOf(player);
            if (Over(player))
            {
                entry.Rank = index + 1;
                entry.State = HudRankState.Finished;
                entry.Progress = 1f;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.state.finished";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            int first = index;
            while (first > 0 && !Over(order[first - 1]) && order[first - 1].ModeValue == player.ModeValue) first--;
            entry.Rank = first + 1;
            entry.Kind = HudValueKind.Metres;
            entry.Value = player.ModeValue / 100f * RouteLength;
            entry.Progress = Mathf.Clamp01(player.ModeValue / 100f);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = MapOptionKey(Arena);
            var gm = GameManager.Instance;
            if (gm && NetworkPlayer.All.Any(Over))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            var order = HudOrder();
            int rank = order.IndexOf(local) + 1;
            if (Over(local))
            {
                into.Main = rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            into.Sub = new HudText("hud.race.metresleft", Mathf.Ceil((100 - local.ModeValue) / 100f * RouteLength));
            into.Trend = hud.Trend(rank);
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || local.InputEnabled || hudStalledAt < 0f) return;
            float left = 1f - (Time.time - hudStalledAt) / Mathf.Max(0.1f, caughtStall);
            if (left <= 0f) return;
            var slot = HudSlot.Make(HudIcon.Eye, null, StonedLately ? "hud.redlight.caught" : "hud.redlight.fell");
            slot.Cooldown = Mathf.Clamp01(left);
            into.Add(slot);
        }

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!local || !net || Over(local) || HudLight == Idle) return default;
            return net.Phase switch
            {
                Red => (new HudText("hud.redlight.freeze"), new HudText("hud.redlight.freeze.sub", Mathf.Ceil(net.PhaseRemaining * 10f) / 10f)),
                Amber => (default, new HudText("hud.redlight.slow")),
                _ => default,
            };
        }


        readonly Dictionary<NetworkPlayer, float> botReaction = new();
        readonly HashSet<NetworkPlayer> botStopping = new();
        int botReactionPhase = -1;
        float botReactionAt;

        // bots: race up the road while she looks away, stop after a reaction time when she turns; reckless ones sometimes roll on
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || finished.Contains(bot)) return BotGoal.None;
            if (botReactionPhase != phase)
            {
                botReactionPhase = phase;
                botReactionAt = Time.time;
                botReaction.Clear();
                botStopping.Clear();
            }
            float boldness = Aggression(bot);
            if (!botReaction.TryGetValue(bot, out float reaction))
                botReaction[bot] = reaction = (Random.Range(0.1f, 0.25f) + boldness * Random.Range(0.15f, 0.6f)) * BotDriver.ReactionScale;
            Vector3 position = bot.transform.position;
            // while she turns it keeps going only as long as it could still stop before she looks; reckless ones cut it fine
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float untilWatched = phaseEndsAt - Time.time + grace;
            bool canStillStop = untilWatched > speed / 8f * Mathf.Lerp(1.4f, 0.8f, boldness);
            bool go = phase == Green || (phase == Amber && !botStopping.Contains(bot) && Time.time - botReactionAt < reaction && canStillStop);
            if (phase == Amber && !go) botStopping.Add(bot);
            if (!go) return BotGoal.DriveTo(position + bot.transform.forward * 0.5f, 0f);
            // flat out at first; after that only as fast as it can still stop while she turns
            bool early = phase == Green && Time.time - botReactionAt < greenSeconds.x - 0.6f;
            float stoppable = 8f * Mathf.Max(0.5f, amberSeconds + grace - reaction) * Mathf.Lerp(1.1f, 1.6f, boldness);
            float pace = Mathf.Lerp(15f, 27f, boldness);
            return BotGoal.DriveTo(FinishPoint, early ? pace + 3f : Mathf.Min(pace, stoppable), boost: early && boldness > 0.4f).AvoidingCars();
        }
    }
}
