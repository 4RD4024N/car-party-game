using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The mine radar on the HUD, only a few metres round the car: every machine draws its own driver's (<see cref="UI.Hud.MineRadar"/>). The host alone knows the mines and tells each driver only those near.</summary>
    public partial class MineRaceMode
    {
        [Header("Mine radar")]
        [Tooltip("How far from the car's middle it reaches (m): short, so that a driver has to slow down to thread the mines.")]
        [SerializeField] float radarRange = 10f;
        [Tooltip("Seconds for one turn of the beam; a mine shows once the beam has passed it.")]
        [SerializeField] float radarSweep = 1f;

        const float TellEvery = 0.5f, BotLookEvery = 0.35f;
        // a bot steers two squares ahead: it needs to see that far (m)
        const float BotSees = 16f;
        // what a driver can cover between two tellings (m)
        const float TellAhead = 18f;

        readonly Dictionary<NetworkPlayer, float> botLooksAt = new();
        readonly Dictionary<NetworkPlayer, HashSet<int>> botKnown = new();
        static readonly HashSet<int> Nothing = new();
        float tellAt;

        // the local driver's, as last told
        readonly List<int> nearMines = new();

        // the retro map's numbers already say where the mines are
        bool HasRadar => marks != null && !MineRetroOn;

        public float RadarRange => radarRange;
        public float RadarSweep => radarSweep;

        void ResetRadar()
        {
            botLooksAt.Clear();
            botKnown.Clear();
            nearMines.Clear();
            tellAt = 0f;
        }

        // ---- host

        void TellMines()
        {
            if (!HasRadar || Time.time < tellAt) return;
            tellAt = Time.time + TellEvery;
            foreach (var p in Players)
                if (p && !p.IsBot && p.IsInWorld && !finished.Contains(p))
                    PartyModeNet.Instance.SendMinesNear(p.OwnerClientId, MinesNear(p.transform.position, radarRange + TellAhead).ToArray());
        }

        List<ushort> MinesNear(Vector3 from, float range)
        {
            var found = new List<ushort>();
            for (int i = 0; i < mines.Length; i++)
            {
                if (!mines[i]) continue;
                Vector3 to = minePositions[i] - from;
                if (to.x * to.x + to.z * to.z < range * range) found.Add((ushort)i);
            }
            return found;
        }

        // the way a bot takes past the mines it knows: aimed a little aside for room, slow where it has to turn or squeeze
        // (one mine sends it back to the start; measured on a model of the field, 7 in 10 get home, blown up once or twice)
        BotGoal Threading(NetworkPlayer bot, Vector3 aim, HashSet<int> known, bool sure, bool onward)
        {
            Vector3 from = bot.transform.position;
            Vector3 way = aim - from;
            way.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, way.normalized);
            float best = float.MinValue, room = RoomEnough;
            Vector3 chosen = aim;
            for (int i = 0; i < Aside.Length; i++)
            {
                Vector3 to = aim + side * Aside[i];
                float clear = Mathf.Min(RoomEnough, RoomPast(from, to, known)), worth = clear - Mathf.Abs(Aside[i]) * 0.05f;
                if (worth <= best) continue;
                best = worth;
                room = clear;
                chosen = to;
            }
            float haste = Aggression(bot);
            float speed = room < 1.7f ? 4f : !onward ? 5.5f : sure ? Mathf.Lerp(14f, 18f, haste) : Mathf.Lerp(10f, 13f, haste);
            return BotGoal.DriveTo(chosen, speed).AvoidingCars();
        }

        const float RoomEnough = 2.4f;   // m from the car's middle line to a mine
        static readonly float[] Aside = { 0f, -0.8f, 0.8f, -1.6f, 1.6f, -2.3f, 2.3f };

        // how near the straight way (and a little beyond) comes to a known mine
        float RoomPast(Vector3 from, Vector3 to, HashSet<int> known)
        {
            Vector2 a = new(from.x, from.z), ab = new Vector2(to.x, to.z) - a;
            float length = ab.sqrMagnitude, least = float.MaxValue;
            if (length < 0.01f) return least;
            foreach (int index in known)
            {
                if (!mines[index]) continue;
                Vector2 m = new Vector2(minePositions[index].x, minePositions[index].z) - a;
                float t = Mathf.Min(1.3f, Vector2.Dot(m, ab) / length);
                if (t > 0f) least = Mathf.Min(least, (m - ab * t).magnitude);
            }
            return least;
        }

        // a bot reads its radar too, but misses some: the careful ones fewer
        HashSet<int> BotRadar(NetworkPlayer bot)
        {
            if (!HasRadar || mines == null) return Nothing;
            if (!botKnown.TryGetValue(bot, out var known)) botKnown[bot] = known = new HashSet<int>();
            if (Time.time < botLooksAt.GetValueOrDefault(bot)) return known;
            botLooksAt[bot] = Time.time + BotLookEvery;
            known.Clear();
            float notices = Mathf.Lerp(0.985f, 0.94f, Aggression(bot));
            foreach (ushort index in MinesNear(bot.transform.position, BotSees))
                if (MineLane.Chance(index, Seed + bot.Slot * 7919, 77) < notices) known.Add(index);
            return known;
        }

        // ---- every machine

        void OnMinesNear(ushort[] found)
        {
            var gm = GameManager.Instance;
            nearMines.Clear();
            if (!HasRadar || !gm || gm.Mode != this) return;
            foreach (ushort index in found)
                if (index < CellCount) nearMines.Add(index);
        }

        /// <summary>For the HUD: this driver has a radar now, and the mines it was told of (their squares and places).</summary>
        public bool ReadRadar(NetworkPlayer local, List<(int index, Vector3 at)> into)
        {
            into.Clear();
            var net = PartyModeNet.Instance;
            if (!HasRadar || !net || net.CellCount != CellCount || !local || !local.IsInWorld || Over(local)) return false;
            foreach (int index in nearMines)
                if (net.Cell(index) != Blown) into.Add((index, MinePosition(index)));
            return true;
        }

        void OnEnable() => PartyModeNet.MinesNear += OnMinesNear;

        void OnDisable() => PartyModeNet.MinesNear -= OnMinesNear;
    }
}
