using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Underglow (CarKit.Neon): glowing tubes under the sills and across the ends, and a pool of the same colour on the
    /// ground under the car (one ray a frame; the shader lays it over the ground's own shape), fading as the car leaves the
    /// ground. The few cars nearest the camera also give a real light under them (no shadows), so sills, wheels and a polished
    /// or wet road catch it; the rest keep the pool alone.
    /// </summary>
    [DisallowMultipleComponent]
    public class NeonUnderglow : MonoBehaviour
    {
        public const string TubesName = "KitNeon";

        /// <summary>The car's underside in car space (CarVisuals measures it).</summary>
        public struct Layout
        {
            public float midX, halfWidth, back, front, sill, rearAxle, frontAxle, tyre;
        }

        // tube brightness (HDR, for the bloom)
        const float TubeGlow = 2.4f;
        // pool: how far the light falls off past the tubes (m), how strongly it lights the ground and adds on top,
        // and the heights (m, underside over the ground) it fades between
        const float PoolReach = 0.45f, PoolLight = 0.9f, PoolGlow = 0.12f, FadeFrom = 0.3f, FadeTo = 1.3f;
        const float RayUp = 0.4f, RayLength = 3f;
        // m, how far up and down together the pool reaches for ground that falls away or climbs past the bumpers
        const float PoolHeight = 2.2f;
        // m, the most the tyres' feet may stand over the ground under the car's middle
        const float MaxTyresOver = 0.45f;
        // the real lights: how many at once by the Detail setting, how far they reach, how bright, and past what distance from
        // the camera none is lit (the pool still shows)
        static readonly int[] LightsByDetail = { 0, 2, 4, 6 };
        const float LightRange = 3.2f, LightIntensity = 0.7f, LightFar = 45f;
        // tubes: a neon tube's middle burns near white, the colour is in its halo (the bloom draws that)
        const float TubeWhite = 0.35f;

        static readonly List<NeonUnderglow> All = new();
        static readonly List<NeonUnderglow> Nearest = new();
        static int rankedFrame = -1;
        static readonly int ColorId = Shader.PropertyToID("_Color"), FadeId = Shader.PropertyToID("_Fade"),
            SizeId = Shader.PropertyToID("_Size"), RectId = Shader.PropertyToID("_Rect"), ReachId = Shader.PropertyToID("_Reach"),
            LightId = Shader.PropertyToID("_Light"), GlowId = Shader.PropertyToID("_Glow");
        static Mesh box;
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        CarController car;
        Layout layout;
        GameObject tubes, pool;
        Material tubeMaterial, poolMaterial;
        Mesh tubeMesh;
        float fade;
        Light lamp;
        bool lampWanted;
        Color colour;

        void Awake() => car = GetComponent<CarController>();

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            if (lamp) lamp.enabled = false;
        }

        void OnDestroy() => Clear();

        void Clear()
        {
            if (tubes) Discard(tubes);
            if (pool) Discard(pool);
            if (lamp) Discard(lamp.gameObject);
            lamp = null;
            if (tubeMaterial) Discard(tubeMaterial);
            if (poolMaterial) Discard(poolMaterial);
            if (tubeMesh) Discard(tubeMesh);
            tubes = pool = null;
            tubeMaterial = poolMaterial = null;
            tubeMesh = null;
        }

        static void Discard(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>Puts the glow on in colour index (CarKit.NeonColors) under body; -1 takes it off.</summary>
        public void Set(int index, Transform body, Layout shape)
        {
            Clear();
            enabled = index >= 0 && body;
            if (!enabled) return;
            layout = shape;
            Color c = CarKit.NeonColors[Mathf.Clamp(index, 0, CarKit.NeonColors.Length - 1)];
            colour = c;

            // tubes, car space: along both sills between the wheels, across both ends between them
            var g = new KitMesh(1);
            float y = shape.sill + 0.02f, t = 0.014f;
            float from = shape.rearAxle + shape.tyre * 1.1f, to = shape.frontAxle - shape.tyre * 1.1f;
            float side = Mathf.Max(0.2f, shape.halfWidth - 0.14f);
            if (to - from > 0.2f)
                foreach (float s in new[] { -1f, 1f })
                    g.Box(0, new Vector3(shape.midX + s * side - t, y - t, from), new Vector3(shape.midX + s * side + t, y + t, to));
            float across = Mathf.Max(0.2f, shape.halfWidth - 0.45f);
            foreach (float z in new[] { shape.back + 0.3f, shape.front - 0.3f })
                g.Box(0, new Vector3(shape.midX - across, y - t, z - t), new Vector3(shape.midX + across, y + t, z + t));
            var moved = new KitMesh(1);
            moved.Stamp(g, body.worldToLocalMatrix * transform.localToWorldMatrix);
            tubeMesh = moved.ToMesh("NeonTubes");
            tubes = new GameObject(TubesName, typeof(MeshFilter), typeof(MeshRenderer));
            tubes.transform.SetParent(body, false);
            tubes.GetComponent<MeshFilter>().sharedMesh = tubeMesh;
            tubeMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "NeonTube" };
            tubeMaterial.SetColor("_BaseColor", Color.Lerp(c, Color.white, TubeWhite) * TubeGlow);
            var tr = tubes.GetComponent<MeshRenderer>();
            tr.sharedMaterial = tubeMaterial;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var shader = Shader.Find("Hidden/CarParty/Neon Glow");
            if (!shader) return;
            pool = new GameObject("NeonPool", typeof(MeshFilter), typeof(MeshRenderer));
            pool.transform.SetParent(transform, false);
            pool.GetComponent<MeshFilter>().sharedMesh = box ? box : box = CarContactShadow.Box();
            poolMaterial = new Material(shader) { name = "NeonPool" };
            // the light leaves the tube rectangle and dies out about three falloffs past it
            var rect = new Vector2(side, Mathf.Max(0.3f, (shape.front - shape.back) * 0.5f - 0.3f));
            var reach = (rect + Vector2.one * PoolReach * 3f) * 2f;
            var size = new Vector4(reach.x, reach.y, PoolHeight);
            poolMaterial.SetColor(ColorId, c);
            poolMaterial.SetVector(SizeId, size);
            poolMaterial.SetVector(RectId, rect);
            poolMaterial.SetFloat(ReachId, PoolReach);
            poolMaterial.SetFloat(LightId, PoolLight);
            poolMaterial.SetFloat(GlowId, PoolGlow);
            pool.transform.localScale = new Vector3(size.x, PoolHeight, size.y);
            var pr = pool.GetComponent<MeshRenderer>();
            pr.sharedMaterial = poolMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            pr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            pool.SetActive(false);

            // the real light, under the car's middle a little below the sills; lit only while ranked near the camera
            var light = new GameObject("NeonLight");
            light.transform.SetParent(transform, false);
            light.transform.localPosition = new Vector3(shape.midX, shape.sill - 0.05f, (shape.back + shape.front) * 0.5f);
            lamp = light.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = c;
            lamp.range = Mathf.Max(LightRange, (shape.front - shape.back) * 0.75f);
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;
            lamp.enabled = false;
        }

        // once a frame for all: the cars nearest the camera with their glow on the ground get the lights
        static void Rank()
        {
            if (rankedFrame == Time.frameCount) return;
            rankedFrame = Time.frameCount;
            foreach (var n in All) n.lampWanted = false;
            var cam = Camera.main;
            int budget = GraphicsOptions.Effects.Value > 0f ? LightsByDetail[Mathf.Clamp(GraphicsOptions.Detail.Index, 0, LightsByDetail.Length - 1)] : 0;
            if (!cam || budget == 0) return;
            Vector3 eye = cam.transform.position;
            Nearest.Clear();
            foreach (var n in All)
                if (n.lamp && n.fade > 0.01f && (n.transform.position - eye).sqrMagnitude < LightFar * LightFar) Nearest.Add(n);
            Nearest.Sort((a, b) => (a.transform.position - eye).sqrMagnitude.CompareTo((b.transform.position - eye).sqrMagnitude));
            for (int i = 0; i < Nearest.Count && i < budget; i++) Nearest[i].lampWanted = true;
        }

        // how far the tyres' feet stand over the ground under the car's middle: up at the foot of a ramp (over a crest the ground itself is the higher, 0).
        // The pool is measured from where the car stands, or the ground at its wheels would count as too high to be lit
        float TyresOver(Vector3 ground, Vector3 up, float height)
        {
            if (!car || car.Wheels.Count == 0) return 0f;
            float sum = 0f;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.anchor || wheel.suspensionLength <= 0f) return 0f;
                sum += Vector3.Dot(wheel.anchor.position - transform.up * (wheel.suspensionLength + car.WheelRadius) - ground, up);
            }
            return Mathf.Clamp(sum / car.Wheels.Count, 0f, MaxTyresOver) * (1f - Mathf.InverseLerp(FadeFrom, FadeTo, height));
        }

        void LateUpdate()
        {
            if (!pool || !poolMaterial) return;
            bool inWorld = !car || car.IsInWorld;
            Vector3 middle = transform.TransformPoint(new Vector3(layout.midX, layout.sill + RayUp, (layout.back + layout.front) * 0.5f));
            int count = inWorld ? Physics.RaycastNonAlloc(middle, Vector3.down, Hits, RayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) : 0;
            float best = float.MaxValue;
            int pick = -1;
            for (int i = 0; i < count; i++)
            {
                var col = Hits[i].collider;
                if (!col || col.transform.IsChildOf(transform) || (car && col.attachedRigidbody && col.attachedRigidbody == car.Body)) continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    pick = i;
                }
            }
            float target = 0f;
            if (pick >= 0)
            {
                float height = best - RayUp;
                target = 1f - Mathf.InverseLerp(FadeFrom, FadeTo, height);
                // on the ground the car itself leans as the slope does, and turns over a crest smoothly where the ground's
                // normal under its middle jumps; in the air, or on its roof, the ground's own
                Vector3 n = Hits[pick].normal;
                if (Vector3.Dot(n, transform.up) > 0.7f) n = Vector3.Slerp(transform.up, n, Mathf.InverseLerp(FadeFrom, FadeTo * 0.6f, height));
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, n);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, n);
                pool.transform.SetPositionAndRotation(Hits[pick].point + n * TyresOver(Hits[pick].point, n, height), Quaternion.LookRotation(forward, n));
            }
            fade = Mathf.MoveTowards(fade, target, Time.deltaTime * 6f);
            bool show = fade > 0.01f;
            if (pool.activeSelf != show) pool.SetActive(show);
            if (show) poolMaterial.SetFloat(FadeId, fade);

            Rank();
            if (lamp)
            {
                // eases in and out, so a car passing the budget's edge does not blink
                float want = lampWanted ? fade * LightIntensity : 0f;
                lamp.intensity = Mathf.MoveTowards(lamp.intensity, want, Time.deltaTime * LightIntensity * 4f);
                bool on = lamp.intensity > 0.01f;
                if (lamp.enabled != on) lamp.enabled = on;
            }
        }
    }
}
