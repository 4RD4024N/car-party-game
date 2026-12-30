using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Surfaces;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>An endless road on this machine, in legs: only those from the lava to some way over the highest car stand, the rest wait in a pool.
    /// A leg is one mesh, one collider and its breakable railing. What a leg looks like is the map's own (<see cref="LavaClimbRoad"/>, <see cref="LavaTrackRoad"/>).</summary>
    public abstract class LavaRoad
    {
        protected static readonly Color EdgeLine = new(0.95f, 0.92f, 0.84f), OpenLine = new(1f, 0.5f, 0.08f), RailLight = new(0.9f, 0.87f, 0.8f), RailRed = new(0.78f, 0.16f, 0.12f),
            LavaHot = new(1f, 0.36f, 0.05f);
        protected static readonly int LavaYId = Shader.PropertyToID("_LavaY"), AxisId = Shader.PropertyToID("_Axis"),
            HotId = Shader.PropertyToID("_Hot"), WidthId = Shader.PropertyToID("_Width"), FlowId = Shader.PropertyToID("_Flow"), GlowId = Shader.PropertyToID("_Glow"),
            ScaleId = Shader.PropertyToID("_Scale"), TintId = Shader.PropertyToID("_BaseColor");

        protected readonly Transform root;
        protected readonly float baseY;
        /// <summary>By the legs' submeshes; the map's own sets them before the first <see cref="Refresh"/>.</summary>
        protected Material[] materials;
        protected Material rock, stream, loose, distant;
        readonly Material[] railMaterials;
        readonly Mesh piece;
        readonly List<Mesh> made = new();
        readonly Stack<Leg> spare = new();
        protected readonly SortedDictionary<int, Leg> standing = new();
        readonly List<Leg> baking = new();
        readonly List<int> drop = new();
        readonly DriveSurface surface;
        protected int seed;
        // a new round's road is not all up yet
        bool settling;

        public int Standing => standing.Count;
        public int Made { get; private set; }

        struct Bake : IJob
        {
            public EntityId mesh;
            public void Execute() => Physics.BakeMesh(mesh, false);
        }

        protected sealed class Leg
        {
            public GameObject go;
            public Mesh look, solid, railLook;
            public MeshCollider collider;
            public JobHandle bake;
            // the round it was made for
            public int seed;
            public readonly List<BreakableRailing> rails = new();
            // two lists, light and red pieces in turn; a torn piece's part of its list is blanked
            public readonly List<int>[] railTriangles = { new(), new() };
        }

        /// <summary>The mountain's rock, for what comes off it.</summary>
        public Material Rock => loose ? loose : rock;

        protected LavaRoad(Transform parent, Vector3 centre, string name)
        {
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = centre;
            baseY = centre.y;
            root.gameObject.AddComponent<RailingSweep>();
            railMaterials = new[] { Painted(RailLight, Fx.MapPaint.Kind.Metal), Painted(RailRed, Fx.MapPaint.Kind.Metal) };
            surface = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find("Asphalt") : null;
            if (!surface) Debug.LogError("[Lava] No drive surface named Asphalt.");
            var look = LavaLook.Instance;
            piece = look ? look.Piece("Rail").sharedMesh : null;
            if (!piece) Debug.LogError("[Lava] No Resources/LavaLook; the road has no railing and nothing beside it.");
        }

        // ---- the map's own

        /// <summary>The legs that have to stand with the lava and the highest car at these heights (over the start).</summary>
        protected abstract (int first, int last) Wanted(float lava, float highest);

        /// <summary>The leg that is this high.</summary>
        protected abstract int LegAt(float height);

        /// <summary>Legs over the highest car a new round's road has at once; the ones above follow.</summary>
        protected abstract int AtOnce { get; }

        /// <summary>Leg <paramref name="n"/> can be put up now; one that isn't ready is asked for again next frame.</summary>
        protected virtual bool Ready(int n) => true;

        /// <summary>Leg <paramref name="n"/> into its two meshes; where its railing stands comes back.</summary>
        protected abstract List<Pose> Fill(int n, Mesh look, Mesh solid);

        protected virtual void Gone(int n) { }

        protected virtual void After(float lava, float highest, bool atOnce) { }

        protected static Material Themed(string shader, Color instead)
        {
            var found = Shader.Find(shader);
            if (!found)
            {
                Debug.LogError($"[Lava] Shader {shader} not found; plain colour instead.");
                return new Material(ArenaKit.Lit(instead));
            }
            return new Material(found) { name = shader };
        }

        protected static Material Painted(Color color, Fx.MapPaint.Kind kind = Fx.MapPaint.Kind.Paint)
        {
            var made = Fx.MapPaint.Create(color, 0.25f, kind);
            return made ? made : new Material(ArenaKit.Lit(color));
        }

        Mesh Own(Mesh mesh)
        {
            made.Add(mesh);
            return mesh;
        }

        // a model in this mountain's own rock and lava
        protected Transform Scenery(string name, bool peaks = false)
        {
            var at = new GameObject(name).transform;
            at.SetParent(root, false);
            var shown = LavaLook.Instance ? LavaLook.Instance.Stand(name, at, ShadowCastingMode.Off) : null;
            if (!shown) return at;
            var with = shown.sharedMaterials;
            for (int i = 0; i < with.Length; i++) with[i] = with[i] && with[i].name.EndsWith("Stream") ? stream : !with[i] || with[i].name.EndsWith("_Rock") ? distant ? distant : rock : with[i];
            shown.sharedMaterials = with;
            return at;
        }

        /// <summary>Puts up what is needed and takes down what the lava has; <paramref name="most"/> new legs at a time.
        /// The first road goes up whole. For a new round the legs by the cars are made anew at once, the last round's stand in for the others until their turn.</summary>
        public void Refresh(int roundSeed, float lava, float highest, int most = 1)
        {
            rock.SetFloat(LavaYId, baseY + lava);
            bool fresh = roundSeed != seed;
            if (fresh)
            {
                seed = roundSeed;
                settling = true;
            }
            var (first, last) = Wanted(lava, highest);
            int atOnce = !fresh ? int.MinValue : standing.Count == 0 ? last : LegAt(Mathf.Max(lava, highest)) + AtOnce;
            drop.Clear();
            foreach (int n in standing.Keys)
                if (n < first || n > last + 2) drop.Add(n);
            foreach (int n in drop)
            {
                PutAway(standing[n]);
                Gone(n);
                standing.Remove(n);
            }
            bool waiting = false;
            for (int n = first; n <= last; n++)
            {
                bool stands = standing.TryGetValue(n, out var old);
                if (stands && old.seed == seed) continue;
                if (n > atOnce && (most-- <= 0 || !Ready(n)))
                {
                    waiting = true;
                    break;
                }
                if (stands)
                {
                    PutAway(old);
                    Gone(n);
                }
                standing[n] = PutUp(n);
            }
            // two over the last are kept when the cars go down again: not the last round's
            if (!waiting && settling)
            {
                drop.Clear();
                foreach (var (n, leg) in standing)
                    if (leg.seed != seed) drop.Add(n);
                foreach (int n in drop)
                {
                    PutAway(standing[n]);
                    Gone(n);
                    standing.Remove(n);
                }
            }
            JobHandle.ScheduleBatchedJobs();
            for (int i = baking.Count - 1; i >= 0; i--)
            {
                if (!fresh && !baking[i].bake.IsCompleted) continue;
                Baked(baking[i]);
                baking.RemoveAt(i);
            }
            After(lava, highest, fresh || settling);
            settling &= waiting;
        }

        static void Baked(Leg leg)
        {
            leg.bake.Complete();
            leg.collider.sharedMesh = leg.solid;
        }

        Leg PutUp(int n)
        {
            var leg = spare.Count > 0 ? spare.Pop() : Make();
            leg.seed = seed;
            var rails = Fill(n, leg.look, leg.solid);
            leg.collider.sharedMesh = null;
            leg.bake = new Bake { mesh = leg.solid.GetEntityId() }.Schedule();
            baking.Add(leg);
            Rail(leg, rails);
            leg.go.SetActive(true);
            return leg;
        }

        // ---- the railing: drawn as one mesh, each stretch solid by itself; torn loose, a stretch is drawn by itself

        void Rail(Leg leg, List<Pose> poses)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            foreach (var list in leg.railTriangles) list.Clear();
            Vector3[] at = piece ? piece.vertices : new Vector3[0], facing = piece ? piece.normals : new Vector3[0];
            int[] corners = piece ? piece.triangles : new int[0];
            for (int i = 0; i < poses.Count; i++)
            {
                if (i == leg.rails.Count) leg.rails.Add(MakeRail(leg, i));
                var pose = poses[i];
                leg.rails[i].Stand(pose.position, pose.rotation);
                leg.rails[i].GetComponent<Renderer>().enabled = false;
                leg.rails[i].gameObject.SetActive(true);
                int first = vertices.Count;
                for (int v = 0; v < at.Length; v++)
                {
                    vertices.Add(pose.position + pose.rotation * at[v]);
                    normals.Add(pose.rotation * facing[v]);
                }
                foreach (int corner in corners) leg.railTriangles[i & 1].Add(first + corner);
            }
            for (int i = poses.Count; i < leg.rails.Count; i++)
            {
                leg.rails[i].Restore();
                leg.rails[i].gameObject.SetActive(false);
            }
            leg.railLook.Clear();
            leg.railLook.SetVertices(vertices);
            leg.railLook.SetNormals(normals);
            leg.railLook.subMeshCount = 2;
            for (int i = 0; i < 2; i++) leg.railLook.SetTriangles(leg.railTriangles[i], i);
        }

        BreakableRailing MakeRail(Leg leg, int index)
        {
            var go = new GameObject("ClimbRail");
            go.transform.SetParent(leg.go.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = piece;
            go.AddComponent<MeshRenderer>().sharedMaterial = railMaterials[index & 1];
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.up * (LavaClimbShape.PostHigh * 0.5f);
            box.size = new Vector3(LavaClimbShape.PostWide, LavaClimbShape.PostHigh, LavaClimbShape.RailLong);
            ImpactSurfaceTag.Set(go, ImpactSurface.MetalBarrier);
            var rail = go.AddComponent<BreakableRailing>();
            rail.TornLoose += _ =>
            {
                go.GetComponent<Renderer>().enabled = true;
                var list = leg.railTriangles[index & 1];
                int each = piece ? piece.triangles.Length : 0, from = index / 2 * each;
                for (int i = from; i < from + each && i < list.Count; i++) list[i] = 0;
                leg.railLook.SetTriangles(list, index & 1);
            };
            return rail;
        }

        void PutAway(Leg leg)
        {
            if (baking.Remove(leg)) leg.bake.Complete();
            leg.collider.sharedMesh = null;
            leg.go.SetActive(false);
            spare.Push(leg);
        }

        Leg Make()
        {
            Made++;
            var leg = new Leg
            {
                go = new GameObject("ClimbLeg"),
                look = Own(new Mesh { name = "ClimbLeg" }), solid = Own(new Mesh { name = "ClimbLegSolid" }), railLook = Own(new Mesh { name = "ClimbRails" }),
            };
            leg.go.transform.SetParent(root, false);
            leg.go.AddComponent<MeshFilter>().sharedMesh = leg.look;
            leg.go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            leg.collider = leg.go.AddComponent<MeshCollider>();
            if (surface) DriveSurfaceTag.Set(leg.go, surface);
            var rails = new GameObject("Rails");
            rails.transform.SetParent(leg.go.transform, false);
            rails.AddComponent<MeshFilter>().sharedMesh = leg.railLook;
            rails.AddComponent<MeshRenderer>().sharedMaterials = railMaterials;
            return leg;
        }

        public virtual void Clear()
        {
            foreach (var leg in baking) leg.bake.Complete();
            baking.Clear();
            foreach (var mesh in made) Drop(mesh);
            foreach (var material in materials) Drop(material);
            foreach (var material in railMaterials) Drop(material);
            if (root) Drop(root.gameObject);
            standing.Clear();
            spare.Clear();
        }

        protected static void Drop(Object thing)
        {
            if (!thing) return;
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }
    }
}
