using System.Collections.Generic;
using CarParty.Impact;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>One hit as the car keeps it, in its own space, for a player who joins later.</summary>
    public struct HitRecord : INetworkSerializeByMemcpy
    {
        public Vector3 point;
        public float equivalent;
        public ushort normal;
        public byte slide, speed, surface, kind;
    }

    /// <summary>The same damage on every machine: hits arrive in car space, the owner says which pieces are off, and a late
    /// joiner is given the hits so far.</summary>
    public partial class CarDamage
    {
        const int MostRemembered = 48;   // past this the lightest is forgotten
        const float BlastLasts = 1.5f;   // s after a blast in which a wheel the owner lost is thrown as hard as the rest

        readonly List<HitRecord> taken = new();
        float blastUntil;

        /// <summary>Another player's car: its pieces come off when its owner says so, not from the hits seen here.</summary>
        public bool FollowsOwner { get; set; }
        /// <summary>Catching up with old damage: no sound, shards or flying pieces.</summary>
        public bool Quiet { get; private set; }
        /// <summary>Counts the bodies taken so far (a new one is whole).</summary>
        public int Builds { get; private set; }
        public bool HasBody => parts.Count > 0;
        public HitRecord[] Taken => taken.ToArray();

        /// <summary>The pieces that are off, a bit for each CarPiece.</summary>
        public uint LostPieces
        {
            get
            {
                uint lost = 0;
                foreach (var panel in panels)
                    if (panel.off) lost |= 1u << (int)panel.piece;
                return lost;
            }
        }

        void Remember(in ImpactEvent e)
        {
            if (Quiet || e.equivalent < Settings.minImpact) return;
            var local = e;
            local.normal = transform.InverseTransformDirection(e.normal);
            var hit = new HitRecord { point = transform.InverseTransformPoint(e.point), equivalent = e.equivalent };
            local.ToNetwork(out hit.normal, out hit.slide, out hit.speed, out hit.surface, out hit.kind);
            taken.Add(hit);
            if (taken.Count <= MostRemembered) return;
            int lightest = 0;
            for (int i = 1; i < taken.Count; i++)
                if (taken[i].equivalent < taken[lightest].equivalent) lightest = i;
            taken.RemoveAt(lightest);
        }

        /// <summary>The owner's pieces changed: what it newly lost comes off here too, and none lost puts them all back.</summary>
        public void MatchPieces(uint before, uint now)
        {
            if (now == 0)
            {
                if (LostPieces != 0) MendPanels();
                return;
            }
            foreach (var panel in panels.ToArray())
            {
                uint bit = 1u << (int)panel.piece;
                if (panel.off || (now & bit) == 0 || (before & bit) != 0) continue;
                blastThrow = !Quiet && Time.time < blastUntil ? 0.8f : 0f;
                if (panel.wheel) LoseWheel(panel);
                else TearOff(panel, default);
                blastThrow = 0f;
            }
        }

        /// <summary>The pieces already gone when this body was built or this player came: taken off without a show.</summary>
        public void MatchPiecesQuietly(uint now)
        {
            Quiet = true;
            try { MatchPieces(0, now); }
            finally { Quiet = false; }
        }

        /// <summary>The whole state from the host, for a player who joined after the crashes.</summary>
        public void CatchUp(HitRecord[] hits, uint lost, float maxSpeed)
        {
            if (hits == null || hits.Length > MostRemembered || !HasBody) return;
            Repair();
            Quiet = true;
            try
            {
                foreach (var hit in hits)
                {
                    if (!ImpactEvent.TryFromNetwork(hit.point, hit.equivalent, hit.normal, hit.slide, hit.speed, hit.surface,
                            hit.kind, maxSpeed, out var e)) continue;
                    e.point = transform.TransformPoint(e.point);
                    e.normal = transform.TransformDirection(e.normal);
                    Hit(e);
                }
                MatchPieces(0, lost);
            }
            finally { Quiet = false; }
            taken.Clear();
            taken.AddRange(hits);
        }
    }
}
