using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Host: each car's real speed from where it has been (a client's car is only a proxy there). Sample every tick, read <see cref="Speed"/></summary>
    public sealed class PartyMotion
    {
        readonly Dictionary<NetworkPlayer, (Vector3 position, float time, float speed)> cars = new();

        public void Clear() => cars.Clear();

        public void Forget(NetworkPlayer player) => cars.Remove(player);

        public void Sample(IEnumerable<NetworkPlayer> players)
        {
            float now = Time.time;
            foreach (var p in players)
            {
                if (!p) continue;
                Vector3 position = p.transform.position;
                if (!cars.TryGetValue(p, out var last) || p.TeleportPending)
                {
                    cars[p] = (position, now, 0f);
                    continue;
                }
                float dt = now - last.time;
                if (dt < 0.1f) continue;
                Vector3 moved = position - last.position;
                moved.y = 0f;
                float speed = moved.magnitude / dt;
                // a jump of many metres is a teleport, not speed
                if (speed > 80f) speed = 0f;
                cars[p] = (position, now, Mathf.Lerp(last.speed, speed, 0.6f));
            }
        }

        /// <summary>m/s over the last ~0.1 s (0 if not sampled yet)</summary>
        public float Speed(NetworkPlayer player) => player && cars.TryGetValue(player, out var c) ? c.speed : 0f;
    }
}
