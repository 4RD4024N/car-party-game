using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Every machine: a crown over the match leader's car through a round (from the replicated scores; the point for knocking them out is the host's, GameManager.Bounty).
    /// It sways with the car, flies over from the last leader to a new one and comes down with a bounce.</summary>
    public class LeaderCrown : MonoBehaviour
    {
        const float Above = 2.4f, SpinSpeed = 90f;
        const float Rest = 0.7f;            // s on the last leader before it leaves them
        const float ComeDown = 0.55f, GoUp = 0.35f;
        const float SwayHz = 2.1f, SwayDamping = 0.22f, MostSway = 0.4f;

        enum Move { Waits, Flies, Falls, Sits, Leaves }

        NetworkPlayer wearer, last;
        GameObject crown;
        Move move;
        RideFeel ride;
        Vector3 from, sway, swaySpeed, size;
        float since, flight, spin, spinSpeed;

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            bool spawned = gm && gm.IsSpawned;
            bool round = spawned && gm.State is GameState.Countdown or GameState.Playing;
            var leader = round && !gm.IsFinalRound
                // the king car round has crowns of its own
                && gm.Mode && gm.Mode is not KingCarMode ? gm.MatchLeader : null;
            if (leader && !leader.IsInWorld) leader = null;
            if (!spawned || gm.State is GameState.Lobby or GameState.MatchEnd) last = null;

            if (leader && (leader != wearer || !crown)) Crown(leader);
            else if (!leader && wearer) Begin(Move.Leaves);
            wearer = leader;
            if (!crown) return;
            // between rounds the cars are moved about: nothing to fly over
            if (!round) Clear();
            else Step(Time.deltaTime);
        }

        void Crown(NetworkPlayer leader)
        {
            bool made = !crown;
            if (made)
            {
                crown = KingCarMode.Crown(leader);
                crown.transform.SetParent(transform, true);
                size = crown.transform.localScale;
            }
            if (!made)
            {
                from = crown.transform.position;
                Begin(Move.Flies);
            }
            else if (last && last != leader && last.IsInWorld) Begin(Move.Waits);
            else Begin(Move.Falls);
            if (move == Move.Flies) SetFlight(leader);
        }

        void Begin(Move next)
        {
            move = next;
            since = 0f;
            if (next is Move.Waits or Move.Falls or Move.Sits) ride = default;
            if (next == Move.Leaves && crown) from = crown.transform.position;
        }

        void SetFlight(NetworkPlayer to) =>
            flight = Mathf.Lerp(0.7f, 1.5f, Mathf.InverseLerp(5f, 90f, Vector3.Distance(from, Top(to))));

        static Vector3 Top(NetworkPlayer p) => p.transform.TransformPoint(Vector3.up * Above);

        void Step(float dt)
        {
            since += dt;
            var t = crown.transform;
            float wantSpin = SpinSpeed, grown = 1f;
            Vector3 up = Vector3.up, at = t.position;
            switch (move)
            {
                case Move.Waits:
                    if (!last || !last.IsInWorld)
                    {
                        Begin(Move.Falls);
                        goto case Move.Falls;
                    }
                    at = Carried(last, dt, out up);
                    from = at;
                    if (since < Rest) break;
                    Begin(Move.Flies);
                    SetFlight(wearer);
                    break;
                case Move.Flies:
                {
                    float k = Mathf.Clamp01(since / flight), eased = k * k * (3f - 2f * k);
                    Vector3 to = Top(wearer);
                    at = Vector3.Lerp(from, to, eased) + Vector3.up * (4f * k * (1f - k) * Mathf.Clamp(Vector3.Distance(from, to) * 0.16f, 1.5f, 9f));
                    wantSpin = SpinSpeed * 7f;
                    if (k >= 1f) Land(3f);
                    break;
                }
                case Move.Falls:
                {
                    float k = Mathf.Clamp01(since / ComeDown);
                    at = Top(wearer) + Vector3.up * (2.2f * (1f - k * k));
                    grown = Mathf.SmoothStep(0f, 1f, k * 2f);
                    wantSpin = SpinSpeed * 4f;
                    if (k >= 1f) Land(4.5f);
                    break;
                }
                case Move.Sits:
                    at = Carried(wearer, dt, out up);
                    break;
                case Move.Leaves:
                {
                    float k = since / GoUp;
                    if (k >= 1f)
                    {
                        Clear();
                        return;
                    }
                    at = from + Vector3.up * (1.6f * k * k);
                    grown = 1f - k * k;
                    wantSpin = SpinSpeed * 6f;
                    break;
                }
            }
            spinSpeed = Mathf.Lerp(spinSpeed, wantSpin, 1f - Mathf.Exp(-dt * 5f));
            spin = Mathf.Repeat(spin + spinSpeed * dt, 360f);
            t.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, spin, 0f));
            t.localScale = size * grown;
        }

        void Land(float speed)
        {
            Begin(Move.Sits);
            sway = Vector3.zero;
            swaySpeed = Vector3.down * speed;
            last = wearer;
        }

        // over the car, on a spring: left behind when it shoots off, out of a bend, up over a crest
        Vector3 Carried(NetworkPlayer by, float dt, out Vector3 up)
        {
            bool felt = ride.Read(by.transform, dt);
            Vector3 push = felt ? Vector3.ClampMagnitude(ride.accel, 25f) : Vector3.zero;
            float omega = 2f * Mathf.PI * SwayHz;
            for (float left = Mathf.Min(dt, 0.05f); left > 0f; left -= 0.01f)
            {
                float h = Mathf.Min(left, 0.01f);
                swaySpeed += (-push - sway * (omega * omega) - swaySpeed * (2f * SwayDamping * omega)) * h;
                sway += swaySpeed * h;
            }
            sway = Vector3.ClampMagnitude(sway, MostSway);
            if (!RideFeel.Finite(sway) || !RideFeel.Finite(swaySpeed)) sway = swaySpeed = Vector3.zero;
            up = (by.transform.up + Vector3.ProjectOnPlane(sway, by.transform.up) * 1.1f).normalized;
            return Top(by) + sway;
        }

        void Clear()
        {
            if (crown) Destroy(crown);
            crown = null;
            move = Move.Sits;
        }

        void OnDisable()
        {
            Clear();
            wearer = last = null;
        }
    }
}
