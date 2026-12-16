using System.Collections.Generic;
using System.Text.RegularExpressions;
using CarParty.Audio;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>Small map decor a car used to pass through like a ghost (cones, crates, barrels, chairs, sacks: DECO_ and other
    /// collider-less pieces) is knocked flying when a car drives into it. Each machine does it for whatever car it sees there,
    /// and the decor never stops a car, so nothing has to agree over the network. BRK_ props are networked and left alone.</summary>
    public static class MapSmashables
    {
        const float SmallestSize = 0.15f, LargestSize = 2.6f; // m, the decor's largest side
        const int MostPerScene = 600;

        static readonly Regex Words = new("[A-Z]?[a-z]+", RegexOptions.Compiled);
        static readonly HashSet<Scene> scanned = new();

        // what a word in a name makes it: its sound and kg
        static readonly Dictionary<string, (ImpactSound sound, float mass)> Kinds = new()
        {
            ["cone"] = (ImpactSound.Plastic, 4f), ["bollard"] = (ImpactSound.Plastic, 6f), ["bucket"] = (ImpactSound.Plastic, 3f),
            ["bin"] = (ImpactSound.Plastic, 10f), ["trash"] = (ImpactSound.Plastic, 10f), ["chair"] = (ImpactSound.Plastic, 6f),
            ["stool"] = (ImpactSound.Plastic, 5f), ["umbrella"] = (ImpactSound.Plastic, 6f), ["parasol"] = (ImpactSound.Plastic, 6f),
            ["crate"] = (ImpactSound.Wood, 20f), ["box"] = (ImpactSound.Wood, 12f), ["pallet"] = (ImpactSound.Wood, 18f),
            ["cart"] = (ImpactSound.Wood, 30f), ["table"] = (ImpactSound.Wood, 20f), ["bench"] = (ImpactSound.Wood, 30f),
            ["barrel"] = (ImpactSound.Wood, 25f), ["keg"] = (ImpactSound.Wood, 20f), ["cask"] = (ImpactSound.Wood, 25f),
            ["basket"] = (ImpactSound.Wood, 5f), ["sign"] = (ImpactSound.Wood, 12f), ["signpost"] = (ImpactSound.Wood, 15f),
            ["drum"] = (ImpactSound.Metal, 25f), ["can"] = (ImpactSound.Metal, 8f), ["tin"] = (ImpactSound.Metal, 6f),
            ["mailbox"] = (ImpactSound.Metal, 20f), ["hydrant"] = (ImpactSound.Metal, 40f), ["toolbox"] = (ImpactSound.Metal, 10f),
            ["sack"] = (ImpactSound.Soft, 25f), ["sandbag"] = (ImpactSound.Soft, 25f), ["hay"] = (ImpactSound.Soft, 25f),
            ["bale"] = (ImpactSound.Soft, 25f), ["tyre"] = (ImpactSound.Rubber, 12f), ["tire"] = (ImpactSound.Rubber, 12f),
            ["pot"] = (ImpactSound.Concrete, 15f), ["planter"] = (ImpactSound.Concrete, 30f), ["vase"] = (ImpactSound.Concrete, 8f),
            ["jar"] = (ImpactSound.Concrete, 6f), ["bottle"] = (ImpactSound.Glass, 2f),
        };

        // words that keep a thing where it is, whatever else it is called
        static readonly HashSet<string> Keep = new()
        {
            "lamp", "light", "crowd", "person", "people", "spectator", "flag", "tree", "palm", "rock", "boulder", "house", "wall",
            "container", "bay", "beacon", "ski", "cable", "target", "goal", "ramp", "kerb", "road", "gate", "door", "goalpost", "post", "lift", "spawn",
        };

        static readonly string[] KeepPrefixes = { "MK_", "COL_", "ROAD_", "SOLID_", "BLD_", "WATER_", "ROT_", "BRK_" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            scanned.Clear();
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneUnloaded -= OnUnloaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.sceneUnloaded -= OnUnloaded;
            SceneManager.sceneUnloaded += OnUnloaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Scan(SceneManager.GetSceneAt(i));
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) => Scan(scene);

        static void OnUnloaded(Scene scene) => scanned.Remove(scene);

        static void Scan(Scene scene)
        {
            if (!scene.isLoaded || !scanned.Add(scene)) return;
            var found = new List<(Transform item, ImpactSound sound, float mass)>();
            foreach (var root in scene.GetRootGameObjects()) Collect(root.transform, found);
            int count = 0;
            foreach (var (item, sound, mass) in found)
            {
                if (count++ >= MostPerScene) break;
                if (!TrySize(item, out var bounds, true)) continue;
                Smashable.Add(item, bounds, sound, mass, scene);
            }
        }

        /// <summary>Every item under root that is smashable decor; never looks inside one, or inside networked, moving or marker things.</summary>
        public static void Collect(Transform t, List<(Transform item, ImpactSound sound, float mass)> found)
        {
            if (!t.gameObject.activeInHierarchy && Application.isPlaying) return;
            foreach (var prefix in KeepPrefixes) if (t.name.StartsWith(prefix)) return;
            if (t.TryGetComponent<Rigidbody>(out _) || t.GetComponent("NetworkObject")) return;
            if (Kind(t.name, out var sound, out float mass) && Loose(t))
            {
                found.Add((t, sound, mass));
                return;
            }
            for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), found);
        }

        /// <summary>What a name says it is; false for anything that is not small loose decor.</summary>
        public static bool Kind(string name, out ImpactSound sound, out float mass)
        {
            sound = ImpactSound.Wood;
            mass = 0f;
            bool any = false;
            foreach (Match m in Words.Matches(name))
            {
                string word = m.Value.ToLowerInvariant();
                if (Keep.Contains(word)) return false;
                if (!any && (Kinds.TryGetValue(word, out var kind) || word.EndsWith("s") && Kinds.TryGetValue(word[..^1], out kind)))
                {
                    (sound, mass) = kind;
                    any = true;
                }
            }
            return any;
        }

        // nothing in it stops a car or is driven by something else; it is drawn
        static bool Loose(Transform t)
        {
            if (t.GetComponentInChildren<Collider>(true) || t.GetComponentInChildren<Rigidbody>(true)) return false;
            if (!t.GetComponentInChildren<MeshRenderer>(true)) return false;
            for (var up = t.parent; up; up = up.parent)
                if (up.TryGetComponent<Rigidbody>(out _) || up.name.StartsWith("ROT_")) return false;
            return true;
        }

        /// <summary>The world box of its drawn meshes, if it is the size of decor (and, at play, not baked into a static batch).</summary>
        public static bool TrySize(Transform item, out Bounds bounds, bool playing)
        {
            bounds = default;
            bool any = false;
            foreach (var r in item.GetComponentsInChildren<MeshRenderer>())
            {
                if (playing && r.isPartOfStaticBatch) return false;
                if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (!any) return false;
            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            return largest >= SmallestSize && largest <= LargestSize;
        }
    }

    /// <summary>One piece of decor waiting for a car: a trigger box over it (Ignore Raycast, so nothing aims at it);
    /// a car going through knocks it flying, with a knock of its kind and a puff of dust.</summary>
    public sealed class Smashable : MonoBehaviour
    {
        const float LeastSpeed = 1.5f;  // m/s: slower and the car just pushes through quietly
        const float Life = 20f;         // s it lies about before sinking away
        const float Carry = 0.85f;      // share of the car's speed it takes
        static readonly int IgnoreRaycast = 2;

        Transform item;
        ImpactSound sound;
        float mass;

        public static void Add(Transform item, Bounds bounds, ImpactSound sound, float mass, Scene scene)
        {
            var go = new GameObject("Smash " + item.name) { layer = IgnoreRaycast };
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = bounds.center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.Max(bounds.size, Vector3.one * 0.3f);
            var s = go.AddComponent<Smashable>();
            s.item = item;
            s.sound = sound;
            s.mass = mass;
        }

        void OnTriggerEnter(Collider other)
        {
            var body = other.attachedRigidbody;
            if (!body || !body.TryGetComponent(out CarController car) || !item) return;
            Vector3 carVelocity = car.Velocity;
            float speed = carVelocity.magnitude;
            if (speed < LeastSpeed) return;
            Smash(car, carVelocity, speed);
        }

        void Smash(CarController car, Vector3 carVelocity, float speed)
        {
            Destroy(gameObject);
            var me = Players.NetworkPlayer.Local;
            if (me && me.Car == car) Players.PlayerStats.AddSmashed();
            var root = item;
            item = null;

            // its own box, round its meshes in its own space
            var toRoot = root.worldToLocalMatrix;
            var local = new Bounds();
            bool any = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                var b = filter.sharedMesh.bounds;
                var m = toRoot * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) local = new Bounds(corner, Vector3.zero); else local.Encapsulate(corner);
                    any = true;
                }
            }
            if (!any) return;
            root.gameObject.isStatic = false;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = local.center;
            collider.size = Vector3.Max(local.size, Vector3.one * 0.06f);
            var rb = root.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (car.AllColliders != null)
                foreach (var own in car.AllColliders)
                    if (own) Physics.IgnoreCollision(collider, own);

            // light things fly higher; it goes the car's way and a little aside
            float light = Mathf.InverseLerp(40f, 3f, mass);
            Vector3 aside = Vector3.Cross(Vector3.up, carVelocity.normalized) * Random.Range(-1f, 1f);
            rb.linearVelocity = carVelocity * Carry + (Vector3.up * Mathf.Lerp(1.5f, 4.5f, light) + aside * 2f) * Mathf.Clamp01(speed / 12f + 0.3f);
            rb.angularVelocity = Random.insideUnitSphere * Mathf.Lerp(4f, 12f, light);

            // a wheel landing on it knows what it is (docs/SURFACES.md)
            string ground = sound switch
            {
                ImpactSound.Metal => "Metal", ImpactSound.Soft => "Dirt", ImpactSound.Concrete => "Stone",
                ImpactSound.Wood => "Wood", _ => "Concrete",
            };
            var registry = Surfaces.DriveSurfaces.Registry;
            var surface = registry != null ? registry.Find(ground) : null;
            if (surface != null) Surfaces.DriveSurfaceTag.Set(root.gameObject, surface);

            var lost = root.gameObject.AddComponent<LostPanel>();
            lost.life = Life;
            lost.ownsMeshes = false;
            lost.sound = sound;
            lost.hideOnly = true;

            Vector3 at = root.TransformPoint(local.center);
            float loud = Mathf.Clamp01(0.35f + speed / 25f);
            Audio.OneShotPool.Play(SoundBank.ImpactClip(sound, Random.Range(0, SoundBank.ImpactVariants)), at, loud, Random.Range(0.9f, 1.1f), true, 0, 45f);
            FxBursts.Dust(at, Mathf.Clamp(local.size.magnitude, 0.6f, 2f), new Color(0.62f, 0.58f, 0.52f, 0.5f));

            // the one simulating the car feels the weight it hit, a touch
            if (car.Simulate && car.Body && !car.Body.isKinematic)
            {
                float share = mass / Mathf.Max(400f, car.Body.mass);
                car.Body.linearVelocity -= carVelocity * Mathf.Min(share, 0.04f);
            }
        }
    }
}
