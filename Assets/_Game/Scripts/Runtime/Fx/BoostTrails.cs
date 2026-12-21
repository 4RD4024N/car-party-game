using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>On boost the tail lamps smear backwards into red streaks of light (the headlights draw none), longer the
    /// faster it goes. They fade out behind once the boost ends. Owned by <see cref="CarFx"/>; looks only.</summary>
    sealed class BoostTrails
    {
        // seconds of travel a streak keeps at full speed, and the speed (m/s) it is that long at
        const float MostTime = 0.2f, FullSpeed = 45f;
        const float HeadWidth = 0.16f, TailWidth = 0.13f;
        // a lamp that jumps further than this in one frame was moved (respawn, teleport): no streak across the map
        const float Jump = 12f;

        static readonly Color Head = new(1f, 0.97f, 0.9f, 0.9f), Tail = new(1f, 0.12f, 0.06f, 0.95f);

        readonly TrailRenderer[] trails = new TrailRenderer[4];
        readonly Vector3[] last = new Vector3[4];
        readonly bool[] had = new bool[4];
        float share;

        public void Step(CarController car, CarLights lights, bool boosting, float dt)
        {
            float speed = car ? Mathf.Max(0f, car.ForwardSpeed) : 0f;
            share = Mathf.MoveTowards(share, boosting ? 1f : 0f, dt * (boosting ? 8f : 3f));
            float time = MostTime * Mathf.Clamp01(speed / FullSpeed) * share;
            // lamps 0 and 1 are the headlights: only the tail lamps streak
            for (int i = 2; i < 4; i++)
            {
                Vector3 point = default;
                bool lamp = lights && car && car.IsInWorld && lights.LampAt(i, out point);
                var trail = trails[i];
                if (!lamp)
                {
                    if (trail) trail.emitting = false;
                    had[i] = false;
                    continue;
                }
                if (!trail)
                {
                    if (!boosting) continue;
                    trail = trails[i] = Make(i);
                    if (!trail) continue;
                }
                if (had[i] && (point - last[i]).sqrMagnitude > Jump * Jump) trail.Clear();
                last[i] = point;
                had[i] = true;
                trail.transform.position = point;
                // a streak shortens with its time, so a fading boost draws the tails in rather than cutting them off
                trail.time = Mathf.Max(0.001f, time);
                trail.emitting = share > 0.02f && speed > 4f;
            }
        }

        static TrailRenderer Make(int i)
        {
            var library = FxLibrary.Instance;
            var beam = library ? library.Get(FxKind.Beam) : null;
            if (!beam) return null;
            bool head = i < 2;
            var go = new GameObject(head ? "BoostTrailHead" : "BoostTrailTail");
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = beam;
            trail.textureMode = LineTextureMode.Stretch;
            trail.alignment = LineAlignment.View;
            trail.minVertexDistance = 0.25f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.time = 0.001f;
            float width = head ? HeadWidth : TailWidth;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, width * 0.25f));
            Color c = head ? Head : Tail;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(c.a * 0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            return trail;
        }

        public void Dispose()
        {
            foreach (var trail in trails)
                if (trail) Object.Destroy(trail.gameObject);
        }
    }
}
