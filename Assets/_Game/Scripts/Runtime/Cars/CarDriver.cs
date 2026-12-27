using System;
using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The crash test dummy at the wheel, helmet and belts in the player's colour. Holds the rim as it turns, is thrown about by
    /// what the car goes through, looks at rivals and cheers a win. Only for show, worked out on each machine from how the car moves.</summary>
    [DisallowMultipleComponent]
    public sealed class CarDriver : MonoBehaviour
    {
        /// <summary>A model's driving seat, car space.</summary>
        [Serializable]
        public struct Seat
        {
            public Vector3 hips, wheel, wheelAxis;
            public float wheelRadius, floor, recline, size;
        }

        const string NodeName = "Driver", PaintName = "DriverPaint";
        const float SeenTo = 60f;

        // the dummy's own measures (ArtSource/Driver/gen_driver.py)
        const float Waist = 0.05f, ShoulderOut = 0.165f, ShoulderUp = 0.305f, NeckUp = 0.40f, Upper = 0.27f, Lower = 0.25f;
        const float HipsAhead = 0.03f, HipsDown = 0.035f, Leg = 0.375f, SitDepth = 0.085f, HeadTop = 0.275f, BackThick = 0.10f;
        const float ArmStretch = 1.18f;

        enum Bone { Hips, Thighs, Shins, Chest, Head, ArmUpper_L, ArmLower_L, ArmUpper_R, ArmLower_R }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static Mesh figure;
        static Material trimSource, paintSource;

        Seat seat;
        CarController car;
        Transform skin;
        readonly Transform[] bones = new Transform[9];
        Material paint;

        RideFeel ride;
        // chest and head: x pitch, y roll (degrees) on springs of their own, z how far it is pressed down (m)
        Vector3 chest, chestSpeed, head, headSpeed;
        float lookYaw, lookPitch, lookYawSpeed, lookPitchSpeed, wantYaw, wantPitch;
        float nextLook, nextCheck, stillFor, cheer, turned, seed;
        CarController watched;
        bool cheers, hidden;

        /// <summary>Fists up for as long as it is set (the champion on the podium).</summary>
        public bool Cheers { get; set; }

        /// <summary>Puts a driver in a car's body, or paints the one already there. Null when nobody fits in this model.</summary>
        public static CarDriver Sit(Transform body, CarModelLibrary.Entry entry, Color color, CarController car = null)
        {
            CarDriver driver = null;
            var node = body.Find(NodeName);
            if (node) node.TryGetComponent(out driver);
            if (!driver)
            {
                if (entry.driverSeat.size <= 0f || !Load()) return null;
                node = new GameObject(NodeName).transform;
                node.SetParent(body, false);
                // the car's own space, however the model was authored
                var toBody = Quaternion.Inverse(entry.localRotation);
                float scale = Mathf.Max(1e-4f, entry.scale);
                node.localPosition = toBody * -entry.localPosition / scale;
                node.localRotation = toBody;
                node.localScale = Vector3.one / scale;
                driver = node.gameObject.AddComponent<CarDriver>();
                driver.Setup(entry.driverSeat, car);
            }
            driver.paint.SetColor(BaseColorId, color);
            return driver;
        }

        void Setup(in Seat at, CarController owner)
        {
            seat = at;
            car = owner;
            seed = UnityEngine.Random.value * 100f;
            skin = new GameObject("Dummy").transform;
            skin.SetParent(transform, false);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                bones[i].SetParent(skin, false);
            }
            paint = new Material(paintSource) { name = PaintName + " (car)" };
            var renderer = skin.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = figure;
            renderer.bones = bones;
            renderer.rootBone = skin;
            renderer.sharedMaterials = new[] { paint, trimSource };
            renderer.localBounds = new Bounds(seat.hips + new Vector3(0f, 0.25f, 0.25f), new Vector3(0.9f, 1.3f, 1.4f));
            renderer.quality = SkinQuality.Bone1;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Pose();
        }

        void OnDestroy()
        {
            if (!paint) return;
            if (Application.isPlaying) Destroy(paint);
            else DestroyImmediate(paint);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => figure = null;

        // one skinned mesh of the file's parts, each held by its own bone
        static bool Load()
        {
            if (figure) return true;
            var prefab = Resources.Load<GameObject>("Driver/Driver");
            if (!prefab) return false;
            var parts = new Dictionary<string, MeshFilter>();
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true)) parts[filter.name] = filter;
            if (!parts.TryGetValue(nameof(Bone.ArmUpper_L), out var upper) || !parts.TryGetValue(nameof(Bone.ArmLower_L), out var lower)) return false;
            // whichever way the importer turned it, ahead is where the arms reach
            var ahead = Quaternion.LookRotation(Vector3.ProjectOnPlane(lower.transform.position - upper.transform.position, Vector3.up));
            var toAhead = Matrix4x4.Rotate(Quaternion.Inverse(ahead));
            var combine = new[] { new List<CombineInstance>(), new List<CombineInstance>() };
            var weights = new[] { new List<BoneWeight>(), new List<BoneWeight>() };
            for (int bone = 0; bone < 9; bone++)
            {
                if (!parts.TryGetValue(((Bone)bone).ToString(), out var filter)) return false;
                var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                // about its own joint: the bone puts it in place
                var turn = toAhead * Matrix4x4.TRS(Vector3.zero, filter.transform.rotation, filter.transform.lossyScale);
                for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                {
                    bool painted = materials[s].name.StartsWith(PaintName);
                    if (painted) paintSource = materials[s];
                    else trimSource = materials[s];
                    // only this material's vertices
                    var piece = Piece(filter.sharedMesh, s);
                    combine[painted ? 0 : 1].Add(new CombineInstance { mesh = piece, transform = turn });
                    var weight = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
                    for (int v = 0; v < piece.vertexCount; v++) weights[painted ? 0 : 1].Add(weight);
                }
            }
            if (!paintSource || !trimSource) return false;
            var halves = new CombineInstance[2];
            for (int i = 0; i < 2; i++)
            {
                var half = new Mesh();
                half.CombineMeshes(combine[i].ToArray(), true, true);
                halves[i].mesh = half;
                foreach (var c in combine[i]) Drop(c.mesh);
            }
            var mesh = new Mesh { name = "Driver", hideFlags = HideFlags.HideAndDontSave };
            mesh.CombineMeshes(halves, false, false);
            foreach (var half in halves) Drop(half.mesh);
            weights[0].AddRange(weights[1]);
            mesh.boneWeights = weights[0].ToArray();
            var poses = new Matrix4x4[9];
            Array.Fill(poses, Matrix4x4.identity);
            mesh.bindposes = poses;
            mesh.RecalculateBounds();
            figure = mesh;
            return true;
        }

        static Mesh Piece(Mesh source, int submesh)
        {
            var from = source.GetTriangles(submesh);
            Vector3[] at = source.vertices, normals = source.normals;
            var uv = source.uv;
            var index = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            for (int i = 0; i < from.Length; i++)
            {
                if (!index.TryGetValue(from[i], out int to))
                {
                    index[from[i]] = to = v.Count;
                    v.Add(at[from[i]]);
                    n.Add(normals[from[i]]);
                    u.Add(uv[from[i]]);
                }
                from[i] = to;
            }
            var piece = new Mesh();
            piece.SetVertices(v);
            piece.SetNormals(n);
            piece.SetUVs(0, u);
            piece.SetTriangles(from, 0);
            return piece;
        }

        static void Drop(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var eye = Camera.main;
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.3f + 0.1f * (seed % 1f);
                Check(eye);
            }
            bool seen = !hidden && eye && (eye.transform.position - transform.position).sqrMagnitude < SeenTo * SeenTo;
            if (skin.gameObject.activeSelf != seen) skin.gameObject.SetActive(seen);
            if (!seen) return;

            if (ride.Read(transform, dt)) Feel(Mathf.Min(dt, 0.05f));
            else chestSpeed = headSpeed = Vector3.zero;
            stillFor = ride.velocity.sqrMagnitude < 0.5f ? stillFor + dt : 0f;
            Look(eye, dt);
            turned = car ? Mathf.Clamp(car.SteeringWheelTurned, -80f, 80f) : 0f;
            cheer = Mathf.MoveTowards(cheer, cheers || Cheers ? 1f : 0f, dt * 4f);
            Pose();
        }

        void Check(Camera eye)
        {
            var gm = GameManager.Instance;
            hidden = cheers = false;
            if (!car || !gm) return;
            hidden = gm.Mode && !gm.Mode.ShowDrivers && gm.State != GameState.Lobby;
            if (gm.State is GameState.RoundEnd or GameState.MatchEnd)
                foreach (var winner in gm.RoundWinners)
                    cheers |= winner.Car == car;
        }

        void Feel(float dt)
        {
            Vector3 push = transform.InverseTransformDirection(ride.accel) / RideFeel.Gravity;
            // thrown the other way from the push; the seat back is behind, the door beside
            var toChest = new Vector3(Mathf.Clamp(-push.z * 7f, -3f, 18f), Mathf.Clamp(push.x * 4.5f, -6f, 6f), Mathf.Clamp(push.y * 0.012f, -0.02f, 0.035f));
            var toHead = new Vector3(Mathf.Clamp(-push.z * 9f, -14f, 22f), Mathf.Clamp(push.x * 9f, -16f, 16f), 0f);
            for (float left = dt; left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                chestSpeed += ((toChest - chest) * 190f - chestSpeed * 13f) * step;
                chest += chestSpeed * step;
                headSpeed += ((toHead - head) * 260f - headSpeed * 9f) * step;
                head += headSpeed * step;
            }
            chest = new Vector3(Mathf.Clamp(chest.x, -4f, 22f), Mathf.Clamp(chest.y, -7f, 7f), Mathf.Clamp(chest.z, -0.02f, 0.04f));
            head = new Vector3(Mathf.Clamp(head.x, -18f, 26f), Mathf.Clamp(head.y, -20f, 20f), 0f);
            if (!RideFeel.Finite(chest) || !RideFeel.Finite(chestSpeed) || !RideFeel.Finite(head) || !RideFeel.Finite(headSpeed))
                chest = chestSpeed = head = headSpeed = Vector3.zero;
        }

        void Look(Camera eye, float dt)
        {
            // parked with a camera in front: at the player
            if (stillFor > 0.8f && eye && Angles(eye.transform.position, 9f, 100f, out float yaw, out float pitch)) (wantYaw, wantPitch) = (yaw, pitch);
            else
            {
                if (Time.time >= nextLook)
                {
                    // a glance at a rival, then the road again
                    watched = watched ? null : Nearest();
                    nextLook = Time.time + (watched ? UnityEngine.Random.Range(0.8f, 1.8f) : UnityEngine.Random.Range(1f, 3.5f));
                }
                if (watched && Angles(watched.transform.position + Vector3.up * 0.8f, 25f, 100f, out yaw, out pitch)) (wantYaw, wantPitch) = (yaw, pitch);
                else
                {
                    wantYaw = Mathf.Clamp((car ? car.SteeringWheelTurned : 0f) * 0.09f, -28f, 28f) + RideFeel.Gust(Time.time, 0.35f, seed) * 5f;
                    wantPitch = 0f;
                }
            }
            lookYaw = Mathf.SmoothDamp(lookYaw, Mathf.Clamp(wantYaw, -72f, 72f), ref lookYawSpeed, 0.11f, 900f, dt);
            lookPitch = Mathf.SmoothDamp(lookPitch, Mathf.Clamp(wantPitch, -20f, 20f), ref lookPitchSpeed, 0.13f, 900f, dt);
        }

        CarController Nearest()
        {
            CarController best = null;
            float near = 22f * 22f;
            foreach (var other in CarController.All)
            {
                if (!other || other == car || !other.IsInWorld) continue;
                Vector3 to = other.transform.position - transform.position;
                float d = to.sqrMagnitude;
                if (d >= near || Vector3.Dot(to, transform.forward) < -0.2f * Mathf.Sqrt(d)) continue;
                near = d;
                best = other;
            }
            return best;
        }

        bool Angles(Vector3 target, float reach, float side, out float yaw, out float pitch)
        {
            Vector3 to = transform.InverseTransformPoint(target) - (seat.hips + Vector3.up * (0.58f * seat.size));
            yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            return to.sqrMagnitude < reach * reach && Mathf.Abs(yaw) < side;
        }

        void Set(Bone bone, Vector3 position, Quaternion rotation, float stretch = 1f)
        {
            var t = bones[(int)bone];
            t.SetLocalPositionAndRotation(position, rotation);
            t.localScale = new Vector3(1f, 1f, stretch) * seat.size;
        }

        // everything in the car's own space
        void Pose()
        {
            float size = seat.size, hop = cheer * Mathf.Abs(Mathf.Sin(Time.time * 7f + seed));
            Vector3 hips = seat.hips + Vector3.down * chest.z;
            var hipsTurn = Quaternion.Euler(-seat.recline * 0.5f, 0f, 0f);
            Set(Bone.Hips, hips, hipsTurn);

            Vector3 hip = hips + hipsTurn * new Vector3(0f, -HipsDown, HipsAhead) * size;
            float leg = Leg * size, drop = hip.y - (seat.floor + 0.07f), most = leg * 1.96f;
            var foot = new Vector3(hip.x, seat.floor + 0.07f, hip.z + Mathf.Sqrt(Mathf.Max(0.04f, most * most - drop * drop)) * Mathf.Lerp(1f, 0.86f, Mathf.InverseLerp(0.12f, 0.4f, drop)));
            Vector3 knee = Bend(hip, foot, leg, leg, Vector3.up, out _);
            Set(Bone.Thighs, hip, Quaternion.LookRotation(knee - hip, Vector3.up));
            Set(Bone.Shins, knee, Quaternion.LookRotation(foot - knee, Vector3.up));

            float lean = -seat.recline + chest.x + cheer * 4f * hop;
            var chestTurn = Quaternion.Euler(lean, 0f, -chest.y);
            Vector3 waist = hips + Vector3.up * (Waist * size);
            Set(Bone.Chest, waist, chestTurn);
            Set(Bone.Head, waist + chestTurn * new Vector3(0f, NeckUp, 0.005f) * size,
                Quaternion.Euler(head.x * 0.7f + lean * 0.25f, 0f, -head.y) * Quaternion.Euler(lookPitch, lookYaw, 0f));

            Vector3 axis = seat.wheelAxis;
            Vector3 across = Vector3.ProjectOnPlane(Vector3.right, axis).normalized;
            var turn = Quaternion.AngleAxis(turned, axis);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 shoulder = waist + chestTurn * new Vector3(s * ShoulderOut, ShoulderUp, 0f) * size;
                Vector3 hand = seat.wheel + turn * across * (s * seat.wheelRadius);
                if (cheer > 0f)
                {
                    float pump = Mathf.Sin(Time.time * 9f + seed + (s > 0 ? Mathf.PI : 0f)) * 0.5f + 0.5f;
                    hand = Vector3.Lerp(hand, shoulder + new Vector3(s * 0.02f, 0.02f + 0.17f * pump, 0.27f) * size, cheer);
                }
                float reach = (hand - shoulder).magnitude / ((Upper + Lower) * 0.985f * size), stretch = Mathf.Clamp(reach, 1f, ArmStretch);
                Vector3 elbow = Bend(shoulder, hand, Upper * size * stretch, Lower * size * stretch, new Vector3(s * 0.55f, -1f, -0.1f), out hand);
                Set(s < 0 ? Bone.ArmUpper_L : Bone.ArmUpper_R, shoulder, Quaternion.LookRotation(elbow - shoulder, Vector3.up), stretch);
                Set(s < 0 ? Bone.ArmLower_L : Bone.ArmLower_R, elbow, Quaternion.LookRotation(hand - elbow, axis), stretch);
            }
        }

        // where the joint between two lengths goes; end: as far toward it as they reach
        static Vector3 Bend(Vector3 from, Vector3 to, float a, float b, Vector3 hint, out Vector3 end)
        {
            Vector3 way = to - from;
            float d = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.998f);
            way.Normalize();
            end = from + way * d;
            float along = (a * a - b * b + d * d) / (2f * d);
            return from + way * along + Vector3.ProjectOnPlane(hint, way).normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        }

        /// <summary>Where the dummy sits in a model, read off its cabin; size 0 where nobody can. For PrototypeBuilder to keep.</summary>
        public static Seat SeatOf(CarModelLibrary.Entry entry)
        {
            if (!entry.model) return default;
            var root = new GameObject("Seat probe").transform;
            try
            {
                var body = Instantiate(entry.model, root).transform;
                body.SetLocalPositionAndRotation(entry.localPosition, entry.localRotation);
                body.localScale = Vector3.one * entry.scale;
                if (!SteeringWheelVisual.Measure(body, root, out var wheel, out var axis, out float radius))
                {
                    // its yoke is part of the interior, not a node of its own (gen_race_future.py)
                    if (entry.model.name != "race-future") return default;
                    (wheel, axis, radius) = (new Vector3(-0.36f, 0.48f, 0.2f), new Vector3(0f, 0.342f, -0.94f).normalized, 0.15f);
                }

                List<Vector3> triangles = new(), panes = new();
                foreach (var filter in body.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    var mesh = filter.sharedMesh;
                    if (!mesh || !mesh.isReadable || !renderer || filter.name == SteeringWheelVisual.NodeName) continue;
                    var toCar = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    var vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = toCar.MultiplyPoint3x4(vertices[i]);
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var material = renderer.sharedMaterials[Mathf.Min(s, renderer.sharedMaterials.Length - 1)];
                        var into = material && material.name.Contains("Glass") ? panes : triangles;
                        foreach (int i in mesh.GetTriangles(s)) into.Add(vertices[i]);
                    }
                }

                float back = wheel.z - 0.1f - Mathf.Min(Hit(triangles, new Vector3(wheel.x, wheel.y, wheel.z - 0.1f), Vector3.back), 0.75f);
                var over = new Vector3(wheel.x, wheel.y + 0.05f, Mathf.Max(wheel.z - 0.45f, back + 0.15f));
                float cushion = over.y - Mathf.Min(Hit(triangles, over, Vector3.down), 0.5f);
                // the lowest of the roof over the head, the lining's thickness off it
                float Roof(List<Vector3> of)
                {
                    float low = 9f;
                    for (int i = -1; i <= 1; i++)
                        for (int k = -1; k <= 1; k++)
                            low = Mathf.Min(low, over.y + Hit(of, new Vector3(wheel.x + i * 0.07f, over.y, back + 0.14f + k * 0.09f), Vector3.up));
                    return low;
                }
                float roof = Roof(triangles);
                if (roof > 3f) roof = Roof(panes);
                // a high seat is sat into, so the head stays in the window; under an open sky no taller than under a roof
                cushion = Mathf.Min(cushion, wheel.y - 0.26f);
                float room = roof > 3f ? 0.78f : roof - 0.03f - cushion;

                var seat = new Seat { wheel = wheel, wheelAxis = axis, wheelRadius = radius };
                for (seat.size = 1.08f; seat.size > 0.78f; seat.size -= 0.02f)
                {
                    seat.recline = Mathf.Lerp(10f, 32f, (1.08f - seat.size) / 0.26f);
                    if (seat.size * (SitDepth + Waist + NeckUp * Mathf.Cos(seat.recline * Mathf.Deg2Rad) + HeadTop) <= room) break;
                }
                float tilt = seat.recline * Mathf.Deg2Rad;
                seat.hips = new Vector3(wheel.x, cushion + SitDepth * seat.size, 0f);
                seat.hips.z = back + BackThick * seat.size + Mathf.Max(0f, wheel.y - seat.hips.y) * Mathf.Tan(tilt);
                // no further back than the arms reach
                float shoulder = seat.hips.z - ShoulderUp * seat.size * Mathf.Sin(tilt);
                seat.hips.z += Mathf.Max(0f, wheel.z - 0.54f * seat.size - shoulder);
                float floor = Hit(triangles, new Vector3(wheel.x, cushion + 0.08f, wheel.z + 0.1f), Vector3.down);
                seat.floor = Mathf.Max(cushion + 0.08f - Mathf.Min(floor, 0.55f), 0.12f);
                // it was the seat or the engine's box, not the floor
                seat.floor = Mathf.Min(seat.floor, seat.hips.y - 0.3f * seat.size);
                seat.floor = Mathf.Max(seat.floor, 0.12f);
                Debug.Log($"[CarParty] {entry.model.name}: driver size {seat.size:0.00}, recline {seat.recline:0}, room {room:0.00}, hips {seat.hips:F2}, wheel {wheel:F2}, floor {seat.floor:0.00}");
                return seat;
            }
            finally
            {
                DestroyImmediate(root.gameObject);
            }
        }

        // distance to the first face from a point, either side of it
        static float Hit(List<Vector3> triangles, Vector3 from, Vector3 way)
        {
            float best = 9f;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i], ab = triangles[i + 1] - a, ac = triangles[i + 2] - a, p = Vector3.Cross(way, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                Vector3 t = from - a;
                float u = Vector3.Dot(t, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(t, ab);
                float v = Vector3.Dot(way, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float d = Vector3.Dot(ac, q) / det;
                if (d > 0.005f && d < best) best = d;
            }
            return best;
        }
    }
}
