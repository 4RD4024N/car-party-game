using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What one side of a chase knows of the other: a rival shows while any car of the side has it in plain view, and leaves its last place behind once it is lost. Each machine works it out from the cars it sees.</summary>
    public sealed class RivalSight
    {
        /// <summary>How far a driver makes out a car (m), and how long a lost one's last place is remembered (s).</summary>
        public const float Range = 130f, Remember = 8f;
        const float LookEvery = 0.2f, EyeHeight = 1.3f;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public struct Seen
        {
            public Vector3 Position;
            public float At;
            /// <summary>In view as of the last look.</summary>
            public bool Now;
        }

        readonly Dictionary<NetworkPlayer, Seen> seen = new();
        float lookAt;

        public void Clear()
        {
            seen.Clear();
            lookAt = 0f;
        }

        /// <summary>Looks round, a few times a second; <paramref name="shownAll"/>: the radar gives every rival away.</summary>
        public void Look(IReadOnlyList<NetworkPlayer> side, IReadOnlyList<NetworkPlayer> rivals, float now, bool shownAll)
        {
            if (now < lookAt) return;
            lookAt = now + LookEvery;
            foreach (var rival in rivals)
            {
                if (!rival) continue;
                if (!rival.IsInWorld)
                {
                    seen.Remove(rival);
                    continue;
                }
                Vector3 at = rival.transform.position;
                bool found = shownAll;
                for (int i = 0; i < side.Count && !found; i++)
                    found = side[i] && side[i].IsInWorld && InView(side[i].transform.position, at);
                if (found) seen[rival] = new Seen { Position = at, At = now, Now = true };
                else if (seen.TryGetValue(rival, out var last) && last.Now)
                {
                    last.Now = false;
                    seen[rival] = last;
                }
            }
        }

        /// <summary>Where the side believes the rival is; false once it has been lost for too long. In view: where it is now.</summary>
        public bool Knows(NetworkPlayer rival, float now, out Seen known)
        {
            if (!rival || !seen.TryGetValue(rival, out known))
            {
                known = default;
                return false;
            }
            if (known.Now) known.Position = rival.transform.position;
            return known.Now || now - known.At < Remember;
        }

        /// <summary>Nothing fixed between the two; other cars and loose things hide nobody.</summary>
        public static bool InView(Vector3 from, Vector3 to, float range = Range)
        {
            Vector3 way = to - from;
            float far = way.magnitude;
            if (far > range) return false;
            if (far < 0.5f) return true;
            int count = Physics.RaycastNonAlloc(from + Vector3.up * EyeHeight, way / far, Hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Hits[i].collider.attachedRigidbody) return false;
            return true;
        }
    }
}
