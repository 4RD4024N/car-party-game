using System.Collections.Generic;
using System.IO;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Race ghosts on this machine: the local car's path is kept as it drives, its best lap on each track is saved
    /// (persistentDataPath/ghosts) and, in practice, driven again beside it from the start line with the best Steam friend's
    /// next to it. Only the plain race, and only laps without a round twist count</summary>
    public class LapGhost : MonoBehaviour
    {
        const float Step = 0.05f;
        const int MaxSamples = 6000;            // five minutes a lap
        const int Magic = 0x31475043;           // "CPG1"
        // the line is crossed: near enough sideways, along the lap's first heading
        const float LineHalfWidth = 18f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FadeId = Shader.PropertyToID("_Fade");

        sealed class Run
        {
            public int Ms;
            public float[] Times;
            public Vector3[] Positions;
            public Quaternion[] Rotations;

            public float Duration => Times.Length > 0 ? Times[^1] : 0f;
            public Vector3 Start => Positions[0];
            public Vector3 Heading
            {
                get
                {
                    int i = Mathf.Min(Positions.Length - 1, 10);
                    var d = Positions[i] - Positions[0];
                    d.y = 0f;
                    return d.sqrMagnitude > 0.01f ? d.normalized : Rotations[0] * Vector3.forward;
                }
            }

            public void Pose(float t, out Vector3 position, out Quaternion rotation)
            {
                int hi = System.Array.BinarySearch(Times, t);
                if (hi < 0) hi = ~hi;
                hi = Mathf.Clamp(hi, 1, Times.Length - 1);
                int lo = hi - 1;
                float span = Times[hi] - Times[lo];
                float k = span > 1e-4f ? Mathf.Clamp01((t - Times[lo]) / span) : 0f;
                position = Vector3.LerpUnclamped(Positions[lo], Positions[hi], k);
                rotation = Quaternion.Slerp(Rotations[lo], Rotations[hi], k);
            }
        }

        // the driven path, in Time.time
        readonly List<float> times = new();
        readonly List<Vector3> positions = new();
        readonly List<Quaternion> rotations = new();
        float nextSample;

        string key;
        Run own, friend;
        string friendName;
        byte[] friendData;
        float seenLap;
        float playStart = float.NegativeInfinity;
        float lastSide;
        GameObject ownCar, friendCar;
        Material ownMaterial, friendMaterial;
        int builtModel = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<LapGhost>()) return;
            var go = new GameObject("LapGhost");
            DontDestroyOnLoad(go);
            go.AddComponent<LapGhost>();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            bool racing = gm && gm.IsSpawned && gm.State == GameState.Playing && gm.Mode && gm.Mode.GetType() == typeof(RaceMode)
                          && !string.IsNullOrEmpty(gm.Mode.RecordKey) && local && !local.IsBot && local.Car && local.IsInWorld;
            if (!racing)
            {
                Stop();
                return;
            }

            if (gm.Mode.RecordKey != key)
            {
                Stop();
                key = gm.Mode.RecordKey;
                own = Load(key);
                seenLap = local.LastLap;
            }
            var car = local.Car.transform;
            Sample(car);
            PickUpFriend();

            float lap = local.LastLap;
            if (lap <= 0f) seenLap = 0f;
            else if (!Mathf.Approximately(lap, seenLap))
            {
                seenLap = lap;
                LapDone(gm, lap);
                playStart = Time.time;
            }
            else if (!Playing) WatchLine(car.position);

            // recorded in every race, driven beside the player only alone in practice (in a room the real cars are enough)
            if (SessionManager.Instance && SessionManager.Instance.IsPractice) Drive(local);
            else
            {
                if (ownCar) ownCar.SetActive(false);
                if (friendCar) friendCar.SetActive(false);
            }
        }

        bool Playing => Time.time - playStart <= Longest + 0.5f;

        float Longest => Mathf.Max(own?.Duration ?? 0f, friend?.Duration ?? 0f);

        void Sample(Transform car)
        {
            if (Time.time < nextSample) return;
            nextSample = Time.time + Step;
            times.Add(Time.time);
            positions.Add(car.position);
            rotations.Add(car.rotation);
            if (times.Count > MaxSamples + 200)
            {
                times.RemoveRange(0, 200);
                positions.RemoveRange(0, 200);
                rotations.RemoveRange(0, 200);
            }
        }

        // the first lap begins at the line too: start the ghosts as the car crosses where their lap began
        void WatchLine(Vector3 at)
        {
            var run = own ?? friend;
            if (run == null || run.Positions.Length < 2) return;
            var heading = run.Heading;
            var offset = at - run.Start;
            float side = Vector3.Dot(offset, heading);
            float across = Vector3.Cross(heading, offset).magnitude;
            if (lastSide < 0f && side >= 0f && across < LineHalfWidth && Mathf.Abs(offset.y) < 6f) playStart = Time.time;
            lastSide = side;
        }

        void LapDone(GameManager gm, float seconds)
        {
            // a twist's laps (turbo, low gravity) are not the track's record
            if (gm.Mutator != RoundMutator.None) return;
            int ms = Mathf.RoundToInt(seconds * 1000f);
            if (own != null && own.Ms <= ms) return;
            float from = Time.time - seconds;
            int first = times.FindIndex(t => t >= from - Step);
            // the path does not reach back to the lap's start (joined late, or it was cut)
            if (first < 0 || times[first] - from > 0.25f || times.Count - first < 20) return;
            var run = new Run
            {
                Ms = ms,
                Times = new float[times.Count - first],
                Positions = positions.GetRange(first, times.Count - first).ToArray(),
                Rotations = rotations.GetRange(first, times.Count - first).ToArray(),
            };
            for (int i = 0; i < run.Times.Length; i++) run.Times[i] = Mathf.Max(0f, times[first + i] - from);
            own = run;
            var data = Write(run);
            Save(key, data);
            SteamLeaderboards.OfferGhost(key, true, data);
        }

        void PickUpFriend()
        {
            var ghost = SteamLeaderboards.FriendGhost(key, true);
            if (ghost == null || ghost.Data == friendData) return;
            friendData = ghost.Data;
            friendName = ghost.Name;
            friend = Read(ghost.Data);
        }

        void Drive(NetworkPlayer local)
        {
            float t = Time.time - playStart;
            Place(ref ownCar, ref ownMaterial, own, t, local, new Color(0.8f, 0.92f, 1f, 0.2f), "Ghost (best lap)");
            Place(ref friendCar, ref friendMaterial, friend, t, local, new Color(1f, 0.78f, 0.25f, 0.22f), "Ghost (" + friendName + ")");
        }

        void Place(ref GameObject ghost, ref Material material, Run run, float t, NetworkPlayer local, Color color, string name)
        {
            bool shown = run != null && t >= 0f && t <= run.Duration;
            if (!shown)
            {
                if (ghost) ghost.SetActive(false);
                return;
            }
            var visuals = local.Car.GetComponentInChildren<Cars.CarVisuals>();
            if (visuals && visuals.Model != builtModel)
            {
                builtModel = visuals.Model;
                DestroyCars();
            }
            if (!ghost)
            {
                if (!material)
                {
                    var shader = Shader.Find("Hidden/CarParty/Lap Ghost");
                    if (!shader) return;
                    material = new Material(shader) { name = name };
                }
                material.SetColor(ColorId, color);
                ghost = Build(local.Car.gameObject, material, name);
            }
            run.Pose(t, out var position, out var rotation);
            ghost.transform.SetPositionAndRotation(position, rotation);
            ghost.SetActive(true);
            // gone through when the player's own car is in it
            float near = Vector3.Distance(position, local.Car.transform.position);
            material.SetFloat(FadeId, Mathf.Clamp01((near - 2f) / 4f));
        }

        // the car's look, its first level of detail only, in the ghost's material
        static GameObject Build(GameObject car, Material material, string name)
        {
            var root = new GameObject(name);
            DontDestroyOnLoad(root);
            var skip = new HashSet<Renderer>();
            foreach (var lod in car.GetComponentsInChildren<LODGroup>())
            {
                var levels = lod.GetLODs();
                for (int i = 1; i < levels.Length; i++)
                    foreach (var r in levels[i].renderers)
                        if (r) skip.Add(r);
            }
            var toCar = car.transform.worldToLocalMatrix;
            foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || skip.Contains(renderer)) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                // the underglow's pool and other effects are not the car
                if (renderer.sharedMaterial && renderer.sharedMaterial.shader && renderer.sharedMaterial.shader.name.StartsWith("Hidden/")) continue;
                var part = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform, false);
                var m = toCar * renderer.transform.localToWorldMatrix;
                part.transform.localPosition = m.GetColumn(3);
                part.transform.localRotation = m.rotation;
                part.transform.localScale = m.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var mr = part.GetComponent<MeshRenderer>();
                var mats = new Material[filter.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return root;
        }

        void Stop()
        {
            playStart = float.NegativeInfinity;
            lastSide = 0f;
            if (ownCar) ownCar.SetActive(false);
            if (friendCar) friendCar.SetActive(false);
            if (key == null) return;
            key = null;
            own = friend = null;
            friendData = null;
            times.Clear();
            positions.Clear();
            rotations.Clear();
            DestroyCars();
        }

        void DestroyCars()
        {
            if (ownCar) Destroy(ownCar);
            if (friendCar) Destroy(friendCar);
            ownCar = friendCar = null;
        }

        void OnDestroy()
        {
            DestroyCars();
            if (ownMaterial) Destroy(ownMaterial);
            if (friendMaterial) Destroy(friendMaterial);
        }

        static string PathOf(string key)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) key = key.Replace(c, '_');
            return Path.Combine(Application.persistentDataPath, "ghosts", key + ".ghost");
        }

        static void Save(string key, byte[] data)
        {
            try
            {
                string path = PathOf(key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, data);
            }
            catch (IOException e)
            {
                Debug.LogWarning("[CarParty] ghost not saved: " + e.Message);
            }
        }

        static Run Load(string key)
        {
            try
            {
                string path = PathOf(key);
                return File.Exists(path) ? Read(File.ReadAllBytes(path)) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        static byte[] Write(Run run)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(Magic);
            w.Write(run.Ms);
            w.Write(run.Times.Length);
            for (int i = 0; i < run.Times.Length; i++)
            {
                w.Write(run.Times[i]);
                var p = run.Positions[i];
                w.Write(p.x);
                w.Write(p.y);
                w.Write(p.z);
                var q = run.Rotations[i];
                w.Write(q.x);
                w.Write(q.y);
                w.Write(q.z);
                w.Write(q.w);
            }
            w.Flush();
            return stream.ToArray();
        }

        // a friend's file comes off the network: every number is checked
        static Run Read(byte[] data)
        {
            if (data == null || data.Length < 12) return null;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                if (r.ReadInt32() != Magic) return null;
                int ms = r.ReadInt32(), count = r.ReadInt32();
                if (ms <= 0 || count < 2 || count > MaxSamples || data.Length < 12 + count * 32) return null;
                var run = new Run { Ms = ms, Times = new float[count], Positions = new Vector3[count], Rotations = new Quaternion[count] };
                float last = -1f;
                for (int i = 0; i < count; i++)
                {
                    float t = r.ReadSingle();
                    var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var q = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    if (!float.IsFinite(t) || t < last || !float.IsFinite(p.sqrMagnitude) || p.sqrMagnitude > 1e8f) return null;
                    float qn = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                    if (!float.IsFinite(qn) || qn < 0.5f || qn > 1.5f) return null;
                    last = t;
                    run.Times[i] = t;
                    run.Positions[i] = p;
                    run.Rotations[i] = Quaternion.Normalize(q);
                }
                return run;
            }
            catch (EndOfStreamException)
            {
                return null;
            }
        }
    }
}
