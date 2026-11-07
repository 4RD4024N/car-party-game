using CarParty.Cameras;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// SAVAŞ YARIŞI "Dinozor Vadisi" (Map_Combat_Dino): the animatronic long-neck that walks across the north straight, and
    /// the valley's small life.
    /// <para>
    /// The Brachio is a moving SOLID. It walks a stadium loop round the road, crossing it at two places (a0 to a1, then
    /// b0 to b1) with a half circle between them: where it stands is a function of the server's clock alone, so every machine
    /// sees it in the same spot at the same moment with nothing synced. It is a kinematic body and shoves whatever is in
    /// its way. A warning goes before it on every machine: its shadow reaches out ahead of it across the road and darkens, and
    /// the lamps on the crossing posts flash, while it is near a crossing.
    /// </para>
    /// <para>The waterfalls' sheets scroll, logs float down the river, pterosaurs circle, and the fall's spray breathes; all of
    /// that is only a look, also off the server's clock.</para>
    /// </summary>
    public class CombatDinoRig : MonoBehaviour
    {
        /// <summary>Metres a second on its loop; a leg swing's length along the ground; where the warning starts (m from a crossing).</summary>
        public const float Speed = 6.5f, Stride = 7.5f, WarnReach = 42f;

        [SerializeField] Rigidbody body;
        [Tooltip("Front left, front right, back left, back right: each swings about its hip.")]
        [SerializeField] Transform[] legs = new Transform[0];
        [SerializeField] Transform neck, tail;
        [Tooltip("The two crossings, each from its start to its end (the road lies halfway along).")]
        [SerializeField] Vector3 a0, a1, b0, b1;
        [Tooltip("Where the model's head points when its root is not turned (world, flat).")]
        [SerializeField] Vector3 restForward = Vector3.back;
        [SerializeField] Transform shadow;
        [SerializeField] Renderer shadowRenderer;
        [SerializeField] Renderer[] beacons = new Renderer[0];
        [SerializeField] Renderer[] curtains = new Renderer[0];
        [SerializeField] float curtainSpeed = 0.55f;
        [SerializeField] Transform[] logs = new Transform[0];
        [SerializeField] Vector3[] river = new Vector3[0];
        [SerializeField] Transform[] pteros = new Transform[0];
        [SerializeField] Vector3 pteroCentre;
        [SerializeField] Transform[] spray = new Transform[0];

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Quaternion restInverse = Quaternion.identity;
        Vector3 hipAxis = Vector3.right, neckAxis = Vector3.up;
        Quaternion[] legRest;
        Quaternion neckRest, tailRest;
        Vector3[] sprayScale;
        Material[] curtainMaterials;
        MaterialPropertyBlock block;
        float loop, straight, radius, riverLength;
        float[] riverAt;

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): the walker, its path and warning.</summary>
        public void ConfigureWalker(Rigidbody body, Transform[] legs, Transform neck, Transform tail, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Vector3 restForward,
            Transform shadow, Renderer shadowRenderer, Renderer[] beacons)
        {
            this.body = body;
            this.legs = legs;
            this.neck = neck;
            this.tail = tail;
            this.a0 = a0;
            this.a1 = a1;
            this.b0 = b0;
            this.b1 = b1;
            this.restForward = restForward;
            this.shadow = shadow;
            this.shadowRenderer = shadowRenderer;
            this.beacons = beacons;
        }

        /// <summary>Editor: the looks that only run on the clock.</summary>
        public void ConfigureLife(Renderer[] curtains, Transform[] logs, Vector3[] river, Transform[] pteros, Vector3 pteroCentre, Transform[] spray)
        {
            this.curtains = curtains;
            this.logs = logs;
            this.river = river;
            this.pteros = pteros;
            this.pteroCentre = pteroCentre;
            this.spray = spray;
        }
#endif

        void Awake()
        {
            straight = Vector3.Distance(a0, a1);
            radius = Vector3.Distance(a1, b0) * 0.5f;
            loop = 2f * straight + 2f * Mathf.PI * radius;
            Vector3 flat = Vector3.ProjectOnPlane(restForward, Vector3.up);
            restInverse = Quaternion.Inverse(Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.back));
            // In the walker's own space (it stands unturned as built): across the way its head points.
            hipAxis = flat.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            neckAxis = Vector3.up;

            if (body)
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                Fx.SurfaceLibrary.AttachToObject(body.gameObject);
            }
            legRest = new Quaternion[legs.Length];
            for (int i = 0; i < legs.Length; i++) if (legs[i]) legRest[i] = legs[i].localRotation;
            if (neck) neckRest = neck.localRotation;
            if (tail) tailRest = tail.localRotation;
            sprayScale = new Vector3[spray.Length];
            for (int i = 0; i < spray.Length; i++) if (spray[i]) sprayScale[i] = spray[i].localScale;

            curtainMaterials = new Material[curtains.Length];
            for (int i = 0; i < curtains.Length; i++)
            {
                if (!curtains[i]) continue;
                curtainMaterials[i] = new Material(curtains[i].sharedMaterial);
                curtains[i].sharedMaterial = curtainMaterials[i];
            }

            riverAt = new float[river.Length];
            for (int i = 1; i < river.Length; i++) riverAt[i] = riverAt[i - 1] + Vector3.Distance(river[i - 1], river[i]);
            riverLength = river.Length > 0 ? riverAt[river.Length - 1] : 0f;
            block = new MaterialPropertyBlock();
            Walk(Now(true), true);
        }

        void OnDestroy()
        {
            if (curtainMaterials == null) return;
            foreach (var m in curtainMaterials) if (m) Destroy(m);
        }

        void FixedUpdate() => Walk(Now(true), false);

        void Update()
        {
            double now = Now(false);
            float t = (float)(now % 86400.0);
            Show(now);
            for (int i = 0; i < curtainMaterials.Length; i++)
                if (curtainMaterials[i]) curtainMaterials[i].SetTextureOffset("_BaseMap", new Vector2(0f, Mathf.Repeat(t * curtainSpeed * (1f + i * 0.13f), 1f)));
            DriftLogs(now);
            Fly(t);
            for (int i = 0; i < spray.Length; i++)
                if (spray[i]) spray[i].localScale = sprayScale[i] * (1f + 0.14f * Mathf.Sin(t * 1.3f + i * 1.9f));
        }

        // ================= The walker =================

        /// <summary>Where on its loop the walker is <paramref name="along"/> metres in, and its heading.</summary>
        void OnLoop(float along, out Vector3 point, out Vector3 heading)
        {
            float d = Mathf.Repeat(along, loop);
            if (d < straight)
            {
                point = Vector3.Lerp(a0, a1, d / straight);
                heading = (a1 - a0).normalized;
                return;
            }
            d -= straight;
            float half = Mathf.PI * radius;
            if (d < half)
            {
                OnTurn(a1, b0, a1 - a0, d / half, out point, out heading);
                return;
            }
            d -= half;
            if (d < straight)
            {
                point = Vector3.Lerp(b0, b1, d / straight);
                heading = (b1 - b0).normalized;
                return;
            }
            d -= straight;
            OnTurn(b1, a0, b1 - b0, d / half, out point, out heading);
        }

        // A half circle from one crossing's end to the other's start, bulging on along the way it was going.
        void OnTurn(Vector3 from, Vector3 to, Vector3 going, float share, out Vector3 point, out Vector3 heading)
        {
            Vector3 centre = (from + to) * 0.5f;
            Vector3 onward = going.normalized;
            float angle = share * Mathf.PI;
            Vector3 spoke = from - centre;
            point = centre + spoke * Mathf.Cos(angle) + onward * (radius * Mathf.Sin(angle));
            heading = (onward * Mathf.Cos(angle) - spoke.normalized * Mathf.Sin(angle)).normalized;
        }

        Quaternion Facing(Vector3 heading) => Quaternion.LookRotation(heading, Vector3.up) * restInverse;

        void Walk(double now, bool teleport)
        {
            if (!body || loop <= 0f) return;
            OnLoop((float)((now * Speed) % loop), out Vector3 point, out Vector3 heading);
            if (teleport)
            {
                body.position = point;
                body.rotation = Facing(heading);
                body.transform.SetPositionAndRotation(point, Facing(heading));
                return;
            }
            body.MovePosition(point);
            body.MoveRotation(Facing(heading));
        }

        void Show(double now)
        {
            if (loop <= 0f) return;
            float along = (float)((now * Speed) % loop);
            OnLoop(along, out Vector3 point, out Vector3 heading);

            // Legs in a walker's order (front left with back right), the neck and tail swaying over them.
            float phase = along / Stride * Mathf.PI * 2f;
            for (int i = 0; i < legs.Length; i++)
                if (legs[i]) legs[i].localRotation = Quaternion.AngleAxis(17f * Mathf.Sin(phase + (i == 0 || i == 3 ? 0f : Mathf.PI)), hipAxis) * legRest[i];
            if (neck) neck.localRotation = Quaternion.AngleAxis(7f * Mathf.Sin(phase * 0.5f), neckAxis) * neckRest;
            if (tail) tail.localRotation = Quaternion.AngleAxis(12f * Mathf.Sin(phase * 0.5f + 1.2f), neckAxis) * tailRest;

            // How near a crossing, on the road's level: the warning.
            Vector3 ca = (a0 + a1) * 0.5f, cb = (b0 + b1) * 0.5f;
            float near = Mathf.Min(Flat(point - ca), Flat(point - cb));
            float warn = 1f - Mathf.Clamp01((near - 14f) / (WarnReach - 14f));
            float pulse = warn > 0f ? 0.5f + 0.5f * Mathf.Sin((float)(now % 86400.0) * 7f) : 0f;

            if (shadow)
            {
                // Over the ground, just above the road: stretched out ahead, the more the nearer the road.
                float reach = Mathf.Lerp(3f, 16f, warn);
                shadow.position = new Vector3(point.x, a0.y + 0.06f, point.z) + heading * reach;
                shadow.rotation = Quaternion.LookRotation(heading, Vector3.up);
                shadow.localScale = new Vector3(9f, 1f, Mathf.Lerp(25f, 40f, warn));
                if (shadowRenderer)
                {
                    block.Clear();
                    block.SetColor(BaseColorId, new Color(0.02f + warn * 0.1f * pulse, 0.02f, 0.03f, Mathf.Lerp(0.4f, 0.72f + 0.2f * pulse, warn)));
                    shadowRenderer.SetPropertyBlock(block);
                }
            }
            bool blink = warn > 0f && Mathf.Repeat((float)(now % 86400.0) * 2.6f, 1f) < 0.5f;
            for (int i = 0; i < beacons.Length; i++)
            {
                if (!beacons[i]) continue;
                bool on = blink == (i % 2 == 0) && warn > 0f;
                block.Clear();
                block.SetColor(BaseColorId, on ? new Color(1f, 0.55f, 0.08f) : new Color(0.22f, 0.13f, 0.06f));
                beacons[i].SetPropertyBlock(block);
            }
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ================= The looks =================

        void DriftLogs(double now)
        {
            if (riverLength <= 0f) return;
            for (int k = 0; k < logs.Length; k++)
            {
                if (!logs[k]) continue;
                float d = (float)((now * 2.4 + k * (riverLength / Mathf.Max(1, logs.Length))) % riverLength);
                int i = 0;
                while (i < river.Length - 2 && riverAt[i + 1] < d) i++;
                float share = (d - riverAt[i]) / Mathf.Max(0.01f, riverAt[i + 1] - riverAt[i]);
                Vector3 at = Vector3.Lerp(river[i], river[i + 1], share);
                float across = Mathf.Sin(k * 2.1f) * 14f, bob = Mathf.Sin((float)(now % 86400.0) * 0.9f + k) * 0.08f;
                Vector3 way = (river[i + 1] - river[i]).normalized;
                logs[k].position = at + Vector3.Cross(Vector3.up, way) * across + Vector3.up * bob;
                logs[k].rotation = Quaternion.LookRotation(way) * restInverse * Quaternion.AngleAxis(25f + 40f * k, Vector3.up);
            }
        }

        void Fly(float t)
        {
            for (int k = 0; k < pteros.Length; k++)
            {
                if (!pteros[k]) continue;
                float r = 230f + 95f * k;
                float angle = k * 2.4f + t * (17f + k) / r * (k % 2 == 0 ? 1f : -1f);
                Vector3 spoke = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 way = Vector3.Cross(Vector3.up, spoke) * (k % 2 == 0 ? -1f : 1f);
                pteros[k].position = pteroCentre + spoke * r + Vector3.up * (60f + 12f * k + 5f * Mathf.Sin(t * 0.4f + k));
                pteros[k].rotation = Quaternion.AngleAxis(13f * (k % 2 == 0 ? 1f : -1f), way) * Quaternion.LookRotation(way) * restInverse;
            }
        }

        static double Now(bool physics)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return physics ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return physics ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }
    }
}
