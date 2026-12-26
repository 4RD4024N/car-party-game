using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>One street car of the traffic hunt as every machine shows it: kinematic body, rolling wheels, leaning body, engine voice. Movement comes from <see cref="TrafficSim"/>.</summary>
    public sealed class TrafficCar : MonoBehaviour
    {
        const float Wheelbase = 2.6f;

        Rigidbody body;
        Transform chassis;
        Transform[] wheels;
        Quaternion[] wheelRest;
        float[] wheelRadius;
        float rolled;
        Material paint;
        AudioSource engineSource;
        EngineSynth engine;
        float engineLevel;
        Vector3 lastPosition;
        float lastYaw;
        bool placed;
        float pitch, roll;

        /// <summary>Every street car in the world now (bots steer round them, see BotDriver)</summary>
        public static readonly List<TrafficCar> All = new();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Its speed now (m/s), as it moved</summary>
        public float Speed { get; private set; }
        public int Index { get; private set; }

        /// <summary>The street car a collider belongs to, or null</summary>
        public static TrafficCar Of(Collider collider) =>
            collider && collider.attachedRigidbody ? collider.attachedRigidbody.GetComponent<TrafficCar>() : null;

        /// <summary>Puts a bare body of model in color under root, lowest point on the root's ground; returns its box (for a collider).
        /// drives: its wheels turn; else it only stands there. drawnTo: not drawn past about this many metres (0: always).</summary>
        public static Bounds Dress(Transform root, CarModelLibrary library, int model, Color color, out Transform[] wheels, out Material material,
            bool drives = false, float drawnTo = 0f)
        {
            var chassis = new GameObject("Chassis").transform;
            chassis.SetParent(root, false);
            var street = CarLodTable.Of(library[model].model);
            if (street != null)
            {
                wheels = CarLodTable.Spawn(street, chassis, color, out material, drawnTo);
                var whole = street.bounds;
                float up = -whole.min.y;
                chassis.localPosition = Vector3.up * up;
                whole.center += Vector3.up * up;
                return whole;
            }
            // a model with no street car (a skinned one): its own body
            CarVisuals.SpawnShowBody(library, model, color, chassis, out wheels, out material);
            var toRoot = root.worldToLocalMatrix;
            var bounds = new Bounds();
            bool any = false;
            void EncapsulateMesh(Mesh mesh, Transform part)
            {
                if (!mesh) return;
                var m = toRoot * part.localToWorldMatrix;
                var b = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                    any = true;
                }
            }
            foreach (var filter in chassis.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer && !renderer.enabled) continue;
                EncapsulateMesh(filter.sharedMesh, filter.transform);
            }
            foreach (var skin in chassis.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled) continue;
                EncapsulateMesh(skin.sharedMesh, skin.transform);
            }
            if (!any) bounds = new Bounds(Vector3.up * 0.7f, new Vector3(1.9f, 1.4f, 4.4f));
            float lift = -bounds.min.y;
            chassis.localPosition = Vector3.up * lift;
            bounds.center += Vector3.up * lift;
            Lighten(chassis, drives);
            return bounds;
        }

        // m, corner to corner: what is smaller (mirrors, calipers, lamps) throws no shadow of its own
        const float ShadowFrom = 0.9f;

        // no shadows from the small parts, the unseen inside undrawn
        static void Lighten(Transform chassis, bool drives)
        {
            bool split = false;
            foreach (var node in chassis.GetComponentsInChildren<Transform>(true))
                split |= node.name.StartsWith(CarDamage.PanelPrefix, System.StringComparison.OrdinalIgnoreCase);
            foreach (var renderer in chassis.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (Vector3.Scale(renderer.localBounds.size, renderer.transform.lossyScale).magnitude < ShadowFrom)
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // under the panels, which never come off here; its shadow still closes the gaps
                else if (split && UnderInner(renderer.transform, chassis)) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            if (drives) return;
            // keeps a caliper still on a turning wheel, every frame
            foreach (var part in chassis.GetComponentsInChildren<WheelFixedPart>(true)) Destroy(part);
        }

        static bool UnderInner(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (t.name.StartsWith(CarDamage.InnerPrefix, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void Setup(int index, CarModelLibrary library, int model, Color color)
        {
            Index = index;
            var bounds = Dress(transform, library, model, color, out wheels, out paint, drives: true);
            chassis = transform.Find("Chassis");
            Fx.MapCulling.Add(gameObject, chassis.GetComponentsInChildren<MeshRenderer>(true));
            wheelRest = new Quaternion[wheels.Length];
            wheelRadius = new float[wheels.Length];
            float entryRadius = library[model].wheelRadius;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (!wheels[i]) continue;
                wheelRest[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
                var filter = wheels[i].GetComponentInChildren<MeshFilter>();
                if (filter && filter.sharedMesh)
                {
                    Vector3 extents = Vector3.Scale(filter.sharedMesh.bounds.extents, filter.transform.lossyScale);
                    wheelRadius[i] = Mathf.Max(Mathf.Abs(extents.y), Mathf.Abs(extents.z));
                }
                if (wheelRadius[i] < 0.1f) wheelRadius[i] = entryRadius > 0.1f ? entryRadius : 0.35f;
            }

            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(bounds.center.x, (bounds.max.y + 0.2f) * 0.5f, bounds.center.z);
            box.size = new Vector3(bounds.size.x, bounds.max.y - 0.2f, bounds.size.z);

            var tuning = library[model].tuning;
            var voice = new GameObject("Engine");
            voice.transform.SetParent(transform, false);
            engineSource = voice.AddComponent<AudioSource>();
            SoundBank.Configure3D(engineSource);
            engine = voice.AddComponent<EngineSynth>();
            engine.SetVoice(tuning.engineSound, 1f, tuning.engineDepth, tuning.engineRecording);
            engine.SetCharacter(tuning.summary);
            engineLevel = 0.35f * 0.6f * tuning.engineVolume;
            SetAudible(false);
        }

        void OnDestroy()
        {
            if (paint) Destroy(paint);
        }

        public void SetAudible(bool audible)
        {
            if (!engine || engine.enabled == audible) return;
            engine.enabled = audible;
            engineSource.enabled = audible;
        }

        public bool Audible => engine && engine.enabled;

        /// <summary>Where it is this physics step (moved there, so what it meets is pushed); the first time, put there</summary>
        public void Move(Vector3 position, float yaw)
        {
            Vector3 moved = position - lastPosition;
            float run = Mathf.Sqrt(moved.x * moved.x + moved.z * moved.z);
            if (placed && run > 0.01f && run < 20f) grade = Mathf.Lerp(grade, -Mathf.Atan2(moved.y, run) * Mathf.Rad2Deg, 0.12f);
            var rotation = Quaternion.Euler(grade, yaw, 0f);
            float dt = Mathf.Max(Time.fixedDeltaTime, 1e-4f);
            if (!placed || (position - lastPosition).sqrMagnitude > 400f)
            {
                body.position = position;
                body.rotation = rotation;
                transform.SetPositionAndRotation(position, rotation);
                placed = true;
                lastPosition = position;
                lastYaw = yaw;
                Speed = 0f;
                return;
            }
            float speed = Vector3.Distance(position, lastPosition) / dt;
            float accel = (speed - Speed) / dt;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            Speed = Mathf.Lerp(Speed, speed, 0.5f);
            body.MovePosition(position);
            body.MoveRotation(rotation);
            lastPosition = position;
            lastYaw = yaw;

            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-accel * 0.35f, -2.5f, 2.5f), 0.1f);
            roll = Mathf.Lerp(roll, Mathf.Clamp(yawRate * Mathf.Deg2Rad * Speed * 0.35f, -3f, 3f), 0.1f);
            steer = Speed > 0.5f ? Mathf.Clamp(Mathf.Atan(Wheelbase * yawRate * Mathf.Deg2Rad / Speed) * Mathf.Rad2Deg, -35f, 35f) : steer;
            load = Mathf.Clamp01(0.25f + accel * 0.3f);
        }

        float steer, load, grade;

        void LateUpdate()
        {
            if (!placed) return;
            if (chassis) chassis.localRotation = Quaternion.Euler(pitch, 0f, roll);
            rolled += Speed * Time.deltaTime;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (!wheels[i]) continue;
                float turn = Mathf.Repeat(rolled / wheelRadius[i] * Mathf.Rad2Deg, 360f);
                wheels[i].rotation = transform.rotation * Quaternion.Euler(0f, i < 2 ? steer : 0f, 0f) * Quaternion.Euler(turn, 0f, 0f) * wheelRest[i];
            }
            if (Audible)
            {
                float gearSpan = 7f;
                float revs = Speed < 0.5f ? 0.08f : 0.22f + 0.6f * Mathf.Repeat(Speed, gearSpan) / gearSpan;
                engine.Drive(revs, load, engineLevel * GameSettings.CarVolume);
            }
        }

        public void Honk() => SoundBank.PlayAt(SoundBank.Horn, transform.position, 0.55f * GameSettings.CarVolume);
    }
}
