using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The city's traffic far under a sumo map: cars that queue at the lights, go a block on green and stop again, x streets and z streets by turns.
    /// Nothing to touch down there, so they are only drawn (instanced), each in the same slot of the queue block after block.</summary>
    [ExecuteAlways]
    public sealed class SumoTraffic : MonoBehaviour
    {
        const float Cycle = 17f, Green = 8.5f, Crossing = 6.2f, SlotDelay = 0.42f;    // s
        const float FirstSlot = 13f, SlotGap = 7.4f;                                   // m before the junction's middle
        const int Slots = 5;

        [SerializeField] Mesh[] bodies = System.Array.Empty<Mesh>(), details = System.Array.Empty<Mesh>();
        [SerializeField] Material[] paints = System.Array.Empty<Material>(), detailLooks = System.Array.Empty<Material>();
        [SerializeField] Matrix4x4 part = Matrix4x4.identity;       // a part's own turn in its model
        [SerializeField] float[] lanes = System.Array.Empty<float>();
        [SerializeField] float ground, block = 76f, lane = 3.2f;
        [SerializeField, Range(0f, 1f)] float busy = 0.34f;

        struct Car
        {
            public int axis, way;       // way: +1 or -1 along it
            public float across, from, length, start, delay;
        }

        List<Car>[] cars;
        readonly List<Matrix4x4> all = new();
        readonly List<Matrix4x4[]> rows = new();
        Matrix4x4[] everyone;

        public void Configure(Mesh[] bodies, Material[] paints, Mesh[] details, Material[] detailLooks, Matrix4x4 part, float[] lanes, float ground, float block, float lane)
        {
            (this.bodies, this.paints, this.details, this.detailLooks) = (bodies, paints, details, detailLooks);
            (this.part, this.lanes, this.ground, this.block, this.lane) = (part, lanes, ground, block, lane);
            cars = null;
        }

        void Fill()
        {
            var random = new System.Random(19);
            cars = new List<Car>[Mathf.Max(1, bodies.Length)];
            for (int i = 0; i < cars.Length; i++) cars[i] = new List<Car>();
            for (int i = 0; i + 3 < lanes.Length; i += 4)
                foreach (int way in new[] { 1, -1 })
                {
                    int axis = (int)lanes[i];
                    float length = lanes[i + 3] - lanes[i + 2];
                    for (float at = 0f; at < length - 1f; at += block)
                        for (int s = 0; s < Slots; s++)
                        {
                            // queues fill from the lights back
                            if (random.NextDouble() > busy * (1.5f - s * 0.25f)) continue;
                            cars[random.Next(cars.Length)].Add(new Car
                            {
                                axis = axis, way = way, length = length, from = way > 0 ? lanes[i + 2] : lanes[i + 3],
                                // on the right of their street: heading +x that is -z, heading +z it is +x
                                across = lanes[i + 1] + lane * way * (axis == 0 ? -1f : 1f),
                                start = at + block - FirstSlot - s * SlotGap, delay = s * SlotDelay + (float)random.NextDouble() * 0.25f,
                            });
                        }
                }
            rows.Clear();
            int count = 0;
            foreach (var list in cars)
            {
                rows.Add(new Matrix4x4[list.Count]);
                count += list.Count;
            }
            everyone = new Matrix4x4[count];
        }

        /// <summary>Metres gone since the start, <paramref name="t"/> s into it: a block in every cycle, easing off and up.</summary>
        public static float Gone(float t, float delay, float block)
        {
            float turns = Mathf.Floor(t / Cycle), into = (t - turns * Cycle - delay) / Crossing;
            into = Mathf.Clamp01(into);
            return (turns + into * into * (3f - 2f * into)) * block;
        }

        void LateUpdate()
        {
            if (bodies.Length == 0 || lanes.Length == 0) return;
            if (cars == null || everyone == null) Fill();
            var root = transform.localToWorldMatrix;
            float now = Application.isPlaying ? Time.time : 4f;
            int k = 0;
            for (int c = 0; c < cars.Length; c++)
            {
                var list = cars[c];
                var row = rows[c];
                for (int i = 0; i < list.Count; i++)
                {
                    var car = list[i];
                    float s = Mathf.Repeat(car.start + Gone(now + (car.axis == 0 ? 0f : Cycle - Green), car.delay, block), car.length);
                    // it comes out of nowhere and goes back there at the ends of its street
                    float size = Mathf.Clamp01(Mathf.Min(s, car.length - s) * 0.12f) * 1.06f;
                    float along = car.from + car.way * s;
                    var at = car.axis == 0 ? new Vector3(along, ground, car.across) : new Vector3(car.across, ground, along);
                    var turn = Quaternion.Euler(0f, car.axis == 0 ? 90f * car.way : car.way > 0 ? 0f : 180f, 0f);
                    everyone[k++] = row[i] = root * Matrix4x4.TRS(at, turn, Vector3.one * Mathf.Max(0.001f, size)) * part;
                }
            }
            var bounds = new Bounds(root.MultiplyPoint3x4(new Vector3(0f, ground, 0f)), new Vector3(1300f, 20f, 1300f));
            for (int c = 0; c < bodies.Length; c++) Draw(bodies[c], paints[c], rows[c], bounds);
            for (int d = 0; d < details.Length; d++) Draw(details[d], detailLooks[d], everyone, bounds);
        }

        void Draw(Mesh mesh, Material look, Matrix4x4[] at, Bounds bounds)
        {
            if (!mesh || !look || at.Length == 0) return;
            var how = new RenderParams(look) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer };
            for (int from = 0; from < at.Length; from += 511) Graphics.RenderMeshInstanced(how, mesh, 0, at, Mathf.Min(511, at.Length - from), from);
        }
    }
}
