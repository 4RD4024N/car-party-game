using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves over the wadi, each machine for itself (none of it touches a car): flags in the wind, palms leaning,
    /// vultures wheeling, a dust devil walking each half of the bed. Also owns what the layout made at run time.
    /// </summary>
    public sealed class KingDesertWadiRig : MonoBehaviour
    {
        const float DevilSpeed = 2.6f, DevilSpin = 420f, DevilMiddle = 2f; // m/s along its beat, degrees/s, its box's middle over the field (bed -2 .. 6)

        readonly List<(Transform pole, Quaternion rest, float phase)> flags = new();
        readonly List<(Transform foot, Quaternion rest, float phase)> palms = new();
        readonly List<(Transform wheel, float rate)> wheels = new();
        readonly List<(Transform devil, float side)> devils = new();
        readonly List<Object> owned = new();
        float beat = -1f;

        public void Own(Object thing) => owned.Add(thing);
        public void AddFlag(Transform pole, float phase) => flags.Add((pole, pole.rotation, phase));
        public void AddPalm(Transform foot, float phase) => palms.Add((foot, foot.rotation, phase));
        public void AddWheel(Transform wheel, float rate) => wheels.Add((wheel, rate));

        public void AddDevil(Transform devil, float side)
        {
            devils.Add((devil, side));
            Place(devil, side, 0f);
        }

        void Update()
        {
            float t = Time.time;
            foreach (var (pole, rest, phase) in flags)
                if (pole) pole.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 2.3f + phase) * 13f + Mathf.Sin(t * 5.1f + phase * 2f) * 5f, 0f) * rest;
            foreach (var (foot, rest, phase) in palms)
                if (foot) foot.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f + phase) * 1.3f, 0f, Mathf.Sin(t * 0.7f + phase * 1.3f) * 1.3f) * rest;
            float dt = Time.deltaTime;
            foreach (var (wheel, rate) in wheels)
                if (wheel) wheel.Rotate(0f, rate * dt, 0f, Space.World);
            if (devils.Count > 0)
            {
                if (beat < 0f) beat = BeatLength();
                float along = Mathf.PingPong(t * DevilSpeed, beat);
                foreach (var (devil, side) in devils)
                    if (devil) Place(devil, side, along);
            }
        }

        // At this far along its beat, spinning; the one on the other half is turned through the middle.
        void Place(Transform devil, float side, float along)
        {
            var path = KingDesertWadiData.DevilPath;
            Vector2 at = path[0];
            for (int i = 0; i < path.Length - 1; i++)
            {
                float leg = Vector2.Distance(path[i], path[i + 1]);
                if (along > leg)
                {
                    along -= leg;
                    at = path[i + 1];
                    continue;
                }
                at = Vector2.Lerp(path[i], path[i + 1], along / Mathf.Max(leg, 0.01f));
                break;
            }
            Vector3 middle = transform.position; // the rig stands at the courtyard's middle
            devil.SetPositionAndRotation(middle + new Vector3(at.x * side, DevilMiddle, at.y * side), Quaternion.Euler(0f, Time.time * DevilSpin, 0f));
        }

        static float BeatLength()
        {
            var path = KingDesertWadiData.DevilPath;
            float total = 0f;
            for (int i = 0; i < path.Length - 1; i++) total += Vector2.Distance(path[i], path[i + 1]);
            return total;
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
        }
    }
}
