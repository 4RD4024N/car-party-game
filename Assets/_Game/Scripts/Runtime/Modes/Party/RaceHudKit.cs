using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The race modes' HUD helper (task M-01: the stunt race, the minefield, red light, the labyrinth): the
    /// presentation state every machine keeps for its own HUD, worked out from replicated state only (UI_HUD_PLAN 10,
    /// docs/HUD_CONTRACT.md). It sees each player's ModeValue and InputEnabled change between the HUD's asks (to raise
    /// an event once: a car in, a mine hit), measures how long the local car has stood still or jumped (a reset, a
    /// fall), keeps the ▲/▼ of a place won or lost, and when each player came in by this machine's clock.
    /// One per mode; it starts over by itself when a new round begins.
    /// </summary>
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

        /// <summary>Seconds the local car has stood (all but) still.</summary>
        public float StillFor { get; private set; }

        /// <summary>Seconds into the round by this machine's clock (from the first ask while playing).</summary>
        public float IntoRound => Time.time - roundStart;

        /// <summary>
        /// Once per frame, before the observations: false when already done this frame or not playing (nothing to
        /// observe). A new round (or a new mode) clears everything first.
        /// </summary>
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

        /// <summary>
        /// <paramref name="player"/>'s value moved since the last ask (the first sight of a player is not a change):
        /// what it was in <paramref name="before"/>.
        /// </summary>
        public bool Changed(NetworkPlayer player, int value, out int before)
        {
            ulong id = player.NetworkObjectId;
            bool seen = values.TryGetValue(id, out before);
            values[id] = value;
            return seen && before != value;
        }

        /// <summary>The host just held <paramref name="player"/>'s car (caught on red, a mine under it): its input went off.</summary>
        public bool Stalled(NetworkPlayer player)
        {
            ulong id = player.NetworkObjectId;
            bool now = player.InputEnabled;
            bool seen = inputs.TryGetValue(id, out bool before);
            inputs[id] = now;
            return seen && before && !now;
        }

        /// <summary>Notes when <paramref name="player"/> came in (the first ask that sees it done), by this machine's clock.</summary>
        public void MarkDone(NetworkPlayer player, bool done)
        {
            if (done && !doneAt.ContainsKey(player.NetworkObjectId)) doneAt[player.NetworkObjectId] = IntoRound;
        }

        /// <summary>Seconds into the round <paramref name="player"/> came in; -1: not yet (or not seen).</summary>
        public float DoneAt(NetworkPlayer player) => player && doneAt.TryGetValue(player.NetworkObjectId, out float t) ? t : -1f;

        /// <summary>
        /// The local car since the last ask: true when it jumped further than driving could take it (put back at a
        /// checkpoint, at the start). Also adds up <see cref="StillFor"/>.
        /// </summary>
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

        /// <summary>
        /// The round's leader is now <paramref name="leader"/>: true once when that is a change from another leader (not
        /// the first one seen, not nobody).
        /// </summary>
        public bool LeaderChanged(NetworkPlayer leader)
        {
            ulong id = leader ? leader.NetworkObjectId : ulong.MaxValue;
            bool changed = leaderId != ulong.MaxValue && leader && id != leaderId;
            if (leader) leaderId = id;
            return changed;
        }

        // ================= Elimination rounds (the last car standing: sumo, spleef, the number floor, tron, the bomb) =================

        /// <summary>Cars in the world now (still standing).</summary>
        public static int Standing
        {
            get
            {
                int n = 0;
                foreach (var p in NetworkPlayer.All) if (p && p.IsInWorld) n++;
                return n;
            }
        }

        /// <summary>
        /// Each car's fall, once: one in the world at the last look and out of it now is out of the round (its time noted,
        /// see <see cref="DoneAt"/>); those that just fell go into <paramref name="fellNow"/>.
        /// </summary>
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

        /// <summary>
        /// A tower row as an elimination round has it: standing (no place yet), out - its place by when it fell, the last
        /// to fall just under those standing - or watching (not in this round).
        /// </summary>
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

        /// <summary>The usual events of a fall: the local car's "OUT" in the middle, any other's in the feed.</summary>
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
