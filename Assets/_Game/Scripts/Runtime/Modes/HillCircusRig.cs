using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Big top of the Circus hill map: cannon and trapeze hazards, run from the server clock so nothing is sent</summary>
    public class HillCircusRig : MonoBehaviour
    {
        public const float CannonEvery = 15f;
        const float CannonWarn = 2.5f;
        const float FlightTime = 1.0f;
        const float BallGravity = 15.5f;
        const float AimSpread = 12f;
        const float ReloadAfter = 6f;

        const float TrapezeOffset = 5f;
        const float TrapezeLower = 2f, TrapezeRaise = 2f;
        const float TrapezeAmplitude = 26f;
        const float TrapezeParked = 9f;
        const float TrapezeClearance = 0.8f;
        const float TrapezeYawStep = 47f;

        // measures from HillCircus.py
        const float DrumRadius = 7f, DrumChord = 6.55f, RampLength = 6f, RampHalfWidth = 2.47f;
        const float FloorRadius = 23.5f, NetDepth = 6f;

        static readonly List<HillCircusRig> live = new();

        public static bool OwnsHazards => live.Count > 0;

        public static HillCircusRig Current => live.Count > 0 ? live[0] : null;

        [SerializeField] Transform center, hill;
        [SerializeField] Transform cannon, cannonPivot, ball, fuse;
        [SerializeField] Transform[] ramps = new Transform[0];
        [SerializeField] Transform trapeze, swivel, trapezePivot;
        [SerializeField] Transform[] ropes = new Transform[0];
        [SerializeField] Transform[] followSpots = new Transform[0], washSpots = new Transform[0];
        [SerializeField] Transform[] buntings = new Transform[0], buntingEnds = new Transform[0];
        [SerializeField] Transform[] crowds = new Transform[0];
        [SerializeField] Renderer[] flashes = new Renderer[0];

        public void Collect()
        {
            var all = GetComponentsInChildren<Transform>(true);
            Transform Find(string name)
            {
                foreach (var t in all)
                    if (t.name == name)
                        return t;
                return null;
            }
            Transform[] Numbered(string prefix)
            {
                var found = new List<Transform>();
                for (int i = 1; i < 64; i++)
                {
                    var t = Find(prefix + i);
                    if (!t) break;
                    found.Add(t);
                }
                return found.ToArray();
            }
            center = Find("MK_ARENA_CENTER");
            hill = Find("MK_HILL");
            cannon = Find("ANIM_HillCircusCannon");
            cannonPivot = Find("MK_CANNON");
            ball = Find("ANIM_HillCircusBall");
            fuse = Find("MK_CANNON_FUSE");
            ramps = Numbered("MK_RAMP_");
            trapeze = Find("ANIM_HillCircusTrapeze");
            swivel = Find("ANIM_HillCircusTrapezeSwivel");
            trapezePivot = Find("MK_TRAPEZE");
            ropes = Numbered("ANIM_HillCircusTrapezeRope_");
            followSpots = Numbered("ANIM_HillCircusFollowSpot_");
            washSpots = Numbered("ANIM_HillCircusWashSpot_");
            buntings = Numbered("ANIM_HillCircusBunting_");
            buntingEnds = Numbered("MK_BUNT_END_");
            crowds = Numbered("ANIM_HillCircusCrowd_");
            var flashList = new List<Renderer>();
            foreach (var t in Numbered("GLOW_HillCircusFlash_"))
                if (t.TryGetComponent(out Renderer r)) flashList.Add(r);
            flashes = flashList.ToArray();
        }

        bool Complete => center && hill && cannon && cannonPivot && ball && trapeze && swivel && trapezePivot && ramps.Length == 4;

        Rigidbody ballBody, barBody, cannonBody;
        Collider ballCollider;
        Renderer[] ballRenderers;
        Quaternion cannonRest, swivelRest, barRest;
        Vector3 cannonRestPosition, ballOffsetRest;
        Vector3 aimRest;
        Vector3 barAxisRest;
        Vector3[] hookLocal, ropeTopLocal;
        Vector3[] ropeAxisLocal;
        Vector3[] ropeScaleRest;
        Quaternion[] ropeRotRest;
        Vector3[] ropeDirRest;
        float[] ropeLengthRest;
        Quaternion[] buntingRest;
        Vector3[] buntingAxis;
        Vector3[] crowdRest;
        float ballRadius = 1.1f;
        Light[] followLights, washLights;

        void Awake()
        {
            if (!Complete) Collect();
            if (!Complete)
            {
                Debug.LogWarning("[CarParty] HillCircusRig: the big top's parts were not all found; its hazards are off.");
                enabled = false;
                return;
            }
            cannonBody = Kinematic(cannon.gameObject, box: true);
            barBody = Kinematic(trapeze.gameObject, box: true);
            ballBody = Kinematic(ball.gameObject, box: false);
            ballCollider = ball.GetComponent<Collider>();
            ballRenderers = ball.GetComponentsInChildren<Renderer>(true);
            if (ball.TryGetComponent(out MeshFilter ballMesh) && ballMesh.sharedMesh)
                ballRadius = ball.TransformVector(Vector3.right * ballMesh.sharedMesh.bounds.extents.x).magnitude;

            cannonRest = cannon.rotation;
            cannonRestPosition = cannon.position;
            ballOffsetRest = ball.position - cannon.position;
            aimRest = Flat(center.position - cannonPivot.position).normalized;

            swivelRest = swivel.rotation;
            barRest = trapeze.rotation;
            barAxisRest = Flat(trapeze.TransformDirection(LongAxis(trapeze, out _, out _))).normalized;
            hookLocal = new Vector3[ropes.Length];
            ropeTopLocal = new Vector3[ropes.Length];
            ropeAxisLocal = new Vector3[ropes.Length];
            ropeScaleRest = new Vector3[ropes.Length];
            ropeRotRest = new Quaternion[ropes.Length];
            ropeDirRest = new Vector3[ropes.Length];
            ropeLengthRest = new float[ropes.Length];
            for (int i = 0; i < ropes.Length; i++)
            {
                var rope = ropes[i];
                ropeTopLocal[i] = swivel.InverseTransformPoint(rope.position);
                float along = Vector3.Dot(Flat(rope.position - trapeze.position), barAxisRest);
                Vector3 hook = trapeze.position + barAxisRest * along + Vector3.up * 0.5f;
                hookLocal[i] = trapeze.InverseTransformPoint(hook);
                ropeAxisLocal[i] = LongAxis(rope, out float length, out _);
                ropeScaleRest[i] = rope.localScale;
                ropeRotRest[i] = rope.rotation;
                ropeDirRest[i] = rope.TransformDirection(ropeAxisLocal[i]).normalized;
                ropeLengthRest[i] = rope.TransformVector(ropeAxisLocal[i] * length).magnitude;
            }

            buntingRest = new Quaternion[buntings.Length];
            buntingAxis = new Vector3[buntings.Length];
            for (int i = 0; i < buntings.Length; i++)
            {
                buntingRest[i] = buntings[i].rotation;
                var end = i < buntingEnds.Length ? buntingEnds[i] : null;
                Vector3 to = end ? end.position - buntings[i].position : buntings[i].right;
                buntingAxis[i] = to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.right;
            }
            crowdRest = new Vector3[crowds.Length];
            for (int i = 0; i < crowds.Length; i++) crowdRest[i] = crowds[i].localPosition;

            followLights = LightsOf(followSpots);
            washLights = LightsOf(washSpots);
            foreach (var light in followLights) Beam(light, new Color(1f, 0.93f, 0.75f, 0.06f));
            for (int i = 0; i < washLights.Length; i++)
                if (washLights[i]) Beam(washLights[i], new Color(washLights[i].color.r, washLights[i].color.g, washLights[i].color.b, 0.045f));

            ShowBall(loaded: true);
        }

        void OnEnable()
        {
            if (!live.Contains(this)) live.Add(this);
        }

        void OnDisable() => live.Remove(this);

        static Rigidbody Kinematic(GameObject go, bool box)
        {
            if (!go.GetComponent<Collider>())
            {
                if (box) go.AddComponent<BoxCollider>();
                else go.AddComponent<SphereCollider>();
            }
            if (!go.TryGetComponent(out Rigidbody body)) body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        static Vector3 LongAxis(Transform t, out float length, out int index)
        {
            length = 1f;
            index = 1;
            if (!t.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return Vector3.down;
            var b = filter.sharedMesh.bounds;
            index = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
            length = b.size[index];
            var axis = Vector3.zero;
            axis[index] = b.center[index] < 0f ? -1f : 1f;
            return axis;
        }

        static Light[] LightsOf(Transform[] cans)
        {
            var lights = new Light[cans.Length];
            for (int i = 0; i < cans.Length; i++) lights[i] = cans[i] ? cans[i].GetComponentInChildren<Light>(true) : null;
            return lights;
        }

        static readonly Dictionary<Color32, Material> beamMaterials = new();

        static void Beam(Light light, Color color)
        {
            if (!light || light.type != LightType.Spot) return;
            const int Sides = 18;
            float length = Mathf.Min(light.range * 0.85f, 26f);
            float radius = Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad) * length;
            var vertices = new Vector3[Sides * 2];
            var triangles = new int[Sides * 6];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                vertices[i] = new Vector3(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f, 0.2f);
                vertices[Sides + i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, length);
                int j = (i + 1) % Sides;
                triangles[i * 6 + 0] = i; triangles[i * 6 + 1] = Sides + i; triangles[i * 6 + 2] = Sides + j;
                triangles[i * 6 + 3] = i; triangles[i * 6 + 4] = Sides + j; triangles[i * 6 + 5] = j;
            }
            var mesh = new Mesh { name = "SpotBeam", vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            var go = new GameObject("Beam");
            go.transform.SetParent(light.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Color32 key = color;
            if (!beamMaterials.TryGetValue(key, out var material) || !material)
            {
                material = ArenaKit.Fade(color);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
                beamMaterials[key] = material;
            }
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static double Now(bool physics)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return physics ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return physics ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        static bool Live
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.Mode is KingOfTheHillMode;
            }
        }

        float liveWeight;

        void FixedUpdate()
        {
            double now = Now(physics: true);
            liveWeight = Mathf.MoveTowards(liveWeight, Live ? 1f : 0f, Time.fixedDeltaTime / 1.2f);
            TickCannon(now);
            TickTrapeze(now);
        }

        long shotFired = long.MinValue;
        long warned = long.MinValue;
        float gunYaw, gunRecoil;
        readonly List<Vector3> path = new();
        int landedAt = -1;
        bool landingSounded;
        bool ballOut;

        const float PathStep = 0.02f;

        static float Hash01(long k)
        {
            unchecked
            {
                ulong x = (ulong)k * 0x9E3779B97F4A7C15UL;
                x ^= x >> 29;
                x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 32;
                return (x & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static float AimOf(long k) => (Hash01(k) * 2f - 1f) * AimSpread;

        void TickCannon(double now)
        {
            long last = (long)System.Math.Floor(now / CannonEvery);
            long next = last + 1;
            float sinceLast = (float)(now - last * (double)CannonEvery);
            float toNext = (float)(next * (double)CannonEvery - now);
            bool live = liveWeight > 0.99f;

            // shots missed by more than a moment are not shown
            if (live && shotFired != last && sinceLast < 0.5f)
            {
                shotFired = last;
                Fire(last);
            }
            if (live && toNext < CannonWarn && warned != next)
            {
                warned = next;
                SoundBank.PlayAt(SoundBank.Whistle, cannonPivot.position, 0.9f);
            }

            float targetYaw = live && toNext < CannonWarn ? AimOf(next) : shotFired == last ? AimOf(last) : gunYaw;
            gunYaw = Mathf.MoveTowards(gunYaw, targetYaw, 18f * Time.fixedDeltaTime);
            gunRecoil = Mathf.MoveTowards(gunRecoil, 0f, 0.5f * Time.fixedDeltaTime);
            var turn = Quaternion.AngleAxis(gunYaw, Vector3.up);
            Vector3 gunPosition = cannonRestPosition + turn * (aimRest * -gunRecoil);
            cannonBody.MovePosition(gunPosition);
            cannonBody.MoveRotation(turn * cannonRest);

            if (shotFired == last && path.Count > 0 && sinceLast <= (path.Count - 1) * PathStep)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(sinceLast / PathStep), 0, path.Count - 2);
                float f = Mathf.Clamp01(sinceLast / PathStep - i);
                Vector3 p = Vector3.Lerp(path[i], path[i + 1], f);
                Vector3 step = path[i + 1] - path[i];
                step.y = 0f;
                var spin = ball.rotation;
                if (step.sqrMagnitude > 1e-6f)
                    spin = Quaternion.AngleAxis(step.magnitude / ballRadius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, step.normalized)) * ball.rotation;
                ballBody.MovePosition(p);
                ballBody.MoveRotation(spin);
                bool onFloor = Flat(p - center.position).magnitude < FloorRadius + 0.5f;
                if (ballCollider) ballCollider.enabled = onFloor;
                if (!ballOut) ShowBall(loaded: false);
                if (!landingSounded && landedAt >= 0 && i >= landedAt)
                {
                    landingSounded = true;
                    SoundBank.PlayAt(SoundBank.Bump, p, 1f);
                    FxBursts.Dust(p - Vector3.up * ballRadius, 2.2f, new Color(0.9f, 0.82f, 0.62f));
                    Cheer();
                }
            }
            else if (shotFired == last && sinceLast < ReloadAfter)
            {
                if (ballOut || IsShown) Hide();
            }
            else
            {
                if (ballOut || !IsShown) ShowBall(loaded: true);
                ballBody.MovePosition(gunPosition + turn * ballOffsetRest);
            }
        }

        bool shown = true;
        bool IsShown => shown;

        void ShowBall(bool loaded)
        {
            shown = true;
            ballOut = !loaded;
            foreach (var r in ballRenderers) r.enabled = true;
            if (ballCollider) ballCollider.enabled = !loaded;
        }

        void Hide()
        {
            shown = false;
            ballOut = false;
            foreach (var r in ballRenderers) r.enabled = false;
            if (ballCollider) ballCollider.enabled = false;
        }

        // same path on every machine: low arc onto the ring, then rolling on into the net
        void Fire(long k)
        {
            float yaw = AimOf(k);
            var turn = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 start = cannonRestPosition + turn * ballOffsetRest;
            Vector3 dir = turn * aimRest;
            Vector3 c = center.position;
            float floorY = c.y, drumTop = hill.position.y;
            float closest = Vector3.Dot(Flat(c - start), dir);
            float land = Mathf.Max(4f, closest - 2.5f);
            float speed = land / FlightTime;

            path.Clear();
            landedAt = -1;
            landingSounded = false;
            float y0 = start.y, y1 = drumTop + ballRadius;
            float vy = (y1 - y0 + 0.5f * BallGravity * FlightTime * FlightTime) / FlightTime;
            Vector3 flat = new(start.x, 0f, start.z);
            float t = 0f;
            for (; t < FlightTime; t += PathStep)
            {
                path.Add(new Vector3(flat.x, y0 + vy * t - 0.5f * BallGravity * t * t, flat.z) + dir * (speed * t));
            }
            landedAt = path.Count;
            Vector3 p = flat + dir * land;
            float y = y1;
            vy = 0f;
            float overEdge = 0f;
            for (int n = 0; n < 600; n++)
            {
                path.Add(new Vector3(p.x, y, p.z));
                float r = Flat(p - c).magnitude;
                if (r > FloorRadius) overEdge += PathStep;
                if (overEdge > 1.4f) break;
                float v = r > FloorRadius ? speed * Mathf.Max(0.25f, 1f - overEdge * 1.2f) : speed;
                p += dir * (v * PathStep);
                float under = Surface(p, floorY, drumTop) + ballRadius;
                vy -= BallGravity * PathStep;
                y += vy * PathStep;
                if (y < under)
                {
                    y = under;
                    vy = vy < -4f ? -vy * 0.3f : 0f;
                }
            }

            ShowBall(loaded: false);
            gunRecoil = 0.6f;
            Vector3 muzzle = path.Count > 0 ? path[0] : start;
            SoundBank.PlayAt(SoundBank.Launch, muzzle, 1f);
            SoundBank.PlayAt(SoundBank.Firework, muzzle, 0.7f);
            FxBursts.Muzzle(muzzle, dir + Vector3.up * 0.7f, 2.2f);
            Color[] confetti = { new(0.95f, 0.2f, 0.2f), new(1f, 0.85f, 0.2f), new(0.25f, 0.5f, 1f), new(0.3f, 0.85f, 0.4f), Color.white };
            for (int i = 0; i < 36; i++)
                FxBursts.Confetti(muzzle, (dir * 9f + Vector3.up * 6f) + Random.insideUnitSphere * 4f, 0.6f, confetti[i % confetti.Length]);
            Cheer();
        }

        float Surface(Vector3 p, float floorY, float drumTop)
        {
            Vector3 c = center.position;
            Vector3 off = Flat(p - c);
            float r = off.magnitude;
            if (r > FloorRadius) return floorY - NetDepth;
            float rise = drumTop - floorY;
            bool onDrum = r <= DrumRadius;
            float best = floorY;
            foreach (var ramp in ramps)
            {
                Vector3 axis = Flat(ramp.position - c).normalized;
                float u = Vector3.Dot(off, axis);
                float w = Mathf.Abs(Vector3.Dot(off, Vector3.Cross(Vector3.up, axis)));
                if (u > DrumChord) onDrum = false;
                if (u >= DrumChord && u <= DrumChord + RampLength && w <= RampHalfWidth)
                    best = Mathf.Max(best, floorY + rise * (DrumChord + RampLength - u) / RampLength);
            }
            return onDrum ? drumTop : best;
        }

        void TrapezePose(double t, out float rope, out float swing, out float yaw)
        {
            float low = Mathf.Max(TrapezeParked + 1f, trapezePivot.position.y - (hill.position.y + TrapezeClearance));
            float half = Mathf.PI * Mathf.Sqrt(low / 9.81f);  // half a pendulum period
            double shifted = t - TrapezeOffset;
            long j = (long)System.Math.Floor(shifted / CannonEvery);
            float q = (float)(shifted - j * (double)CannonEvery);
            float side = (j & 1) == 0 ? 1f : -1f;
            float yawThis = j * TrapezeYawStep % 360f, yawNext = (j + 1) * TrapezeYawStep % 360f;
            yaw = yawThis;
            if (q < TrapezeLower)
            {
                rope = Mathf.Lerp(TrapezeParked, low, Smooth(q / TrapezeLower));
                swing = side * TrapezeAmplitude;
            }
            else if (q < TrapezeLower + half)
            {
                rope = low;
                swing = side * TrapezeAmplitude * Mathf.Cos(Mathf.PI * (q - TrapezeLower) / half);
            }
            else if (q < TrapezeLower + half + TrapezeRaise)
            {
                rope = Mathf.Lerp(low, TrapezeParked, Smooth((q - TrapezeLower - half) / TrapezeRaise));
                swing = -side * TrapezeAmplitude;
            }
            else
            {
                rope = TrapezeParked;
                swing = -side * TrapezeAmplitude;
                float rest = CannonEvery - (TrapezeLower + half + TrapezeRaise);
                yaw = Mathf.LerpAngle(yawThis, yawNext, Smooth((q - TrapezeLower - half - TrapezeRaise) / Mathf.Max(0.5f, rest - 0.5f)));
            }
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        long trapezeCalled = long.MinValue;

        void TickTrapeze(double now)
        {
            TrapezePose(now, out float rope, out float swing, out float yaw);
            float w = liveWeight;
            float idle = 4f * Mathf.Sin((float)(now * 2.0 * System.Math.PI / 6.5));
            rope = Mathf.Lerp(TrapezeParked, rope, w);
            swing = Mathf.Lerp(idle, swing, w);

            long j = (long)System.Math.Floor((now - TrapezeOffset) / CannonEvery);
            if (w > 0.99f && trapezeCalled != j)
            {
                trapezeCalled = j;
                SoundBank.PlayAt(SoundBank.Whistle, trapezePivot.position + Vector3.down * 10f, 0.7f);
                SoundBank.PlayAt(SoundBank.Gust, hill.position + Vector3.up * 3f, 0.45f);
            }

            var turn = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 axis = turn * barAxisRest;
            Vector3 across = Vector3.Cross(Vector3.up, axis);
            float a = swing * Mathf.Deg2Rad;
            Vector3 pivot = trapezePivot.position;
            Vector3 barCentre = pivot + across * (rope * Mathf.Sin(a)) - Vector3.up * (rope * Mathf.Cos(a));
            barBody.MovePosition(barCentre);
            barBody.MoveRotation(Quaternion.AngleAxis(swing, axis) * turn * barRest);
            swivelYaw = yaw;
        }

        float swivelYaw;

        float flashClock, cheerUntil;

        void Cheer() => cheerUntil = Time.time + 2.5f;

        void LateUpdate()
        {
            float t = (float)(Now(physics: false) % 3600.0);
            swivel.rotation = Quaternion.AngleAxis(swivelYaw, Vector3.up) * swivelRest;
            for (int i = 0; i < ropes.Length; i++) Stretch(i);
            AimSpots(t);

            for (int i = 0; i < buntings.Length; i++)
            {
                float angle = 6f * Mathf.Sin(t * Mathf.PI * 2f / 3.4f + i * 0.8f);
                buntings[i].rotation = Quaternion.AngleAxis(angle, buntingAxis[i]) * buntingRest[i];
            }
            bool cheering = Time.time < cheerUntil;
            for (int i = 0; i < crowds.Length; i++)
            {
                float seed = CarParty.Fx.IdleMotion.Seed(i);
                float lift = cheering
                    ? 0.16f * CarParty.Fx.IdleMotion.Hops(Time.time, seed, 3.4f, 0.85f)
                    : CarParty.Fx.IdleMotion.Moves(seed, 0.35f) ? 0.04f * CarParty.Fx.IdleMotion.Hops(Time.time, seed, 0.9f, 0.3f) : 0f;
                crowds[i].localPosition = crowdRest[i] + Vector3.up * lift;
            }
            flashClock -= Time.deltaTime;
            if (flashClock <= 0f)
            {
                flashClock = 0.07f;
                foreach (var flash in flashes)
                    if (flash) flash.enabled = Random.value < (cheering ? 0.45f : 0.16f);
            }
            if (fuse && liveWeight > 0.99f)
            {
                double now = Now(physics: false);
                float toNext = (float)((System.Math.Floor(now / CannonEvery) + 1) * CannonEvery - now);
                if (toNext < CannonWarn && Random.value < 0.35f)
                    FxBursts.Burst(fuse.position, 0.35f, new Color(1f, 0.6f, 0.15f), 4);
            }
        }

        void Stretch(int i)
        {
            var rope = ropes[i];
            Vector3 top = swivel.TransformPoint(ropeTopLocal[i]);
            Vector3 bottom = trapeze.TransformPoint(hookLocal[i]);
            Vector3 along = bottom - top;
            float length = along.magnitude;
            if (length < 0.01f || ropeLengthRest[i] < 1e-4f) return;
            rope.SetPositionAndRotation(top, Quaternion.FromToRotation(ropeDirRest[i], along / length) * ropeRotRest[i]);
            var scale = ropeScaleRest[i];
            int k = Mathf.Abs(ropeAxisLocal[i].x) > 0.5f ? 0 : Mathf.Abs(ropeAxisLocal[i].y) > 0.5f ? 1 : 2;
            scale[k] = ropeScaleRest[i][k] * (length / ropeLengthRest[i]);
            rope.localScale = scale;
        }

        NetworkPlayer KingNow()
        {
            foreach (var p in NetworkPlayer.All)
                if (p && p.IsInWorld && p.Badge.StartsWith("KRAL"))
                    return p;
            return null;
        }

        void AimSpots(float t)
        {
            var king = KingNow();
            Vector3 c = hill.position;
            float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
            for (int i = 0; i < followSpots.Length; i++)
            {
                Vector3 target;
                if (king)
                    target = king.transform.position + new Vector3(Mathf.Cos(t * 1.7f + i * 1.6f), 0f, Mathf.Sin(t * 1.7f + i * 1.6f)) * 0.7f;
                else if (i == 3 && ballOut)
                    target = ball.position;
                else
                {
                    float a = t * 0.35f + i * Mathf.PI * 0.5f;
                    float r = 3f + 9f * (0.5f + 0.5f * Mathf.Sin(t * 0.21f + i * 1.3f));
                    target = new Vector3(c.x + Mathf.Cos(a) * r, center.position.y, c.z + Mathf.Sin(a) * r);
                }
                Aim(followSpots[i], i < followLights.Length ? followLights[i] : null, target, k);
            }
            for (int i = 0; i < washSpots.Length; i++)
            {
                Vector3 from = washSpots[i].position;
                Vector3 outward = Flat(from - c).normalized;
                float swingAngle = 28f * Mathf.Sin(t * 0.25f + i * 1.7f);
                Vector3 target = c + Quaternion.AngleAxis(swingAngle, Vector3.up) * (-outward) * (8f + 5f * Mathf.Sin(t * 0.17f + i));
                target.y = center.position.y;
                Aim(washSpots[i], i < washLights.Length ? washLights[i] : null, target, k * 0.6f);
            }
        }

        static void Aim(Transform can, Light light, Vector3 target, float k)
        {
            if (!can) return;
            Vector3 from = light ? light.transform.position : can.position;
            Vector3 forward = light ? light.transform.forward : -can.up;
            Vector3 want = target - from;
            if (want.sqrMagnitude < 0.01f) return;
            var delta = Quaternion.FromToRotation(forward, want.normalized);
            can.rotation = Quaternion.Slerp(Quaternion.identity, delta, k) * can.rotation;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        /// <summary>Where a bot should drive: foot of the best ramp first (the 1.2 m drum wall stops a car), then up it</summary>
        public static Vector3 Route(Vector3 from, Vector3 to)
        {
            var rig = Current;
            return rig && rig.enabled && rig.Complete ? rig.RouteVia(from, to) : to;
        }

        /// <summary>Routed goal: sent to a ramp's foot a bot keeps some speed instead of stopping</summary>
        public static BotGoal RouteGoal(NetworkPlayer bot, BotGoal goal)
        {
            if (!goal.Active || !bot || !OwnsHazards) return goal;
            Vector3 routed = Route(bot.transform.position, goal.Target);
            if ((routed - goal.Target).sqrMagnitude < 0.01f) return goal;
            goal.Target = routed;
            goal.Speed = Mathf.Max(goal.Speed, 12f);
            return goal;
        }

        Vector3 RouteVia(Vector3 from, Vector3 to)
        {
            Vector3 c = center.position;
            float top = hill.position.y;
            Vector3 fromOff = Flat(from - c), toOff = Flat(to - c);
            bool toRing = toOff.magnitude < DrumRadius + 0.5f && to.y > top - 1.5f;
            bool low = from.y < top - 0.4f;
            if (!toRing || !low || fromOff.magnitude < DrumChord - 0.3f) return to;
            Transform best = null;
            float bestCost = float.MaxValue;
            foreach (var ramp in ramps)
            {
                Vector3 axis = Flat(ramp.position - c).normalized;
                float u = Vector3.Dot(fromOff, axis);
                float w = Mathf.Abs(Vector3.Dot(fromOff, Vector3.Cross(Vector3.up, axis)));
                if (w < RampHalfWidth - 0.4f && u > DrumChord - 0.5f && u < DrumChord + RampLength + 6f) return to;
                Vector3 foot = c + axis * (DrumChord + RampLength + 2.5f);
                float cost = Vector3.Distance(Flat(from), Flat(foot)) + (DrumChord + RampLength);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = ramp;
                }
            }
            if (!best) return to;
            Vector3 lane = Flat(best.position - c).normalized;
            Vector3 approach = c + lane * (DrumChord + RampLength + 2.5f);
            approach.y = c.y;
            return approach;
        }
    }
}
