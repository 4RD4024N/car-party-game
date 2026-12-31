using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Impact;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.Modes
{
    /// <summary>The wrecks and rocks raining on the climb, on this machine: a shadow gathers on the road, the thing comes in from over the edge and stays there,
    /// or bursts. All of it from the list and the server's clock, so every machine sees the same.</summary>
    public sealed class LavaClimbFalls
    {
        // the flight: seconds of it seen, its speed as it lands (down, and in from over the edge) and the pull on it
        const float Flies = 1.75f, Down = 14f, In = 5.5f, Pull = 18f, SolidAfter = 0.25f, ShadowFor = LavaMode.RainWarns;
        const float ChunksFor = 1.1f;
        // it burns this long after it landed, and the ground under it glows this long
        const float BurnsFor = 5f, GlowsFor = 7f;
        const int Chunks = 6, RockKinds = 2, WreckKinds = 2;

        static readonly Color Dust = new(0.24f, 0.2f, 0.19f, 0.85f);
        static readonly int DarkId = Shader.PropertyToID("_Dark"), SoftId = Shader.PropertyToID("_Soft"), HeatId = Shader.PropertyToID("_Heat"), SeedId = Shader.PropertyToID("_Seed"),
            FireId = Shader.PropertyToID("_Fire"), LooseId = Shader.PropertyToID("_Loose"), CrackSizeId = Shader.PropertyToID("_CrackSize"), GlowId = Shader.PropertyToID("_CrackGlow"),
            LavaYId = Shader.PropertyToID("_LavaY");

        sealed class Thing
        {
            public int kind;
            public ClimbFall fall;
            public GameObject go, shadow, scar, trail;
            public Renderer shade, burn;
            // a rock's own: it cools by itself
            public Material hot;
            public Collider solid;
            public Transform[] chunks;
            public LavaClimbPath.Spot spot;
            public Vector3 at;
            public Quaternion turn;
            public bool landed, over;
            // how hard its trail burns now
            public float burns;
        }

        readonly Transform root;
        readonly Dictionary<int, Thing> things = new();
        readonly Stack<Thing>[] spare = { new(), new(), new(), new() };
        readonly HashSet<int> listed = new();
        readonly List<int> gone = new();
        readonly Material rock, shade, scorch;
        // models: what is seen, and the plain hull each rolls and hits with
        readonly Mesh[] boulders = new Mesh[RockKinds], hulls = new Mesh[RockKinds];
        readonly MeshFilter[] wrecks = new MeshFilter[WreckKinds], wrecksFar = new MeshFilter[WreckKinds];
        readonly List<Material> hots = new();
        readonly Mesh flat;
        readonly DriveSurface stone;
        readonly MaterialPropertyBlock block = new();

        /// <summary>The road they come down on.</summary>
        public LavaRoute Route { get; set; } = LavaClimbRoute.For(1);

        public int Count => things.Count;

        public LavaClimbFalls(Transform parent, Vector3 centre, Material rock)
        {
            root = new GameObject("ClimbFalls").transform;
            root.SetParent(parent, false);
            root.position = centre;
            this.rock = rock;
            var dark = Shader.Find("CarParty/Fall Shadow");
            if (dark) shade = new Material(dark) { name = "FallShadow" };
            else Debug.LogError("[Lava] Shader CarParty/Fall Shadow not found.");
            var scarred = Shader.Find("CarParty/Fall Scar");
            if (scarred) scorch = new Material(scarred) { name = "FallScar" };
            else Debug.LogError("[Lava] Shader CarParty/Fall Scar not found.");
            var look = LavaLook.Instance;
            if (!look) Debug.LogError("[Lava] No Resources/LavaLook; what falls has no shape.");
            for (int i = 0; look && i < WreckKinds; i++)
            {
                wrecks[i] = look.Piece("Wreck" + i);
                wrecksFar[i] = look.Piece("Wreck" + i + "Far");
            }
            for (int i = 0; look && i < RockKinds; i++)
            {
                boulders[i] = look.Piece("Boulder" + i).sharedMesh;
                hulls[i] = look.Piece("BoulderHull" + i).sharedMesh;
            }
            flat = new Mesh { name = "FallShadow" };
            flat.SetVertices(new List<Vector3> { new(-1f, 0f, -1f), new(-1f, 0f, 1f), new(1f, 0f, 1f), new(1f, 0f, -1f) });
            flat.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            flat.RecalculateBounds();
            stone = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find("Stone") : null;
        }

        /// <summary>Each frame: what is on the list, where it is at this moment of the server's clock.</summary>
        public void Refresh(List<ClimbFall> falls, double now)
        {
            listed.Clear();
            foreach (var fall in falls)
            {
                listed.Add(fall.Id);
                // another round's, under the same number
                if (things.TryGetValue(fall.Id, out var thing) && !thing.fall.Equals(fall))
                {
                    PutAway(thing);
                    thing = null;
                }
                if (thing == null) things[fall.Id] = thing = Put(fall);
                Show(thing, (float)(fall.Lands - now));
            }
            gone.Clear();
            foreach (int id in things.Keys)
                if (!listed.Contains(id)) gone.Add(id);
            foreach (int id in gone)
            {
                PutAway(things[id]);
                things.Remove(id);
            }
        }

        Thing Put(in ClimbFall fall)
        {
            var thing = spare[fall.Kind].Count > 0 ? spare[fall.Kind].Pop() : Make(fall.Kind);
            thing.fall = fall;
            thing.spot = Route.At(fall.S);
            thing.landed = thing.over = false;
            thing.solid.enabled = false;
            // sunk a little: it came down hard
            thing.at = root.position + thing.spot.At(fall.Out, fall.IsRock ? fall.Size * 0.3f : 0.66f);
            thing.turn = Quaternion.LookRotation(thing.spot.forward, thing.spot.up) * Quaternion.Euler(0f, fall.Turn, 0f);
            thing.go.transform.localScale = Vector3.one * (fall.IsRock ? fall.Size : 1f);
            thing.go.SetActive(false);
            thing.shadow.transform.SetPositionAndRotation(root.position + thing.spot.At(fall.Out, 0.07f), thing.turn);
            thing.shadow.SetActive(true);
            thing.scar.transform.SetPositionAndRotation(root.position + thing.spot.At(fall.Out, 0.05f), thing.turn);
            // a rock's own breadth and half as much round it, a car's length and a little
            thing.scar.transform.localScale = fall.IsRock ? new Vector3(fall.Size, 1f, fall.Size) * 0.95f : new Vector3(2.1f, 1f, 3.1f);
            thing.scar.SetActive(false);
            Burning(thing, 0f);
            Heat(thing, 1f);
            return thing;
        }

        Thing Make(int kind)
        {
            var thing = new Thing { kind = kind };
            if (kind < 2)
            {
                thing.go = Wreck(kind);
                ImpactSurfaceTag.Set(thing.go, ImpactSurface.MetalCar);
            }
            else
            {
                if (rock)
                {
                    thing.hot = new Material(rock) { name = "FallenRock" };
                    thing.hot.SetFloat(LooseId, 1f);
                    thing.hot.SetFloat(CrackSizeId, 1.25f);
                    thing.hot.SetFloat(GlowId, 2.6f);
                    // it rolls about: no lava of the mountain's shows on it
                    thing.hot.SetFloat(LavaYId, -10000f);
                    hots.Add(thing.hot);
                }
                thing.go = Rock("FallenRock", kind - 2, thing.hot);
                var hull = thing.go.AddComponent<MeshCollider>();
                // the simple hull first: made convex before it, the collider works out the shown rock's mesh, which has too many faces
                hull.sharedMesh = hulls[kind - 2];
                hull.convex = true;
                ImpactSurfaceTag.Set(thing.go, ImpactSurface.Concrete);
                if (stone) DriveSurfaceTag.Set(thing.go, stone);
                thing.chunks = new Transform[Chunks];
                for (int i = 0; i < Chunks; i++)
                {
                    thing.chunks[i] = Rock("RockChunk", i % RockKinds, thing.hot).transform;
                    thing.chunks[i].gameObject.SetActive(false);
                }
            }
            thing.solid = thing.go.GetComponent<Collider>();
            thing.shadow = OnRoad("FallShadow", shade, out thing.shade);
            thing.scar = OnRoad("FallScar", scorch, out thing.burn);
            thing.trail = Fx.FxEmitters.FallTrail(root);
            return thing;
        }

        GameObject OnRoad(string name, Material material, out Renderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = flat;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        // a burnt-out car, a plainer one from down the road
        GameObject Wreck(int kind)
        {
            var go = new GameObject("FallenWreck");
            go.transform.SetParent(root, false);
            go.AddComponent<BoxCollider>().size = new Vector3(LavaClimbHazards.WreckWide, 1.4f, LavaClimbHazards.WreckLong);
            var seen = new List<Renderer>();
            foreach (var piece in new[] { wrecks[kind], wrecksFar[kind] })
            {
                if (!piece) continue;
                var part = new GameObject("Look");
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = piece.sharedMesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = piece.GetComponent<MeshRenderer>().sharedMaterials;
                seen.Add(renderer);
            }
            if (seen.Count == 2)
            {
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.09f, new[] { seen[0] }), new LOD(0.006f, new[] { seen[1] }) });
                group.RecalculateBounds();
            }
            return go;
        }

        GameObject Rock(string name, int kind, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = boulders[kind];
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        void PutAway(Thing thing)
        {
            thing.go.SetActive(false);
            thing.shadow.SetActive(false);
            thing.scar.SetActive(false);
            Burning(thing, 0f);
            if (thing.chunks != null)
                foreach (var chunk in thing.chunks) chunk.gameObject.SetActive(false);
            spare[thing.kind].Push(thing);
        }

        static float Width(in ClimbFall fall) => fall.IsRock ? fall.Size : 2.2f;

        static void Burning(Thing thing, float strength)
        {
            if (thing.burns == strength) return;
            thing.burns = strength;
            Fx.FxEmitters.Burn(thing.trail, strength, Width(thing.fall));
        }

        void Heat(Thing thing, float heat)
        {
            // the crust closes over, but what is inside stays hot
            if (thing.hot) thing.hot.SetFloat(FireId, Mathf.Lerp(0.12f, 1f, heat));
            block.Clear();
            block.SetFloat(HeatId, heat * heat);
            block.SetFloat(SeedId, thing.fall.Id * 7.3f % 50f);
            thing.burn.SetPropertyBlock(block);
        }

        void Show(Thing thing, float left)
        {
            if (thing.over) return;
            if (left > 0f)
            {
                // wide and faint while it is high up, the thing's own size and nearly black as it comes in
                float near = 1f - Mathf.Clamp01(left / ShadowFor), size = Mathf.Lerp(1.9f, 1.25f, near);
                var half = thing.fall.IsRock ? Vector2.one * (thing.fall.Size * 0.5f) : new Vector2(LavaClimbHazards.WreckWide, LavaClimbHazards.WreckLong) * 0.5f;
                thing.shadow.transform.localScale = new Vector3(half.x * size, 1f, half.y * size);
                block.Clear();
                block.SetFloat(DarkId, Mathf.Lerp(0.5f, 0.96f, near));
                block.SetFloat(SoftId, Mathf.Lerp(0.6f, 0.15f, near));
                thing.shade.SetPropertyBlock(block);
                bool seen = left < Flies;
                if (thing.go.activeSelf != seen) thing.go.SetActive(seen);
                if (!seen) return;
                var at = InFlight(thing, left);
                thing.go.transform.SetPositionAndRotation(at, Tumble(thing.fall, left) * thing.turn);
                if (thing.trail) thing.trail.transform.position = at;
                Burning(thing, 1f);
                return;
            }
            if (!thing.landed)
            {
                thing.landed = true;
                thing.shadow.SetActive(false);
                thing.go.transform.SetPositionAndRotation(thing.at, thing.turn);
                thing.go.SetActive(!thing.fall.Breaks);
                thing.scar.SetActive(true);
                Burning(thing, 0f);
                if (thing.trail) thing.trail.transform.position = thing.at + Vector3.up * 0.3f;
                // one that was down before this machine drew it makes no noise
                if (left > -0.6f && Application.isPlaying) Lands(thing);
            }
            float since = -left;
            Heat(thing, 1f - Mathf.Clamp01(since / GlowsFor));
            if (thing.fall.Breaks) Burst(thing, since);
            else
            {
                if (since >= SolidAfter) thing.solid.enabled = true;
                // low flames on it for a while; what came down long ago is out
                Burning(thing, since < BurnsFor ? 0.3f : 0f);
            }
            thing.over = since >= GlowsFor;
        }

        static Vector3 InFlight(Thing thing, float left) =>
            thing.at + Vector3.up * (Down * left + 0.5f * Pull * left * left) + Vector3.ProjectOnPlane(thing.spot.outward, Vector3.up) * (In * left);

        static Quaternion Tumble(in ClimbFall fall, float left) =>
            Quaternion.AngleAxis(left * (110f + fall.Id * 37 % 130), Quaternion.Euler(0f, fall.Id * 71 % 360, 0f) * new Vector3(1f, 0.3f, 0f).normalized);

        // the pieces of a burst rock: thrown up and out, gone before they would lie in the way
        void Burst(Thing thing, float since)
        {
            bool done = since >= ChunksFor;
            for (int i = 0; i < Chunks; i++)
            {
                var chunk = thing.chunks[i];
                if (chunk.gameObject.activeSelf == done) chunk.gameObject.SetActive(!done);
                if (done) continue;
                var way = Quaternion.Euler(0f, thing.fall.Turn + i * 360f / Chunks, 0f) * Vector3.forward;
                float quick = 3.5f + (thing.fall.Id * 13 + i * 29) % 40 * 0.1f;
                chunk.position = thing.at + way * (thing.fall.Size * 0.25f + quick * since) + Vector3.up * ((3f + quick * 0.5f) * since - 0.5f * Pull * since * since);
                chunk.rotation = Quaternion.AngleAxis(since * 400f, Vector3.Cross(Vector3.up, way)) * Quaternion.Euler(i * 50f, i * 80f, 0f);
                chunk.localScale = Vector3.one * (thing.fall.Size * (0.24f + 0.05f * (i % 3)) * Mathf.Clamp01((ChunksFor - since) * 4f));
            }
        }

        static void Lands(Thing thing)
        {
            Vector3 ground = thing.at - Vector3.up * 0.5f;
            bool rock = thing.fall.IsRock;
            float weight = rock ? Mathf.InverseLerp(1.4f, 3.9f, thing.fall.Size) : 0.6f;
            Fx.FxBursts.DustRing(ground, Mathf.Lerp(1.6f, 3f, weight), Dust);
            Fx.FxBursts.Impact(ground, 1f);
            Fx.FxBursts.Lava(ground, (rock ? Mathf.Lerp(0.9f, 1.8f, weight) : 0.9f) * (thing.fall.Breaks ? 1.3f : 1f));
            SoundBank.PlayBig(rock ? SoundBank.Thud : SoundBank.Crunch, thing.at, Mathf.Lerp(0.7f, 1f, weight), 10f, 130f);
            var local = Players.NetworkPlayer.Local;
            if (local)
            {
                Vector3 away = local.transform.position - thing.at;
                float near = 1f - away.magnitude / 28f;
                if (near > 0f)
                {
                    CameraShake.Push(away, 0.5f * near);
                    CameraShake.Hit(Mathf.Lerp(0.2f, 0.4f, weight) * near * near);
                }
            }
            // a car under it is knocked out to the side, each by the machine that drives it, before the thing is solid
            float wide = LavaClimbHazards.HalfAcross(thing.fall) + 0.8f, long_ = LavaClimbHazards.HalfAlong(thing.fall) + 1.7f;
            foreach (var car in CarController.All)
            {
                if (!car || !car.IsInWorld || !car.Simulate || !car.Body || car.Body.isKinematic) continue;
                Vector3 off = car.Body.worldCenterOfMass - thing.at;
                float across = Vector3.Dot(off, thing.spot.outward);
                if (Mathf.Abs(across) > wide || Mathf.Abs(Vector3.Dot(off, thing.spot.forward)) > long_ || Mathf.Abs(off.y) > 3f) continue;
                // one that bursts slows it and shoves it; one that stays has to get it out of the way
                float hard = thing.fall.Breaks ? 3f : 7f;
                if (thing.fall.Breaks) car.Body.AddForce(-car.Body.linearVelocity * 0.45f, ForceMode.VelocityChange);
                car.Body.AddForce(thing.spot.outward * (across < 0f ? -hard : hard) + Vector3.up * (hard * 0.5f), ForceMode.VelocityChange);
            }
        }

        public void Clear()
        {
            Drop(flat);
            Drop(shade);
            Drop(scorch);
            foreach (var hot in hots) Drop(hot);
            hots.Clear();
            if (root) Drop(root.gameObject);
            things.Clear();
        }

        static void Drop(Object thing)
        {
            if (!thing) return;
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }
    }
}
