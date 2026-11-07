using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in the toy room. The train touches cars, so it runs off the server's clock: where it is depends on that
    /// time alone, and every machine has it in the same place with nothing synced (each machine's own car is shoved by its
    /// own copy of the train). The rest touches nothing and goes by each machine's own time: the mobile turning over the
    /// bed, the spinning tops, the curtains in the draught, the engine's steam.
    /// </summary>
    public sealed class KingToyRig : MonoBehaviour
    {
        public const int Puffs = 7;

        const float TrainSpeed = 8.5f;  // m/s: about 35 s round the eight, slow enough to dodge, a shove when it comes
        const float RailTop = 0.14f;    // RAIL_Z in KingToy.py: the wheels' bottom rides here
        const float PuffLife = 2.1f, PuffRise = 3.6f;
        const float TopTilt = 5f, TopWobble = 3.1f, CurtainSway = 1.2f;

        // The track's centre line, in metres from the room's middle (x, z): the same points as LOOP in
        // ArtSource/Maps/_build/KingToy.py, the same uniform closed Catmull-Rom, PerSpan pieces a span. It goes through the
        // middle twice, on a straight each time, and the train is far shorter than the half of the track between.
        static readonly Vector2[] Loop =
        {
            new(0f, 0f),
            new(5.84f, 3.91f), new(11.68f, 7.82f), new(17.51f, 11.72f), new(23.35f, 15.63f), new(29.19f, 19.54f), new(35.21f, 21.88f),
            new(41.62f, 21.17f), new(47.08f, 17.71f), new(50.98f, 12.52f), new(53.26f, 6.44f), new(54f, 0f), new(53.26f, -6.44f),
            new(50.98f, -12.52f), new(47.08f, -17.71f), new(41.62f, -21.17f), new(35.21f, -21.88f), new(29.19f, -19.54f), new(23.35f, -15.63f),
            new(17.51f, -11.72f), new(11.68f, -7.82f), new(5.84f, -3.91f), new(0f, 0f), new(-5.84f, 3.91f), new(-11.68f, 7.82f),
            new(-17.51f, 11.72f), new(-23.35f, 15.63f), new(-29.19f, 19.54f), new(-35.21f, 21.88f), new(-41.62f, 21.17f), new(-47.08f, 17.71f),
            new(-50.98f, 12.52f), new(-53.26f, 6.44f), new(-54f, 0f), new(-53.26f, -6.44f), new(-50.98f, -12.52f), new(-47.08f, -17.71f),
            new(-41.62f, -21.17f), new(-35.21f, -21.88f), new(-29.19f, -19.54f), new(-23.35f, -15.63f), new(-17.51f, -11.72f), new(-11.68f, -7.82f),
            new(-5.84f, -3.91f),
        };

        const int PerSpan = 8;
        static Vector2[] line;
        static float[] along;
        static float length;

        struct Carriage
        {
            public Rigidbody body;
            public float behind, bogie, middle;
        }

        readonly List<Carriage> carriages = new();
        readonly List<(Transform hinge, float rate)> spinners = new();
        readonly List<(Transform hinge, float rate)> tops = new();
        readonly List<(Transform hinge, Quaternion rest, float phase)> curtains = new();
        readonly List<(Transform puff, Vector3 from, int born)> steam = new();
        Transform engine;
        Vector3 funnel;

        // Behind the engine's middle by this far along the rails, its bogies this far either side of its own middle.
        public void AddCarriage(Rigidbody body, float behind, float bogie, float middleOverRails)
        {
            var carriage = new Carriage { body = body, behind = behind, bogie = bogie, middle = middleOverRails + RailTop };
            carriages.Add(carriage);
            // Where it belongs from the first frame on.
            Pose(carriage, Now(), out var position, out var rotation);
            body.transform.SetPositionAndRotation(position, rotation);
            if (carriage.behind <= 0f) engine = body.transform;
        }

        public void AddSpinner(Transform hinge, float degreesPerSecond) => spinners.Add((hinge, degreesPerSecond));
        public void AddTop(Transform hinge, float degreesPerSecond) => tops.Add((hinge, degreesPerSecond));
        public void AddCurtain(Transform hinge, float phase) => curtains.Add((hinge, hinge.rotation, phase));

        public void SetFunnel(Transform body, Vector3 local)
        {
            engine = body;
            funnel = local;
        }

        public void AddPuff(Transform puff)
        {
            puff.localScale = Vector3.zero;
            steam.Add((puff, puff.position, -1));
        }

        static double Now()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }

        void FixedUpdate()
        {
            double time = Now();
            foreach (var carriage in carriages)
            {
                if (!carriage.body) continue;
                Pose(carriage, time, out var position, out var rotation);
                carriage.body.MovePosition(position);
                carriage.body.MoveRotation(rotation);
            }
        }

        // Each bogie on the line: the body's middle halfway between them, its nose along the chord, as a train takes a curve.
        void Pose(in Carriage carriage, double time, out Vector3 position, out Quaternion rotation)
        {
            BuildLine();
            float s = (float)(time * TrainSpeed % length) - carriage.behind;
            Vector2 front = PointAt(s + carriage.bogie), back = PointAt(s - carriage.bogie);
            Vector2 middle = (front + back) * 0.5f, heading = front - back;
            position = transform.position + new Vector3(middle.x, carriage.middle, middle.y);
            rotation = Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.y));
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var (hinge, rate) in spinners)
                if (hinge) hinge.Rotate(0f, rate * dt, 0f, Space.World);
            foreach (var (hinge, rate) in tops)
                if (hinge)
                    hinge.rotation = Quaternion.Euler(Mathf.Cos(t * TopWobble) * TopTilt, 0f, Mathf.Sin(t * TopWobble) * TopTilt) * Quaternion.Euler(0f, t * rate, 0f);
            foreach (var (hinge, rest, phase) in curtains)
                if (hinge)
                    hinge.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f + phase) * CurtainSway + Mathf.Sin(t * 1.7f + phase * 2f) * CurtainSway * 0.3f) * rest;
            UpdateSteam(t);
        }

        // One after another out of the funnel, each left behind where it came out, rising, swelling, then shrinking away.
        void UpdateSteam(float t)
        {
            if (!engine || steam.Count == 0) return;
            float step = PuffLife / steam.Count;
            int now = Mathf.FloorToInt(t / step);
            for (int i = 0; i < steam.Count; i++)
            {
                var (puff, from, born) = steam[i];
                if (!puff) continue;
                if (now % steam.Count == i && born != now)
                {
                    born = now;
                    from = engine.TransformPoint(Vector3.Scale(funnel, InverseScale(engine)));
                    steam[i] = (puff, from, born);
                }
                if (born < 0) continue;
                float age = Mathf.Clamp01((t - born * step) / PuffLife);
                puff.position = from + Vector3.up * (PuffRise * age);
                float size = Mathf.Lerp(0.5f, 1.9f, age) * Mathf.Clamp01((1f - age) * 4f);
                puff.localScale = Vector3.one * size;
            }
        }

        // The engine is a stretched cube: TransformPoint would scale a point given in metres.
        static Vector3 InverseScale(Transform t)
        {
            Vector3 s = t.lossyScale;
            return new Vector3(1f / Mathf.Max(s.x, 0.001f), 1f / Mathf.Max(s.y, 0.001f), 1f / Mathf.Max(s.z, 0.001f));
        }

        static void BuildLine()
        {
            if (line != null) return;
            int n = Loop.Length;
            line = new Vector2[n * PerSpan];
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = Loop[(i - 1 + n) % n], p1 = Loop[i], p2 = Loop[(i + 1) % n], p3 = Loop[(i + 2) % n];
                for (int j = 0; j < PerSpan; j++)
                {
                    float t = j / (float)PerSpan, t2 = t * t, t3 = t2 * t;
                    line[i * PerSpan + j] = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
                }
            }
            along = new float[line.Length + 1];
            for (int i = 0; i < line.Length; i++)
                along[i + 1] = along[i] + Vector2.Distance(line[i], line[(i + 1) % line.Length]);
            length = along[line.Length];
        }

        static Vector2 PointAt(float s)
        {
            s = Mathf.Repeat(s, length);
            int low = 0, high = line.Length - 1;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                if (along[mid] <= s) low = mid;
                else high = mid - 1;
            }
            float u = (s - along[low]) / Mathf.Max(along[low + 1] - along[low], 1e-4f);
            return Vector2.Lerp(line[low], line[(low + 1) % line.Length], u);
        }
    }
}
