using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Surfaces;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The climb's road and mountain on this machine: only the legs from the lava to a little over a lap above the highest car stand, the rest wait in a pool.
    /// Each leg is its road, the flank under it down to the road a lap below (<see cref="LavaClimbShape"/>) and its breakable railing; over the topmost stands the summit.</summary>
    public sealed class LavaClimbRoad
    {
        /// <summary>Legs kept standing over the highest car.</summary>
        public const int LegsAhead = 9;
        /// <summary>However far apart the cars are.</summary>
        public const int MostLegs = 48;
        const float SummitClimbs = 8f;
        /// <summary>Legs over the highest car a new round's road has at once; the ones above follow, one a frame.</summary>
        const int LegsAtOnce = 2;

        static readonly Color RoadStone = new(0.4f, 0.39f, 0.42f), EdgeLine = new(0.95f, 0.92f, 0.84f), OpenLine = new(1f, 0.5f, 0.08f),
            RailLight = new(0.9f, 0.87f, 0.8f), RailRed = new(0.78f, 0.16f, 0.12f), LavaHot = new(1f, 0.36f, 0.05f);
        static readonly int LavaYId = Shader.PropertyToID("_LavaY"), AxisId = Shader.PropertyToID("_Axis"),
            HotId = Shader.PropertyToID("_Hot"), WidthId = Shader.PropertyToID("_Width"), FlowId = Shader.PropertyToID("_Flow"), GlowId = Shader.PropertyToID("_Glow"),
            ScaleId = Shader.PropertyToID("_Scale");

        readonly Transform root;
        readonly float baseY;
        readonly Material[] materials, railMaterials;
        readonly Material rock, stream;
        readonly Mesh piece;
        readonly List<Mesh> made = new();
        readonly Stack<Leg> spare = new();
        readonly SortedDictionary<int, Leg> standing = new();
        readonly List<Leg> baking = new();
        readonly List<int> drop = new();
        readonly DriveSurface surface;
        readonly Transform summit, smoke;
        int seed;
        // a new round's road is not all up yet
        bool settling;

        public int Standing => standing.Count;
        public int Made { get; private set; }

        struct Bake : IJob
        {
            public EntityId mesh;
            public void Execute() => Physics.BakeMesh(mesh, false);
        }

        sealed class Leg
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
        public Material Rock => rock;

        public LavaClimbRoad(Transform parent, Vector3 centre)
        {
            root = new GameObject("ClimbRoad").transform;
            root.SetParent(parent, false);
            root.position = centre;
            baseY = centre.y;
            root.gameObject.AddComponent<RailingSweep>();

            rock = Themed("CarParty/Lava Climb Rock", LavaClimbShape.Dark);
            rock.SetVector(AxisId, centre);
            stream = Themed("CarParty/Tron Caldera Lava", LavaHot);
            stream.SetColor(HotId, LavaHot);
            stream.SetFloat(WidthId, LavaClimbShape.StreamHalf);
            stream.SetFloat(FlowId, 2f);
            stream.SetFloat(GlowId, 1.3f);
            stream.SetFloat(ScaleId, 1.8f);
            materials = new[] { Painted(RoadStone, Fx.MapPaint.Kind.Asphalt), rock, Painted(EdgeLine), Painted(OpenLine), stream };
            railMaterials = new[] { Painted(RailLight, Fx.MapPaint.Kind.Metal), Painted(RailRed, Fx.MapPaint.Kind.Metal) };

            surface = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find("Asphalt") : null;
            if (!surface) Debug.LogError("[Lava] No drive surface named Asphalt.");
            var look = LavaLook.Instance;
            piece = look ? look.Piece("Rail").sharedMesh : null;
            if (!piece) Debug.LogError("[Lava] No Resources/LavaLook; the climb has no railing, summit or peaks.");

            Scenery("Peaks");
            summit = Scenery("Summit");
            var column = Application.isPlaying ? Fx.FxEmitters.SmokeColumn(root, centre, 14f) : null;
            if (column) smoke = column.transform;
        }

        Material Themed(string shader, Color instead)
        {
            var found = Shader.Find(shader);
            if (!found)
            {
                Debug.LogError($"[Lava] Shader {shader} not found; plain colour instead.");
                return new Material(ArenaKit.Lit(instead));
            }
            return new Material(found) { name = shader };
        }

        static Material Painted(Color color, Fx.MapPaint.Kind kind = Fx.MapPaint.Kind.Paint)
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
        Transform Scenery(string name)
        {
            var at = new GameObject(name).transform;
            at.SetParent(root, false);
            var shown = LavaLook.Instance ? LavaLook.Instance.Stand(name, at, ShadowCastingMode.Off) : null;
            if (!shown) return at;
            var with = shown.sharedMaterials;
            for (int i = 0; i < with.Length; i++) with[i] = with[i] && with[i].name.EndsWith("Stream") ? stream : rock;
            shown.sharedMaterials = with;
            return at;
        }

        /// <summary>The legs that have to stand with the lava and the highest car at these heights (over the start).</summary>
        public static (int first, int last) Needed(float lava, float highest)
        {
            // a leg goes once its upper end, lean, rail and all, is under
            int first = Mathf.Max(-1, LavaClimbPath.LegAt((lava - 4f) / LavaClimbPath.Grade));
            int last = LavaClimbPath.LegAt(Mathf.Max(lava, highest) / LavaClimbPath.Grade) + LegsAhead;
            return (first, Mathf.Min(last, first + MostLegs - 1));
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
            var (first, last) = Needed(lava, highest);
            int atOnce = !fresh ? int.MinValue : standing.Count == 0 ? last : LavaClimbPath.LegAt(Mathf.Max(lava, highest) / LavaClimbPath.Grade) + LegsAtOnce;
            drop.Clear();
            foreach (int n in standing.Keys)
                if (n < first || n > last + 2) drop.Add(n);
            foreach (int n in drop)
            {
                PutAway(standing[n]);
                standing.Remove(n);
            }
            bool waiting = false;
            for (int n = first; n <= last; n++)
            {
                bool stands = standing.TryGetValue(n, out var old);
                if (stands && old.seed == seed) continue;
                if (n > atOnce && most-- <= 0)
                {
                    waiting = true;
                    break;
                }
                if (stands) PutAway(old);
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
            Crown(fresh || settling);
            settling &= waiting;
        }

        static void Baked(Leg leg)
        {
            leg.bake.Complete();
            leg.collider.sharedMesh = leg.solid;
        }

        // the summit stands inside the topmost lap, and climbs as the road does
        void Crown(bool atOnce)
        {
            int top = -1;
            foreach (int n in standing.Keys) top = n;
            float foot = LavaClimbPath.Start(top - 2) * LavaClimbPath.Grade, wide = LavaClimbPath.Apart(top + 1) - 8f;
            var at = Vector3.up * foot;
            var size = new Vector3(wide, wide, wide);
            float step = atOnce ? float.MaxValue : SummitClimbs * Time.deltaTime;
            summit.localPosition = Vector3.MoveTowards(summit.localPosition, at, step);
            summit.localScale = Vector3.MoveTowards(summit.localScale, size, step);
            if (smoke) smoke.position = summit.TransformPoint(Vector3.up * LavaClimbShape.SummitTall);
        }

        Leg PutUp(int n)
        {
            var leg = spare.Count > 0 ? spare.Pop() : Make();
            leg.seed = seed;
            bool openStart = LavaClimbPath.OpenEdge(seed, n), openEnd = LavaClimbPath.OpenEdge(seed, n + 1);
            LavaClimbShape.Leg(seed, n, openStart, openEnd, leg.look, leg.solid);
            leg.collider.sharedMesh = null;
            leg.bake = new Bake { mesh = leg.solid.GetEntityId() }.Schedule();
            baking.Add(leg);
            Rail(leg, n, openStart, openEnd);
            leg.go.SetActive(true);
            return leg;
        }

        // ---- the railing: drawn as one mesh, each stretch solid by itself; torn loose, a stretch is drawn by itself

        void Rail(Leg leg, int n, bool openStart, bool openEnd)
        {
            var poses = LavaClimbShape.RailPoses(seed, n, openStart, openEnd);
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

        public void Clear()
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

        static void Drop(Object thing)
        {
            if (!thing) return;
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }
    }
}
