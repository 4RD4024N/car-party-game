using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// A car park's bay lamps in one mesh and one draw, bay after bay: a lamp's colour is in its corners (CarParty/Map Coat). The posts under them are one mesh too;
    /// a car leans a post over with its lamp (<see cref="PostSway"/>). Only the bays that changed are written again.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class ParkBayLamps : MonoBehaviour
    {
        // the coat's alpha: up to a half how smooth a paint is, above it a lamp's brightness over four
        const byte Unlit = 90, Burning = 255;

        [Tooltip("How many corners of the mesh each bay's lamp has.")]
        [SerializeField] int corners;
        [Tooltip("The posts the lamps stand on, one mesh in the bays' order; empty: nothing a car can lean over (lamps under a roof).")]
        [SerializeField] MeshFilter posts;

        // what Map Coat reads of a corner
        [StructLayout(LayoutKind.Sequential)]
        struct Corner
        {
            public Vector3 at, normal;
            public Color32 colour;
        }

        // a mesh of its own, bay after bay, whose bays are written one at a time
        sealed class Row
        {
            static readonly VertexAttributeDescriptor[] Layout =
            {
                new(VertexAttribute.Position), new(VertexAttribute.Normal), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            };

            public readonly Mesh Mesh;
            public readonly int PerBay;
            readonly Corner[] rest, now;

            public Row(MeshFilter filter, int perBay)
            {
                var source = filter.sharedMesh;
                PerBay = perBay;
                var at = source.vertices;
                var normals = source.normals;
                var colours = source.colors32;
                rest = new Corner[at.Length];
                for (int i = 0; i < rest.Length; i++) rest[i] = new Corner { at = at[i], normal = normals[i], colour = colours[i] };
                now = (Corner[])rest.Clone();
                Mesh = new Mesh { name = source.name, hideFlags = HideFlags.DontSave, indexFormat = source.indexFormat };
                Mesh.MarkDynamic();
                Mesh.SetVertexBufferParams(now.Length, Layout);
                Mesh.SetVertexBufferData(now, 0, 0, now.Length);
                Mesh.SetTriangles(source.triangles, 0, false);
                // room for a post lying down
                var bounds = source.bounds;
                bounds.Expand(4f);
                Mesh.bounds = bounds;
                filter.sharedMesh = Mesh;
            }

            public int Bays => now.Length / PerBay;

            // a post is the same to all sides of its foot
            public Vector3 Foot(int bay)
            {
                var box = new Bounds(rest[bay * PerBay].at, Vector3.zero);
                for (int i = bay * PerBay; i < (bay + 1) * PerBay; i++) box.Encapsulate(rest[i].at);
                return new Vector3(box.center.x, box.min.y, box.center.z);
            }

            public void Paint(int bay, Color32 colour)
            {
                for (int i = bay * PerBay; i < (bay + 1) * PerBay && i < now.Length; i++) now[i].colour = colour;
            }

            public void Lean(int bay, Vector3 foot, Quaternion turn)
            {
                for (int i = bay * PerBay; i < (bay + 1) * PerBay; i++)
                {
                    now[i].at = foot + turn * (rest[i].at - foot);
                    now[i].normal = turn * rest[i].normal;
                }
            }

            public void Write(int bay) =>
                Mesh.SetVertexBufferData(now, bay * PerBay, bay * PerBay, PerBay, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        Row lamps, stands;
        PostSway sway;
        Vector3[] feet;
        bool[] changed;
        bool any;

        public int Corners { get => corners; set => corners = value; }
        public MeshFilter Posts { get => posts; set => posts = value; }

        public void Show(int bay, Color colour, bool lit)
        {
            Ready();
            if (bay < 0 || bay >= lamps.Bays) return;
            Color32 c = colour;
            c.a = lit ? Burning : Unlit;
            lamps.Paint(bay, c);
            changed[bay] = any = true;
        }

        void Ready()
        {
            if (lamps != null) return;
            lamps = new Row(GetComponent<MeshFilter>(), corners);
            changed = new bool[lamps.Bays];
            if (!posts || !posts.sharedMesh || posts.sharedMesh.vertexCount % lamps.Bays != 0) return;
            stands = new Row(posts, posts.sharedMesh.vertexCount / lamps.Bays);
            feet = new Vector3[lamps.Bays];
            var world = new Vector3[feet.Length];
            for (int i = 0; i < feet.Length; i++)
            {
                feet[i] = stands.Foot(i);
                world[i] = posts.transform.TransformPoint(feet[i]);
            }
            sway = new PostSway(world);
        }

        void Update() => Sway(Time.deltaTime);

        /// <summary>Moves the posts on by a step, with the cars that touch them.</summary>
        public void Sway(float dt)
        {
            Ready();
            if (sway == null) return;
            sway.Step(dt);
            var own = Quaternion.Inverse(posts.transform.rotation);
            for (int i = 0; i < feet.Length; i++)
            {
                if (!sway.Changed(i)) continue;
                var turn = own * sway.Lean(i) * posts.transform.rotation;
                stands.Lean(i, feet[i], turn);
                stands.Write(i);
                // the lamps' mesh hangs on the same root at the same place
                lamps.Lean(i, feet[i], turn);
                changed[i] = any = true;
            }
        }

        /// <summary>Pushes the posts as a car at this place in the world would.</summary>
        public void Shove(Vector3 car, float dt)
        {
            Ready();
            sway?.Shove(car, dt);
        }

        void LateUpdate() => Flush();

        public void Flush()
        {
            if (!any) return;
            any = false;
            for (int i = 0; i < changed.Length; i++)
            {
                if (!changed[i]) continue;
                changed[i] = false;
                lamps.Write(i);
            }
        }

        void OnDestroy()
        {
            if (lamps != null) Destroy(lamps.Mesh);
            if (stands != null) Destroy(stands.Mesh);
        }
    }
}
