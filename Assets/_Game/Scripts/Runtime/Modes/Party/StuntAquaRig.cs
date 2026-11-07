using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves and what catches on the Aquapark track (see <see cref="StuntAquaTrack"/>): inflatables bobbing on the
    /// pools, the fountain turning, streaks running down the waterfalls, and the water itself. A car that goes under a
    /// pool's surface splashes (every machine) and goes back to its checkpoint a moment later (the host, as the reset key
    /// does): the mode's own fall check looks further down than an upper pool is, so a car would sink through it.
    /// </summary>
    public class StuntAquaRig : MonoBehaviour
    {
        public struct Pool
        {
            public float minX, maxX, minZ, maxZ, surface;
            public bool Holds(Vector3 p) => p.x >= minX && p.x <= maxX && p.z >= minZ && p.z <= maxZ;
        }

        struct Floater
        {
            public Transform transform;
            public Vector3 rest;
            public float phase, spin, height;
        }

        struct Streak
        {
            public Transform transform;
            public Vector3 top;
            public float fall, offset;
        }

        const float SinkDepth = 2f;
        const float StreakSpeed = 11f;
        const float StreakLength = 3f;

        readonly List<Pool> pools = new();
        readonly List<Floater> floaters = new();
        readonly List<Streak> streaks = new();
        readonly List<Transform> spinners = new();
        readonly Dictionary<NetworkPlayer, bool> wet = new();
        Pool grounds;
        Vector3 centre;
        float reach;

        /// <summary>The whole park's lawn: a car under it is put back too (the walls and the lawn have no colliders).</summary>
        public void Configure(Pool ground, Vector3 parkCentre, float parkReach)
        {
            grounds = ground;
            centre = parkCentre;
            reach = parkReach;
        }

        public void AddPool(Pool pool) => pools.Add(pool);

        public void AddFloater(Transform floater, float phase, float spinDegrees, float height)
        {
            SurfaceLibrary.AttachToObject(floater.gameObject);
            floaters.Add(new Floater { transform = floater, rest = floater.position, phase = phase, spin = spinDegrees, height = height });
        }

        public void AddSpinner(Transform spinner)
        {
            SurfaceLibrary.AttachToObject(spinner.gameObject);
            spinners.Add(spinner);
        }

        public void AddStreak(Transform streak, Vector3 top, float fall, float offset) =>
            streaks.Add(new Streak { transform = streak, top = top, fall = fall, offset = offset });

        void Update()
        {
            var cam = Camera.main;
            if (cam && (cam.transform.position - centre).sqrMagnitude < reach * reach) Animate();
            Watch();
        }

        void Animate()
        {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var f in floaters)
            {
                if (!f.transform) continue;
                f.transform.position = f.rest + Vector3.up * (Mathf.Sin(t * 1.3f + f.phase) * f.height);
                f.transform.Rotate(Vector3.up, f.spin * dt, Space.World);
            }
            foreach (var s in spinners)
                if (s) s.Rotate(Vector3.up, 26f * dt, Space.World);
            foreach (var s in streaks)
            {
                if (!s.transform) continue;
                // Down the fall and round again, just short of the pool below.
                float span = Mathf.Max(0.1f, s.fall - StreakLength);
                float down = Mathf.Repeat(t * StreakSpeed + s.offset, span);
                s.transform.position = s.top + Vector3.down * (StreakLength * 0.5f + down);
            }
        }

        void Watch()
        {
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++)
            {
                var player = all[i];
                if (!player || !player.IsInWorld) continue;
                Vector3 position = player.transform.position;
                if (!grounds.Holds(position)) continue;

                float surface = float.MinValue;
                foreach (var pool in pools)
                    if (pool.Holds(position)) surface = Mathf.Max(surface, pool.surface);

                bool under = surface > float.MinValue && position.y < surface;
                wet.TryGetValue(player, out bool was);
                if (under && !was) Splash(new Vector3(position.x, surface, position.z));
                wet[player] = under;

                bool lost = (under && position.y < surface - SinkDepth) || position.y < grounds.surface;
                if (lost) SendBack(player);
            }
        }

        static void SendBack(NetworkPlayer player)
        {
            var network = Unity.Netcode.NetworkManager.Singleton;
            if (!network || !network.IsServer || player.TeleportPending) return;
            var game = GameManager.Instance;
            if (game && game.Mode is StuntRaceMode race) race.OnRespawnRequested(player);
        }

        static void Splash(Vector3 at)
        {
            SoundBank.PlayAt(SoundBank.Splat, at, 0.8f);
            FxBursts.Burst(at + Vector3.up * 0.4f, 4f, new Color(0.75f, 0.92f, 1f), 40);
            FxBursts.Dust(at + Vector3.up * 0.3f, 6f, new Color(0.92f, 0.97f, 1f));
        }
    }
}
