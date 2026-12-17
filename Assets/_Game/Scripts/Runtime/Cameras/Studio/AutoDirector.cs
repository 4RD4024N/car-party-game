using System.Collections.Generic;
using System.Linq;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>The studio's auto mode: picks a car and a shot, holds it a few seconds, and cuts to a moment (a crash, a big jump,
    /// a fight, a win) as it happens. Fast cars get the tracking, chase and roadside shots, slow ones the orbit and the heli</summary>
    public class AutoDirector
    {
        // every shot is in both sets; the car's speed only changes how likely each is
        static readonly StudioShot[] Shots =
            { StudioShot.Tracking, StudioShot.Heli, StudioShot.FrontChase, StudioShot.Wheel, StudioShot.Tripod, StudioShot.Drone, StudioShot.Orbit };
        static readonly float[] MovingWeight = { 3f, 2f, 2.2f, 1.4f, 2.2f, 2.4f, 0.8f };
        static readonly float[] StillWeight = { 1f, 1.5f, 1f, 1f, 1.5f, 1.5f, 3f };
        const float MovingSpeed = 6f;
        // a glide, not a cut, between two shots that both follow the car; this often
        const float GlideChance = 0.45f, GlideTime = 1.2f;
        readonly Queue<StudioShot> recent = new();

        float cutAt = float.NegativeInfinity, holdUntil;
        HighlightFeed.Moment? pending;
        StudioShot lastShot = StudioShot.Auto;

        public string Reason { get; private set; } = string.Empty;

        public void Begin()
        {
            holdUntil = 0f;
            pending = null;
            HighlightFeed.Raised -= OnMoment;
            HighlightFeed.Raised += OnMoment;
        }

        public void End() => HighlightFeed.Raised -= OnMoment;

        void OnMoment(HighlightFeed.Moment moment)
        {
            if (moment.Weight < 1.5f || !moment.Player || !moment.Player.IsInWorld) return;
            if (pending == null || moment.Weight >= pending.Value.Weight) pending = moment;
        }

        /// <summary>Every frame: cuts when the shot has run its time, or for a moment once the shot has been up a little while.</summary>
        public void Tick(StudioCam cam)
        {
            float now = Time.unscaledTime;
            if (pending is { } moment && now - cutAt > 1.2f)
            {
                pending = null;
                CutToMoment(cam, moment);
                return;
            }
            bool targetGone = !cam.Target || !cam.Target.IsInWorld;
            if (now < holdUntil && !targetGone) return;
            Cut(cam, PickTarget(cam), now);
        }

        void CutToMoment(StudioCam cam, HighlightFeed.Moment moment)
        {
            var target = moment.Player;
            StudioShot shot;
            switch (moment.Kind)
            {
                // a crash or a landing from beside it, a camera standing there
                case HighlightFeed.Kind.Crash:
                case HighlightFeed.Kind.Air:
                    float roll = Random.value;
                    shot = roll < 0.5f ? StudioShot.Tripod : roll < 0.8f ? StudioShot.Orbit : StudioShot.Drone;
                    break;
                case HighlightFeed.Kind.Duel:
                    shot = Random.value < 0.5f ? StudioShot.Tracking : StudioShot.Heli;
                    break;
                default:
                    shot = StudioShot.Orbit;
                    break;
            }
            Reason = HighlightFeed.KindName(moment.Kind);
            Apply(cam, target, shot, moment.Position, 0f);
            holdUntil = Time.unscaledTime + Random.Range(3.5f, 5.5f);
        }

        void Cut(StudioCam cam, NetworkPlayer target, float now)
        {
            if (!target)
            {
                holdUntil = now + 1f;
                return;
            }
            float speed = target.Car ? target.Car.Velocity.magnitude : 0f;
            var weights = speed > MovingSpeed ? MovingWeight : StillWeight;
            var shot = Weighted(Shots, weights, recent);
            Reason = string.Empty;
            // roadside: stood ahead of the car, by its path, so it comes past
            Vector3 at = target.transform.position;
            if (shot == StudioShot.Tripod && target.Car)
                at += target.Car.Velocity * Random.Range(1.6f, 2.6f);
            // same car, two following shots: glide across; a new car or a camera standing still: cut
            bool glide = target == cam.Target && Follows(lastShot) && Follows(shot) && Random.value < GlideChance;
            Apply(cam, target, shot, at, glide ? GlideTime : 0f);
            holdUntil = now + Random.Range(3.5f, 7f);
        }

        static bool Follows(StudioShot shot) => shot is not StudioShot.Tripod and not StudioShot.Auto;

        void Apply(StudioCam cam, NetworkPlayer target, StudioShot shot, Vector3 near, float blend)
        {
            cutAt = Time.unscaledTime;
            lastShot = shot;
            recent.Enqueue(shot);
            while (recent.Count > 3) recent.Dequeue();
            cam.Target = target;
            cam.CutTo(shot, blend);
            if (shot == StudioShot.Tripod) cam.StandTripodNear(near, target);
        }

        // the last three shots are less likely, the very last one least
        static StudioShot Weighted(StudioShot[] shots, float[] weights, Queue<StudioShot> avoid)
        {
            float Weight(int i)
            {
                float w = weights[i];
                int n = 0;
                foreach (var s in avoid)
                {
                    n++;
                    if (s == shots[i]) w *= n == avoid.Count ? 0.15f : 0.5f;
                }
                return w;
            }
            float total = 0f;
            for (int i = 0; i < shots.Length; i++) total += Weight(i);
            float pick = Random.value * total;
            for (int i = 0; i < shots.Length; i++)
            {
                pick -= Weight(i);
                if (pick <= 0f) return shots[i];
            }
            return shots[^1];
        }

        // the cars in recent moments, the fast ones, and someone else than the last for a change
        static NetworkPlayer PickTarget(StudioCam cam)
        {
            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld && p.Car).ToList();
            if (cars.Count == 0) return null;
            float now = Time.unscaledTime;
            var score = new Dictionary<NetworkPlayer, float>();
            foreach (var p in cars) score[p] = 0.5f + p.Car.Velocity.magnitude / 25f + (p == cam.Target ? -0.4f : 0f);
            foreach (var m in HighlightFeed.Recent)
                if (m.Player && score.ContainsKey(m.Player))
                    score[m.Player] += m.Weight * Mathf.Exp(-(now - m.At) / 15f);
            float total = score.Values.Sum(v => Mathf.Max(0.05f, v));
            float pick = Random.value * total;
            foreach (var (p, v) in score)
            {
                pick -= Mathf.Max(0.05f, v);
                if (pick <= 0f) return p;
            }
            return cars[0];
        }
    }
}
