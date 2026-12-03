using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Per-machine HUD state for the race modes, from replicated state only: value and input change events, still and jump timers, place arrows, finish times. One per mode; resets on a new round</summary>
    public sealed class RaceHudKit
    {
        const float JumpMetres = 20f;

        readonly Dictionary<ulong, int> values = new();
        readonly Dictionary<ulong, bool> inputs = new();
        readonly Dictionary<ulong, float> doneAt = new();
        readonly Dictionary<ulong, bool> inWorld = new();
        int observedFrame = -1, round = -1;
        float roundStart, lastTick;
        Vector3 lastLocal;
        bool hasLocal;
        int shownRank, trend;
        ulong leaderId = ulong.MaxValue;
        float trendUntil;

        /// <summary>True from the <see cref="Begin"/> that started a new round until the next one: the mode clears its own counts.</summary>
        public bool FreshRound { get; private set; }

        public float StillFor { get; private set; }

        public float IntoRound => Time.time - roundStart;

        /// <summary>Once per frame, before observations: false if already done this frame or not playing. A new round clears everything first</summary>
        public bool Begin(GameMode mode)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != mode || gm.State != GameState.Playing)
            {
                round = -1;
                return false;
            }
            if (observedFrame == Time.frameCount) return false;
            observedFrame = Time.frameCount;
            FreshRound = gm.RoundNumber != round;
            if (FreshRound)
            {
                round = gm.RoundNumber;
                values.Clear();
                inputs.Clear();
                doneAt.Clear();
                inWorld.Clear();
                roundStart = lastTick = Time.time;
                hasLocal = false;
                StillFor = 0f;
                shownRank = trend = 0;
                leaderId = ulong.MaxValue;
                trendUntil = 0f;
            }
            return true;
        }

        /// <summary>player's value moved since the last ask (first sight is not a change); before is the old value</summary>
        public bool Changed(NetworkPlayer player, int value, out int before)
        {
            ulong id = player.NetworkObjectId;
            bool seen = values.TryGetValue(id, out before);
            values[id] = value;
            return seen && before != value;
        }

        public bool Stalled(NetworkPlayer player)
        {
            ulong id = player.NetworkObjectId;
            bool now = player.InputEnabled;
            bool seen = inputs.TryGetValue(id, out bool before);
            inputs[id] = now;
            return seen && before && !now;
        }

        public void MarkDone(NetworkPlayer player, bool done)
        {
            if (done && !doneAt.ContainsKey(player.NetworkObjectId)) doneAt[player.NetworkObjectId] = IntoRound;
        }

        /// <summary>Seconds into the round player came in; -1 if not yet</summary>
        public float DoneAt(NetworkPlayer player) => player && doneAt.TryGetValue(player.NetworkObjectId, out float t) ? t : -1f;

        /// <summary>True if the local car jumped further than driving allows (reset, checkpoint, start); also accumulates StillFor</summary>
        public bool TrackLocal(NetworkPlayer local)
        {
            float dt = Mathf.Clamp(Time.time - lastTick, 0f, 0.25f);
            lastTick = Time.time;
            if (!local || !local.IsInWorld)
            {
                hasLocal = false;
                StillFor = 0f;
                return false;
            }
            Vector3 position = local.transform.position;
            bool jumped = hasLocal && (position - lastLocal).sqrMagnitude > JumpMetres * JumpMetres;
            lastLocal = position;
            hasLocal = true;
            bool still = local.Car && Mathf.Abs(local.Car.ForwardSpeed) < 1f && local.InputEnabled;
            StillFor = still && !jumped ? StillFor + dt : 0f;
            return jumped;
        }

        /// <summary>+1 for a moment after the local car moved up a place, -1 down, 0 otherwise.</summary>
        public int Trend(int rank)
        {
            if (shownRank > 0 && rank > 0 && rank != shownRank)
            {
                trend = rank < shownRank ? 1 : -1;
                trendUntil = Time.time + 1.5f;
            }
            shownRank = rank;
            return Time.time < trendUntil ? trend : 0;
        }

        /// <summary>True once when the round's leader changes (not for the first one seen, not nobody)</summary>
        public bool LeaderChanged(NetworkPlayer leader)
        {
            ulong id = leader ? leader.NetworkObjectId : ulong.MaxValue;
            bool changed = leaderId != ulong.MaxValue && leader && id != leaderId;
            if (leader) leaderId = id;
            return changed;
        }


        public static int Standing
        {
            get
            {
                int n = 0;
                foreach (var p in NetworkPlayer.All) if (p && p.IsInWorld) n++;
                return n;
            }
        }

        /// <summary>Each car's fall, once: in the world at the last look and out now is out (time noted, see DoneAt); fellNow gets those</summary>
        public void ObserveFalls(List<NetworkPlayer> fellNow)
        {
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                ulong id = p.NetworkObjectId;
                bool now = p.IsInWorld;
                bool seen = inWorld.TryGetValue(id, out bool was);
                inWorld[id] = now;
                if (!seen || !was || now || doneAt.ContainsKey(id)) continue;
                doneAt[id] = IntoRound;
                fellNow?.Add(p);
            }
        }

        /// <summary>Tower row in an elimination round: standing (no place), out (place by when it fell), or watching</summary>
        public void EliminationRow(ref HudRankEntry entry)
        {
            var p = entry.Player;
            if (!p) return;
            if (p.IsInWorld)
            {
                entry.State = HudRankState.Playing;
                return;
            }
            float fell = DoneAt(p);
            if (fell < 0f)
            {
                entry.State = HudRankState.Watching;
                return;
            }
            int later = 0;
            foreach (var o in NetworkPlayer.All)
                if (o && o != p && DoneAt(o) > fell) later++;
            entry.State = HudRankState.Out;
            entry.Rank = Standing + later + 1;
        }

        /// <summary>The local player's plate in an elimination round: "5 LEFT" while standing, "OUT · 4th" once fallen.</summary>
        public void EliminationPlate(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            if (local.IsInWorld)
            {
                into.Main = new HudText("hud.elim.left", Standing);
                return;
            }
            var row = HudRankEntry.For(local);
            EliminationRow(ref row);
            if (row.State != HudRankState.Out) return;
            into.Main = new HudText("hud.elim.you");
            into.Sub = new HudText("hud.elim.place", row.Rank);
        }

        public static void RaiseFalls(List<NetworkPlayer> fell, HudIcon icon = HudIcon.Skull)
        {
            var local = NetworkPlayer.Local;
            foreach (var p in fell)
            {
                if (p == local) HudEvents.Raise(HudEvent.Center(new HudText("hud.elim.you")));
                else HudEvents.Raise(HudEvent.Feed(icon, p));
            }
        }

        /// <summary>The place a finisher's badge carries ("2." is 2); 0 without one.</summary>
        public static int BadgePlace(NetworkPlayer player)
        {
            if (!player) return 0;
            string badge = player.Badge;
            int n = 0, i = 0;
            while (i < badge.Length && char.IsDigit(badge[i])) n = n * 10 + (badge[i++] - '0');
            return n;
        }
    }
}
