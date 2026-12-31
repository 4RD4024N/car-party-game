using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Rising lava's endless maps: a road winding up a volcano (<see cref="LavaClimbPath"/>) and those made from a recipe (<see cref="LavaTrack"/>), the lava
    /// behind ever faster. Plan and figures: docs/LavaClimb.md, docs/LavaTrackGenerator.md</summary>
    public partial class LavaMode
    {
        // no time limit: the lava, faster and faster, ends the round long before this
        const float ClimbTime = 3600f, ClimbLava = 3600f, ClimbSheet = 1000f;
        // a reset car goes back this far, not oftener than so many seconds, and only from on the road
        const float PutBackBy = 4f, PutBackEvery = 3f, BotStuck = 4f, OffRoadBelow = 3f;

        // the rain of wrecks and rocks: its first second, seconds between two at first and later on, how soon it is at its worst; seconds of shadow before one lands
        const float RainFrom = 9f, RainSlow = 1.5f, RainFast = 0.42f, RainWorst = 140f;
        public const float RainWarns = 2.4f;
        // the host tells the lava's height and speed this often
        const float TideEvery = 0.4f;

        LavaRoad road;
        LavaClimbFalls falling;
        readonly List<ClimbFall> lying = new();
        float nextFall, nextTide;
        int fallsMade, burst;
        readonly Dictionary<NetworkPlayer, float> putBackAt = new();
        readonly Dictionary<NetworkPlayer, (float best, float since)> botWay = new();

        // the crater, the volcano, then the generated ones
        static readonly LavaRecipe[] Recipes = LavaRecipe.All;
        static int Maps => 2 + Recipes.Length;
        protected override int CodeMapCount => Maps;
        /// <summary>One of the endless roads.</summary>
        bool Climb => Mathf.Abs(MapChoice) % Maps != 0;
        LavaRecipe Recipe => Mathf.Abs(MapChoice) % Maps - 2 is >= 0 and var n ? Recipes[n] : null;
        LavaRoute Route => Recipe is { } recipe ? LavaTrack.For(recipe, ClimbSeed) : LavaClimbRoute.For(ClimbSeed);
        public override bool Endless => Climb;
        public override float FullTime => Climb ? ClimbTime : roundTimeLimit;
        int lastMap = -1;

        /// <summary>Another map than last time's.</summary>
        public override int PickMapChoice()
        {
            lastMap = lastMap < 0 ? Random.Range(0, Maps) : (lastMap + Random.Range(1, Maps)) % Maps;
            return lastMap;
        }

        static int ClimbSeed => PartyModeNet.Instance ? PartyModeNet.Instance.MazeSeed : 1;

        public override void PrepareRound()
        {
            var net = PartyModeNet.Instance;
            if (!net) return;
            // the cars are placed long before the countdown: by the last round's lava the road under them would be gone
            LavaDown(net);
            if (Climb) net.SetMazeSeed(Random.Range(1, int.MaxValue));
        }

        static void LavaDown(PartyModeNet net)
        {
            net.ClearFalls();
            net.SetLava(LavaClimbPath.LavaStart, 0f);
            net.SetPhase(0, 0f);
        }

        // host: a car that got under the road before the start (its machine had none yet) is put back on it
        void LiftSunk()
        {
            foreach (var p in alive)
                if (p && p.IsInWorld && !p.TeleportPending && p.transform.position.y < GetSpawnPose(p.Slot).position.y - 2f) PlaceAtSpawn(p);
        }

        // rows of three up the first straight, facing up it
        Pose ClimbSpawn(int rank)
        {
            var spot = Route.At(24f - rank / 3 * 9f);
            return new Pose(center + spot.At((rank % 3 - 1) * 3.7f, 0.6f), Quaternion.LookRotation(spot.forward, spot.up));
        }

        float RoadOf(NetworkPlayer p, out float outBy) => Route.Along(p.transform.position - center, out outBy);

        bool OnClimb(NetworkPlayer p, out float s)
        {
            s = RoadOf(p, out float outBy);
            float over = p.transform.position.y - center.y - Route.At(s).At(outBy).y;
            return Mathf.Abs(outBy) < Route.HalfWidth(s) + 1.5f && over > -OffRoadBelow && over < 8f;
        }

        void RefreshClimb(float level)
        {
            float highest = 0f;
            foreach (var p in NetworkPlayer.All)
                if (p && p.IsInWorld) highest = Mathf.Max(highest, p.transform.position.y - center.y);
            // a car still at another map's height, not placed yet, builds nothing
            if (highest > 1500f) highest = 0f;
            road.Refresh(ClimbSeed, level, highest);
            var net = PartyModeNet.Instance;
            ReadFalls(net);
            if (falling != null) falling.Route = Route;
            falling?.Refresh(lying, net ? net.ServerNow : 0);
        }

        void ReadFalls(PartyModeNet net)
        {
            lying.Clear();
            for (int i = 0; net && i < net.FallCount; i++) lying.Add(net.Fall(i));
        }

        void RestartClimb()
        {
            nextFall = RainFrom;
            nextTide = 0f;
            fallsMade = burst = 0;
        }

        // host: the lava after the cars, and the rain of wrecks and rocks
        void RunClimb(PartyModeNet net, float deltaTime)
        {
            float seconds = LavaSeconds();
            if ((nextTide -= deltaTime) <= 0f)
            {
                nextTide = TideEvery;
                heights.Clear();
                foreach (var p in alive)
                    if (p && p.IsInWorld && !p.TeleportPending) heights.Add(p.transform.position.y - center.y);
                heights.Sort();
                float level = net.LavaLevel, leader = heights.Count > 0 ? heights[^1] : level, middle = heights.Count > 0 ? heights[(heights.Count - 1) / 2] : level;
                net.SetLava(level, LavaClimbPath.LavaSpeed(seconds, level, leader, middle));
            }
            if (seconds < nextFall) return;
            ReadFalls(net);
            // what the lava has is forgotten
            for (int i = net.FallCount - 1; i >= 0; i--)
                if (net.Fall(i).S * LavaClimbPath.Grade < net.LavaLevel - 5f) net.RemoveFall(i);
            // now and then a few on each other's heels, else no two waits alike
            if (burst == 0 && Random.value < 0.14f) burst = Random.Range(2, 5);
            float mean = Mathf.Lerp(RainSlow, RainFast, (seconds - RainFrom) / RainWorst);
            nextFall = seconds + (burst > 0 ? Random.Range(0.12f, 0.35f) : mean * Random.Range(0.35f, 1.65f));
            if (burst > 0) burst--;
            DropOne(net);
        }

        readonly List<float> heights = new();

        // host: somewhere on the road round where a car will be when it lands
        void DropOne(PartyModeNet net)
        {
            NetworkPlayer near = null;
            float s = 0f;
            for (int tries = 0; tries < 6 && !near; tries++)
            {
                var p = alive.Count > 0 ? alive[Random.Range(0, alive.Count)] : null;
                if (p && p.IsInWorld && !p.TeleportPending && OnClimb(p, out s)) near = p;
            }
            if (!near) return;
            RoadOf(near, out float lane);
            float there = s + (near.Car ? Mathf.Max(0f, near.Car.ForwardSpeed) : 0f) * RainWarns;
            for (int tries = 0; tries < 8; tries++)
            {
                // one in four at the car itself, the others about it and up the road
                bool aimed = Random.value < 0.25f;
                float at = there + (aimed ? Random.Range(-3f, 6f) : Random.Range(-14f, 60f)), half = Route.HalfWidth(at);
                bool wreck = Random.value < (Recipe?.wrecks ?? 0.45f);
                var fall = new ClimbFall
                {
                    Id = fallsMade, Kind = wreck ? (byte)Random.Range(0, 2) : (byte)Random.Range(2, 4), S = at, Turn = Random.Range(-180f, 180f),
                    Size = wreck ? 1f : Random.Range(1.9f, 3.9f), Lands = net.ServerNow + RainWarns, Breaks = !wreck && Random.value < 0.3f,
                };
                // the last tries, and all on the one-car road, are rocks that burst: nothing may stop up the way
                if (tries > 4 || Route.Slim(at) > 0f)
                {
                    fall.Kind = (byte)Random.Range(2, 4);
                    fall.Size = Mathf.Min(half * 0.9f, Random.Range(1.6f, 2.6f));
                    fall.Breaks = true;
                }
                float most = Mathf.Max(0f, half - LavaClimbHazards.HalfAcross(fall));
                fall.Out = aimed ? Mathf.Clamp(lane, -most, most) : Random.Range(-most, most);
                if (!LavaClimbHazards.MayFall(Route, fall, lying)) continue;
                net.AddFall(fall);
                fallsMade++;
                return;
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!Climb || !playing || !player || !alive.Contains(player) || player.TeleportPending) return;
            if (Time.time < putBackAt.GetValueOrDefault(player)) return;
            // over the edge already: the lava's
            if (!OnClimb(player, out float s)) return;
            s -= PutBackBy;
            if (s * LavaClimbPath.Grade < Level + 2f) return;
            putBackAt[player] = Time.time + PutBackEvery;
            var spot = Route.At(s);
            float lane = Route.Lane(s, 0f);
            foreach (float at in new[] { lane, lane - 3f, lane + 3f })
            {
                if (Mathf.Abs(Route.Lane(s, at) - at) > 0.1f) continue;
                if (Mathf.Abs(at) > Route.HalfWidth(s) - 1.2f || Taken(player, center + spot.At(at)) || LavaClimbHazards.InTheWay(lying, s, at)) continue;
                lane = at;
                break;
            }
            player.Teleport(center + spot.At(lane, 0.6f), Quaternion.LookRotation(spot.forward, spot.up));
            player.StartRespawnGhost();
        }

        bool Taken(NetworkPlayer player, Vector3 at)
        {
            foreach (var p in alive)
                if (p && p != player && (p.transform.position - at).sqrMagnitude < 25f) return true;
            return false;
        }

        // off the edge check: it stops for every bend here, where the road turns away over nothing
        public override bool BotsMindTheEdge => !Climb;

        BotGoal ClimbGoal(NetworkPlayer bot)
        {
            float s = RoadOf(bot, out _);
            // fallen to the road a lap below: it goes on from there
            if (!botWay.TryGetValue(bot, out var way) || s > way.best + 1f || s < way.best - 60f) botWay[bot] = (s, Time.time);
            else if (Time.time - way.since > BotStuck)
            {
                OnRespawnRequested(bot);
                botWay[bot] = (s - PutBackBy, Time.time);
                return BotGoal.None;
            }
            float pace = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f, haste = Aggression(bot);
            // each its own lane, so that they come up side by side
            var ahead = Route.At(s + Mathf.Clamp(pace * 0.7f, 9f, 22f));
            const float braking = 7f, flatOut = 34f;
            float clear = Route.ToCorner(s, out float radius);
            float corner = Mathf.Min(flatOut, Mathf.Lerp(2.8f, 3.4f, haste) * Mathf.Sqrt(radius));
            float speed = Mathf.Min(flatOut, Mathf.Sqrt(corner * corner + 2f * braking * Mathf.Max(0f, clear - 4f)));
            // in file where the road is one car wide, and slower
            float slim = Route.Slim(s + Mathf.Clamp(pace * 1.2f, 10f, 30f)), lane = (bot.Slot % 3 - 1) * 2.4f * (1f - slim);
            speed = Mathf.Min(speed, Mathf.Lerp(flatOut, Mathf.Lerp(19f, 24f, haste), slim));
            // round what lies or is about to land ahead; the bold ones see it later
            double now = PartyModeNet.Instance ? PartyModeNet.Instance.ServerNow : 0;
            bool blocked = LavaClimbHazards.WayPast(Route, lying, s, Mathf.Lerp(48f, 32f, haste), now, pace, out float past, out bool wait);
            if (blocked)
            {
                lane = past;
                speed = Mathf.Min(speed, wait ? 7f : Mathf.Lerp(16f, 21f, haste));
            }
            float further = s + Mathf.Clamp(pace * 0.7f, 9f, 22f);
            return BotGoal.DriveTo(center + ahead.At(Route.Lane(further, lane)), speed, boost: clear > 35f && !blocked && slim <= 0f).AvoidingCars();
        }

        /// <summary>Metres from the lava up to the car.</summary>
        float OverLava(NetworkPlayer p) => p.transform.position.y - center.y - Level;

        NetworkPlayer Highest()
        {
            NetworkPlayer best = null;
            foreach (var p in alive)
                if (p && (!best || p.transform.position.y > best.transform.position.y)) best = p;
            return best;
        }

        // still up when time runs out: the higher the better
        public override float Placing(NetworkPlayer player) =>
            Lasted(player) + (Climb && player && alive.Contains(player) ? (player.transform.position.y - center.y) * 0.0001f : 0f);

        // the body's middle has gone under the road, or down where it is missing
        bool OffRoad(Vector3 at)
        {
            float s = Route.Along(at - center, out float outBy);
            return Route.Lost(s, outBy, at.y - center.y - Route.At(s).At(outBy).y);
        }

        // how high the local car has been on this map, this round and ever
        float highest, best = -1f;
        string bestOf;

        void KeepBest(NetworkPlayer local)
        {
            string key = "lava.best." + MapOptionKey(MapChoice);
            if (bestOf != key)
            {
                bestOf = key;
                best = PlayerPrefs.GetFloat(key, 0f);
            }
            if (LavaSeconds() <= 0f) highest = 0f;
            else if (local && local.IsInWorld && OnClimb(local, out _)) highest = Mathf.Max(highest, local.transform.position.y - center.y);
            if (highest < best + 1f) return;
            best = highest;
            PlayerPrefs.SetFloat(key, best);
        }

        void ClimbObjective(HudObjective into)
        {
            // a first round has no best to beat
            bool beaten = highest >= best - 0.5f;
            into.Counters.Add(new HudCounter
            {
                Icon = HudIcon.Flag, Key = beaten ? "hud.lava.height" : "hud.lava.height.best", Value = Mathf.Floor(Mathf.Max(0f, highest)), Max = beaten ? 0f : Mathf.Floor(best), Team = -1,
            });
            float seconds = LavaSeconds();
            if (seconds < LavaClimbPath.LavaWait) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.lava.next", LavaClimbPath.LavaWait - seconds));
            else if (NetworkPlayer.Local && NetworkPlayer.Local.IsInWorld && OverLava(NetworkPlayer.Local) < 7f)
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.lava.near"));
        }

        /// <summary>Late sun through ash: warm on the rock, dull red low down where the lava is; the road stays the clearest thing.</summary>
        void ClimbAir()
        {
            var at = new GameObject("Atmosphere");
            // with the lava, so the camera is always near
            at.transform.SetParent(lavaSheet, false);
            if (Recipe is { } r)
            {
                at.AddComponent<Fx.DriftAtmosphere>().Within(1500f).ClearToSky().Sky(r.style)
                    .Configure(r.sun, r.sunColour, r.sunPower, r.fog, r.fogThick, r.sky, r.skyLight, r.sideLight, r.groundLight, 1f);
                return;
            }
            at.AddComponent<Fx.DriftAtmosphere>().Within(1500f).ClearToSky().Sky(Fx.SkyStyle.GoldenHour)
                .Configure(new Vector3(36f, 215f, 0f), new Color(1f, 0.8f, 0.62f), 1.6f, new Color(0.47f, 0.25f, 0.16f), 0.0014f,
                    new Color(0.2f, 0.19f, 0.25f), new Color(0.5f, 0.47f, 0.52f), new Color(0.52f, 0.4f, 0.35f), new Color(0.46f, 0.22f, 0.12f), 1f);
        }

        void ClearClimb()
        {
            falling?.Clear();
            falling = null;
            road?.Clear();
            road = null;
        }
    }
}
