using System;
using CarParty.Audio;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The life of the birthday cake map (Taç Kapma, Map_Hill_02 - "Dev Doğum Günü Pastası"), on every machine:
    /// <list type="bullet">
    /// <item><b>The rolling cherry</b>: every <see cref="CherryEvery"/> seconds of play (the first
    /// <see cref="CherryFirst"/> s in) a 3 m cherry drops onto the top of the spiral icing ramp, wobbles there a moment
    /// (the warning: an alarm and the drop itself), then rolls down the spiral, across tier 2, down to tier 1 and off the
    /// cake's edge onto the table, shoving whatever is in its way. Its path is the model's MK_CHERRY_### markers.
    /// Every machine plays it from the round's own clock (the round's end on the server clock, which every machine
    /// shares), so all see it in the same place, and it shoves the cars each machine simulates - as
    /// <see cref="ArenaHazardView"/> does for the mode's own hazards.</item>
    /// <item><b>The candles</b> flicker (flame scale and their small lights); during the mode's gust - the
    /// "birthday blow" across the top - they lean away from the wind and all but go out, and come back after.</item>
    /// <item><b>The balloons</b> tied to the gift box sway on their strings.</item>
    /// </list>
    /// Set up by the editor's map builder (PrototypeBuilder.HillCake) through <see cref="Configure"/>.
    /// </summary>
    public class HillCakeShow : MonoBehaviour
    {
        public const float CherryEvery = 20f;     // s between two cherries
        public const float CherryFirst = 8f;      // s into the round the first one drops in
        public const float CherryRadius = 1.5f;   // m
        const float DropTime = 0.9f;              // s falling in from above the top of the spiral
        const float SettleTime = 2.6f;            // s into a run it starts rolling (the warning lasts until then)
        const float DropHeight = 24f;             // m above the start it falls from
        const float RollStart = 5f;               // m/s as it sets off
        const float RollGain = 0.6f;              // m/s² gained rolling down the spiral
        const float Gravity = 18f;                // m/s² off the cake's edge
        const float TableBrake = 3.5f;            // m/s² rolling out on the table
        const float TableTime = 3.5f;             // s on the table before it is gone (the last half second shrinking)
        const float ParkDepth = 60f;              // m under the start it waits out of sight, collider off

        [SerializeField] Transform cherry;
        [Tooltip("The cherry's path (its centre), from the top of the spiral to just past the cake's edge, world space.")]
        [SerializeField] Vector3[] path = Array.Empty<Vector3>();
        [Tooltip("Height of the cherry's centre resting on the table.")]
        [SerializeField] float tableY;
        [SerializeField] Transform[] flames = Array.Empty<Transform>();
        [SerializeField] Light[] flameLights = Array.Empty<Light>();
        [SerializeField] Transform[] balloons = Array.Empty<Transform>();

        /// <summary>Editor: the pieces it moves.</summary>
        public void Configure(Transform cherry, Vector3[] path, float tableY, Transform[] flames, Light[] flameLights, Transform[] balloons)
        {
            this.cherry = cherry;
            this.path = path ?? Array.Empty<Vector3>();
            this.tableY = tableY;
            this.flames = flames ?? Array.Empty<Transform>();
            this.flameLights = flameLights ?? Array.Empty<Light>();
            this.balloons = balloons ?? Array.Empty<Transform>();
        }

        // Path lengths, the cherry's parts, the decorations' rest poses.
        float[] along = Array.Empty<float>();
        float length;
        Rigidbody body;
        Collider cherryCollider;
        Renderer[] cherryRenderers = Array.Empty<Renderer>();
        Vector3 cherryScale = Vector3.one;
        Quaternion cherryRest = Quaternion.identity;
        Vector3[] flameScale = Array.Empty<Vector3>();
        Quaternion[] flameRotation = Array.Empty<Quaternion>();
        float[] lightIntensity = Array.Empty<float>();
        Quaternion[] balloonRotation = Array.Empty<Quaternion>();

        // The round's clock (see RoundTime), the cherry's run on show, where it is to go.
        double roundStart = double.NaN, seenAt;
        int warnedRun = -1, landedRun = -1, tableRun = -1;
        Vector3 goalPosition, lastPosition;
        Quaternion goalRotation = Quaternion.identity;
        bool shown, hasGoal, settled;

        static HillCakeShow live;
        public static bool Active => live && live.isActiveAndEnabled;
        void OnEnable() => live = this;
        void OnDisable() { if (live == this) live = null; }

        // The cake as HillCake.py builds it, from the middle of the ring. Angles as there, a = atan2(y, x) in the model;
        // the export turns it half way round (model x, y are the world's -x, -z). The spiral climbs toward smaller angles.
        const float Tier2Height = 2.5f, Tier3Height = 5f;   // above tier 1's top
        const float Tier2Radius = 16f, Tier3Radius = 8f, RampWidth = 3.6f;
        const float Ramp1Foot = 60f, Ramp1Rise = 120f, Ramp1Landing = 135f;  // foot's angle; degrees round from the foot
        const float Ramp2Foot = -99f, Ramp2Rise = 130f, Ramp2Landing = 165f;
        // The line down each ramp's clear lane (inner wall to the piped lip); the way round tier 1 and past the candles.
        const float Ramp1Line = 17.5f, Ramp2Line = 9.5f, Tier1Line = 21f, Tier2Line = 14.1f;
        const float Tier1Speed = 15f, Ramp1Speed = 12f, Tier2Speed = 11f, Ramp2Speed = 9f;

        /// <summary>
        /// Bots: the way up to a goal on the top tier. The spiral can only be entered at its foot, going clockwise (a
        /// wall and a piped lip run along its outer side, the tiers' sides along its inner), so a car goes clockwise
        /// round tier 1 to ramp 1's foot, up it, in through the gap in tier 2's rim at its landing, clockwise to ramp 2's
        /// foot, up that and in over its landing. False once the car is on the top tier (or the goal isn't up there):
        /// drive at the goal as it is. Otherwise the point to drive at, and the speed the ramp's bend takes.
        /// </summary>
        public static bool Route(Vector3 from, Vector3 ring, Vector3 goal, out Vector3 target, out float speed)
        {
            target = goal;
            speed = Tier1Speed;
            if (!Active || goal.y < ring.y - 1.2f) return false;
            float x = ring.x - from.x, z = ring.z - from.z;
            float r = Mathf.Sqrt(x * x + z * z);
            float angle = Mathf.Atan2(z, x) * Mathf.Rad2Deg;
            float height = from.y - (ring.y - Tier3Height);

            Vector3 At(float radius, float degrees, float y)
            {
                float t = degrees * Mathf.Deg2Rad;
                return new Vector3(ring.x - radius * Mathf.Cos(t), ring.y - Tier3Height + y, ring.z - radius * Mathf.Sin(t));
            }

            if (r < 5.5f && height > Tier3Height - 0.8f) return false;
            // On the top tier, not in the ring yet: slow enough to turn in (a car's turning circle is about tier 3's size).
            if (r < Tier3Radius + 0.4f && height > Tier3Height - 0.8f)
            {
                speed = 6f;
                return true;
            }

            // How far round (clockwise) from each foot: on its ramp if within the ramp's lane at the ramp's height.
            float round2 = Mathf.Repeat(Ramp2Foot - angle, 360f);
            if (r < Tier3Radius + RampWidth + 0.2f && height > Tier2Height - 0.7f && round2 < Ramp2Landing + 3f)
            {
                speed = round2 >= Ramp2Rise - 40f ? 5.5f : Ramp2Speed;
                // Near the top: slow, and from where the ramp is all but level with tier 3, on full lock for a point
                // inside it. Short of that: on up the lane.
                target = round2 >= Ramp2Rise - 12f
                    ? At(3.5f, Ramp2Foot - round2 - 50f, Tier3Height)
                        : At(Ramp2Line, Ramp2Foot - (round2 + 28f), Tier2Height + (Tier3Height - Tier2Height) * Mathf.Clamp01((round2 + 28f) / Ramp2Rise));
                return true;
            }
            float round1 = Mathf.Repeat(Ramp1Foot - angle, 360f);
            bool inRamp1Lane = r > Tier2Radius - 0.5f && r < Tier2Radius + RampWidth + 0.2f && round1 < Ramp1Landing + 3f;
            if (height > Tier2Height - 0.7f && r < Tier2Radius + RampWidth + 0.5f)
            {
                // On tier 2 (or ramp 1's landing): clockwise to ramp 2's foot, outside the candles until they are past.
                float ahead = 360f - round2 - 24f;
                speed = Tier2Speed;
                target = ahead < 0f
                    ? At(Ramp2Line, Ramp2Foot + ahead, Tier2Height + 0.2f)
                    : At(Mathf.Lerp(Ramp2Line + 0.5f, Tier2Line, Mathf.InverseLerp(6f, 40f, ahead)), Ramp2Foot + ahead, Tier2Height);
                return true;
            }
            if (inRamp1Lane)
            {
                speed = Ramp1Speed;
                // Near the top the line bends in through the gap in tier 2's rim (the landing's far end is shut).
                target = round1 >= Ramp1Rise - 15f
                    ? At(12.8f, Ramp1Foot - Ramp1Landing - 3f, Tier2Height)
                    : At(Ramp1Line, Ramp1Foot - (round1 + 20f), Tier2Height * Mathf.Clamp01((round1 + 20f) / Ramp1Rise));
                return true;
            }
            // On tier 1: clockwise round the outside of the ramp to its foot.
            float next = 360f - round1 - 20f;
            target = next < 0f
                ? At(Ramp1Line, Ramp1Foot + next, 0.2f)
                : At(Mathf.Lerp(Ramp1Line + 0.8f, Tier1Line, Mathf.InverseLerp(4f, 34f, next)), Ramp1Foot + next, 0f);
            return true;
        }

        void Awake()
        {
            along = new float[path.Length];
            for (int i = 1; i < path.Length; i++) along[i] = along[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            length = path.Length > 0 ? along[^1] : 0f;
            if (cherry)
            {
                body = cherry.GetComponent<Rigidbody>();
                cherryCollider = cherry.GetComponent<Collider>();
                cherryRenderers = cherry.GetComponentsInChildren<Renderer>(true);
                cherryScale = cherry.localScale;
                cherryRest = goalRotation = cherry.rotation;
            }
            flameScale = Array.ConvertAll(flames, f => f ? f.localScale : Vector3.one);
            flameRotation = Array.ConvertAll(flames, f => f ? f.localRotation : Quaternion.identity);
            lightIntensity = Array.ConvertAll(flameLights, l => l ? l.intensity : 0f);
            balloonRotation = Array.ConvertAll(balloons, b => b ? b.localRotation : Quaternion.identity);
            Show(false);
        }

        void Update()
        {
            float time = Time.time;
            Flicker(time);
            for (int i = 0; i < balloons.Length; i++)
            {
                if (!balloons[i]) continue;
                // Swinging about the knot on the gift box (each balloon's origin), out of step with the others.
                balloons[i].localRotation = balloonRotation[i] * Quaternion.Euler(Mathf.Sin(time * 0.37f + i * 1.3f) * 3.5f,
                    Mathf.Sin(time * 0.21f + i * 0.7f) * 6f, Mathf.Sin(time * 0.29f + i * 2.1f) * 3.5f);
            }
            if (cherry && path.Length >= 2 && RoundTime(out float t)) Cherry(t);
            else Show(false);
        }

        void FixedUpdate()
        {
            if (!body || !hasGoal || !shown) return;
            body.MovePosition(goalPosition);
            body.MoveRotation(goalRotation);
        }

        // ================= The round's clock =================

        // Seconds since this round's play began, the same on every machine: the round's end is replicated on the server
        // clock, and its length is whole seconds, so the start is the end less the length rounded from when play was
        // first seen here (a client sees it a moment late).
        bool RoundTime(out float t)
        {
            t = 0f;
            var gm = GameManager.Instance;
            var net = PartyModeNet.Instance;
            if (!gm || !gm.IsSpawned || !net || !net.IsSpawned || gm.State != GameState.Playing)
            {
                roundStart = double.NaN;
                return false;
            }
            double now = net.ServerNow;
            if (double.IsNaN(roundStart)) seenAt = now;
            float left = gm.RoundTimeRemaining;
            if (left > 0f && now - seenAt < 3.0)
            {
                double end = now + left;
                roundStart = end - Math.Round(end - seenAt);
            }
            else if (double.IsNaN(roundStart)) roundStart = seenAt;
            t = (float)(now - roundStart);
            return true;
        }

        // ================= The cherry =================

        void Cherry(float t)
        {
            float since = t - CherryFirst;
            if (since < 0f)
            {
                Show(false);
                return;
            }
            int run = Mathf.FloorToInt(since / CherryEvery);
            float u = since - run * CherryEvery;
            Vector3 start = path[0];
            Quaternion rotation = goalRotation;
            Vector3 scale = cherryScale;
            Vector3 position;

            if (warnedRun != run)
            {
                warnedRun = run;
                // (not for a run already under way when first seen here)
                if (u < DropTime) SoundBank.PlayAt(SoundBank.Alarm, start, 0.8f);
            }
            if (u < DropTime)
            {
                // Falling in onto the top of the spiral.
                float k = u / DropTime;
                position = start + Vector3.up * (DropHeight * (1f - k * k));
                lastPosition = position;
            }
            else if (u < SettleTime)
            {
                // Landed: a squash, then a wobble on the spot - it is about to go.
                if (landedRun != run)
                {
                    landedRun = run;
                    if (u < DropTime + 0.3f) SoundBank.PlayAt(SoundBank.Bump, start, 0.9f);
                }
                float w = u - DropTime;
                float squash = Mathf.Exp(-w * 6f) * Mathf.Sin(w * 28f) * 0.18f;
                scale = Vector3.Scale(cherryScale, new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f));
                position = start + Vector3.down * (CherryRadius * squash);
                Vector3 ahead = Direction(0f);
                rotation = Quaternion.AngleAxis(Mathf.Sin(w * 9f) * 9f * Mathf.Clamp01(w * 2f), Vector3.Cross(Vector3.up, ahead)) * Rest();
                lastPosition = position;
                goalRotation = rotation;
                Place(position, rotation, scale);
                return;
            }
            else
            {
                float roll = u - SettleTime;
                float s = RollStart * roll + 0.5f * RollGain * roll * roll;
                if (s <= length) position = At(s);
                else
                {
                    // Off the cake's edge: flying on, falling onto the table, rolling out on it and gone.
                    float rollEnd = (-RollStart + Mathf.Sqrt(RollStart * RollStart + 2f * RollGain * length)) / RollGain;
                    float speed = RollStart + RollGain * rollEnd;
                    Vector3 dir = Direction(length);
                    Vector3 edge = path[^1];
                    float fall = Mathf.Max(0f, edge.y - tableY);
                    float flight = Mathf.Sqrt(2f * fall / Gravity);
                    float f = roll - rollEnd;
                    if (f < flight) position = edge + dir * (speed * f) + Vector3.down * (0.5f * Gravity * f * f);
                    else
                    {
                        if (tableRun != run)
                        {
                            tableRun = run;
                            if (f - flight < 0.3f) SoundBank.PlayAt(SoundBank.Bump, edge + dir * (speed * flight), 1f);
                        }
                        float g = f - flight;
                        if (g > TableTime)
                        {
                            Show(false);
                            return;
                        }
                        float stop = speed / TableBrake;
                        float d = g < stop ? speed * g - 0.5f * TableBrake * g * g : 0.5f * speed * stop;
                        Vector3 landed = edge + dir * (speed * flight);
                        position = new Vector3(landed.x, tableY, landed.z) + dir * d;
                        scale = cherryScale * Mathf.Clamp01((TableTime - g) / 0.5f);
                    }
                }
                // Rolled: turned by the distance over its radius, about the axis across its way.
                Vector3 moved = position - lastPosition;
                moved.y = 0f;
                if (moved.sqrMagnitude > 1e-6f)
                    rotation = Quaternion.AngleAxis(moved.magnitude / CherryRadius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, moved.normalized)) * rotation;
                lastPosition = position;
            }
            if (u < DropTime) rotation = Rest();
            goalRotation = rotation;
            Place(position, rotation, scale);
        }

        // Upright, its stem up, as it lands.
        Quaternion Rest() => cherryRest;

        void Place(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            bool appearing = !shown;
            Show(true);
            goalPosition = position;
            hasGoal = true;
            cherry.localScale = scale;
            // Just come into view (from under the cake), or no body: straight there, not swept through what is between.
            if (!body || appearing)
            {
                if (body)
                {
                    body.position = position;
                    body.rotation = rotation;
                }
                cherry.SetPositionAndRotation(position, rotation);
            }
        }

        void Show(bool on)
        {
            if (!cherry) return;
            if (settled && shown == on) return;
            settled = true;
            shown = on;
            foreach (var r in cherryRenderers) if (r) r.enabled = on;
            if (cherryCollider) cherryCollider.enabled = on;
            if (on) return;
            // Out of the way under the start, waiting for the next one.
            hasGoal = false;
            Vector3 park = (path.Length > 0 ? path[0] : transform.position) + Vector3.down * ParkDepth;
            if (body) body.position = park;
            cherry.position = park;
            cherry.localScale = cherryScale;
            goalRotation = Rest();
            cherry.rotation = goalRotation;
        }

        Vector3 At(float s)
        {
            int i = Segment(s);
            float span = along[i + 1] - along[i];
            return Vector3.Lerp(path[i], path[i + 1], span > 1e-4f ? (s - along[i]) / span : 0f);
        }

        Vector3 Direction(float s)
        {
            int i = Segment(s);
            Vector3 d = path[i + 1] - path[i];
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        int Segment(float s)
        {
            int lo = 0, hi = path.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (along[mid] <= s) lo = mid;
                else hi = mid - 1;
            }
            return Mathf.Clamp(lo, 0, Mathf.Max(0, path.Length - 2));
        }

        // ================= The candles =================

        void Flicker(float time)
        {
            // The mode's gust is the birthday blow: the flames lean away from it and all but go out while it blows.
            float blow = 0f;
            Vector3 wind = Vector3.forward;
            var net = PartyModeNet.Instance;
            if (net && net.IsSpawned)
            {
                var hazard = net.Hazard;
                if (hazard.Kind == ArenaHazard.Gust)
                {
                    float t = (float)(net.ServerNow - hazard.StartsAt);
                    if (t > -hazard.Warn && t < hazard.Duration + 1f)
                    {
                        float rise = t < 0f ? 0.15f * (1f + t / Mathf.Max(0.1f, hazard.Warn)) : Mathf.Clamp01(t / 0.5f);
                        blow = Mathf.Min(rise, Mathf.Clamp01((hazard.Duration + 1f - t) / 1f));
                    }
                    Vector3 push = new(hazard.B.x, 0f, hazard.B.z);
                    if (push.sqrMagnitude > 1e-4f) wind = push.normalized;
                }
            }
            Vector3 across = Vector3.Cross(Vector3.up, wind);
            for (int i = 0; i < flames.Length; i++)
            {
                var flame = flames[i];
                if (!flame) continue;
                float n = Mathf.PerlinNoise(time * 7f + i * 3.1f, i * 1.7f);
                float m = Mathf.PerlinNoise(time * 4.3f + i * 5.3f, 9.1f + i);
                float size = 1f - 0.75f * blow;
                flame.localScale = Vector3.Scale(flameScale[i], new Vector3(1f - 0.12f * (n - 0.5f), 0.85f + 0.32f * n, 1f - 0.12f * (m - 0.5f))) * size;
                var sway = Quaternion.Euler((m - 0.5f) * 8f, 0f, (n - 0.5f) * 8f);
                flame.localRotation = Quaternion.AngleAxis(blow * 60f, across) * flameRotation[i] * sway;
            }
            for (int i = 0; i < flameLights.Length; i++)
            {
                if (!flameLights[i]) continue;
                float n = Mathf.PerlinNoise(time * 9f + i * 2.3f, 4.2f);
                flameLights[i].intensity = lightIntensity[i] * (0.75f + 0.5f * n) * (1f - 0.85f * blow);
            }
        }
    }
}
