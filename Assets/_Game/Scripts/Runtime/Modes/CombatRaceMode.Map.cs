using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What a generated combat map adds (<see cref="CombatTrackData"/> next to its track set): boxes where the map puts
    /// them, boost pads, and the off-course rule: a car that leaves the road's corridor is warned, and after a while put
    /// back on the road. Maps without the data play as before.
    /// </summary>
    public partial class CombatRaceMode
    {
        [Header("Generated maps")]
        [Tooltip("A car further than this past the road's edge is off course (m).")]
        [SerializeField] float offCourseBeyond = 30f;
        [Tooltip("Off course this long and the car is put back on the road (s).")]
        [SerializeField] float offCourseSeconds = 10f;
        [Tooltip("A boost pad's push along the road (m/s) and the share of a tank it fills.")]
        [SerializeField] float padPush = 7f;
        [SerializeField] float padBoost = 0.25f;
        [SerializeField] float padCooldown = 1.5f;

        readonly Dictionary<NetworkPlayer, float> offCourseFor = new();
        readonly Dictionary<(NetworkPlayer, int), float> padUsed = new();
        float mapCheckAt;
        float localOffSince = -1f;

        const float MapCheckInterval = 0.25f;
        const float RewardMysteryChance = 0.6f;

        CombatTrackData MapData
        {
            get
            {
                var set = TrackSet;
                return set ? set.GetComponent<CombatTrackData>() : null;
            }
        }

        /// <summary>Host: the map's own box spots, if it gives any.</summary>
        bool PlaceMapPickups()
        {
            var data = MapData;
            if (!data || data.Spots.Length == 0) return false;
            foreach (var spot in data.Spots)
            {
                var position = spot.position;
                if (!spot.airborne)
                {
                    if (CombatRaceNet.GroundBelow(position + Vector3.up * 6f, 20f, out float ground)) position.y = ground;
                    position += Vector3.up * 1.3f;
                }
                float mystery = spot.kind == CombatTrackData.SpotKind.Reward ? RewardMysteryChance : Weapons.MysteryChance;
                pickups.Add(new Pickup { position = position, type = Weapons.Pick(Random.value), mystery = Random.value < mystery, active = true });
            }
            offCourseFor.Clear();
            padUsed.Clear();
            return true;
        }

        void TickMap(float deltaTime)
        {
            var data = MapData;
            if (!data || Players == null) return;
            TickPads(data);
            TickFalls(data);
            if (clock < mapCheckAt) return;
            float step = clock - (mapCheckAt - MapCheckInterval);
            mapCheckAt = clock + MapCheckInterval;
            if (!data.HasCorridor) return;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending)
                {
                    if (p) offCourseFor.Remove(p);
                    continue;
                }
                if (data.PastRoad(p.transform.position) <= offCourseBeyond)
                {
                    offCourseFor.Remove(p);
                    continue;
                }
                float off = offCourseFor.GetValueOrDefault(p) + Mathf.Min(step, 1f);
                if (off < offCourseSeconds)
                {
                    offCourseFor[p] = off;
                    continue;
                }
                offCourseFor.Remove(p);
                PutOnRoad(p);
            }
        }

        // under a bridge: back to the last gate, as for a fall off the map
        void TickFalls(CombatTrackData data)
        {
            if (!data.HasFalls) return;
            foreach (var p in Players)
                if (p && p.IsInWorld && !p.TeleportPending && data.Fallen(p.transform.position))
                {
                    offCourseFor.Remove(p);
                    OnRespawnRequested(p);
                }
        }

        void TickPads(CombatTrackData data)
        {
            if (data.Pads.Length == 0) return;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                int pad = data.PadAt(p.transform.position);
                if (pad < 0) continue;
                var key = (p, pad);
                if (padUsed.TryGetValue(key, out float at) && clock - at < padCooldown) continue;
                padUsed[key] = clock;
                p.Knock(data.Pads[pad].forward * padPush, 0f);
                p.AddBoost(padBoost);
            }
        }

        /// <summary>Every machine, for its own car: the corridor is the same everywhere, so the warning needs nothing synced.</summary>
        (HudText main, HudText sub) OffCourseCue(NetworkPlayer local)
        {
            var data = MapData;
            bool off = data && data.HasCorridor && data.PastRoad(local.transform.position) > offCourseBeyond;
            if (!off)
            {
                localOffSince = -1f;
                return default;
            }
            if (localOffSince < 0f) localOffSince = Time.time;
            float left = Mathf.Max(0f, offCourseSeconds - (Time.time - localOffSince));
            return (new HudText("hud.combat.offcourse"), new HudText("hud.combat.offcourse.sub", Mathf.Ceil(left)));
        }
    }
}
