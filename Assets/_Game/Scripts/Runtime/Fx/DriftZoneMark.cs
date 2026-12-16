using System.Collections.Generic;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>
    /// The paint of a drift zone: a ribbon laid on the road along the bend, and a low band of light on its outer edge that shows
    /// the bend from further off. Arrows run the way the cars go. While the own car slides in it the arrows race and the stretch
    /// it slid stays lit; a zone slid nearly whole flashes. Only a picture: points are the mode's (<see cref="DriftZone"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DriftZoneMark : MonoBehaviour
    {
        const string MaterialPath = "Party/DriftZone";
        const float Step = 1f, Lift = 0.025f, LightHeight = 1.1f;
        const int Across = 4;
        const float CalmFlow = 1.6f, HotFlow = 11f;     // m/s
        const float LitStays = 1.4f, WholeShare = 0.75f;

        static readonly int SizeId = Shader.PropertyToID("_Size"), StateId = Shader.PropertyToID("_State"), LitId = Shader.PropertyToID("_Lit");

        Mesh mesh;
        Material material;
        float length;
        float flow, heat, flash, lit, from, to, riddenAt = -10f;
        bool hot, whole;

        public static DriftZoneMark Create(Transform parent, DriftZone zone)
        {
            var source = Resources.Load<Material>(MaterialPath);
            if (!source)
            {
                Debug.LogWarning($"[DriftZoneMark] no Resources/{MaterialPath}.");
                return null;
            }
            var go = new GameObject("DriftZone");
            go.transform.SetParent(parent, false);
            var mark = go.AddComponent<DriftZoneMark>();
            mark.length = zone.Length;
            go.transform.position = zone.Middle;
            mark.mesh = Ribbon(zone, go.transform.position);
            go.AddComponent<MeshFilter>().sharedMesh = mark.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            mark.material = new Material(source) { name = "DriftZone (instance)" };
            mark.material.SetVector(SizeId, new Vector4(zone.Depth, zone.Length, zone.Side, 0f));
            renderer.sharedMaterial = mark.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            mark.Show();
            return mark;
        }

        /// <summary>The own car is in the zone this frame, this far along it.</summary>
        public void Ride(float along, bool sliding)
        {
            if (!sliding) return;
            if (Time.time - riddenAt > LitStays)
            {
                from = to = along;
                whole = false;
            }
            riddenAt = Time.time;
            hot = true;
            from = Mathf.Min(from, along);
            to = Mathf.Max(to, along);
            if (whole || to - from < length * WholeShare) return;
            whole = true;
            flash = 1f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            heat = Mathf.MoveTowards(heat, hot ? 1f : 0f, dt * (hot ? 6f : 2f));
            lit = Mathf.MoveTowards(lit, Time.time - riddenAt < LitStays ? 1f : 0f, dt * (hot ? 8f : 1.6f));
            flash = Mathf.MoveTowards(flash, 0f, dt * 1.8f);
            // whole periods of the arrows (the shader's 3.2 m), so the number stays small
            flow = Mathf.Repeat(flow + Mathf.Lerp(CalmFlow, HotFlow, heat) * dt, 3.2f);
            hot = false;
            Show();
        }

        void Show()
        {
            material.SetVector(StateId, new Vector4(flow, heat, flash, 0f));
            material.SetVector(LitId, new Vector4(from, to, lit, 0f));
        }

        /// <summary>Holds a moment of it for pictures taken in the editor.</summary>
        public void Pose(float litFrom, float litTo, float heat)
        {
            (from, to, lit, this.heat) = (litFrom, litTo, heat, heat);
            Show();
        }

        void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Destroy(mesh);
                Destroy(material);
                return;
            }
            DestroyImmediate(mesh);
            DestroyImmediate(material);
        }

        // uv: metres across from the inner edge, metres along, 0 on the road and 1 on the band of light, its height 0..1
        static Mesh Ribbon(DriftZone zone, Vector3 origin)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector4>();
            var triangles = new List<int>();
            int rows = Mathf.Max(2, Mathf.CeilToInt(zone.Length / Step));
            for (int r = 0; r <= rows; r++)
            {
                float along = zone.Length * r / rows;
                Vector3 at = zone.At(along, out var forward);
                Vector3 outward = Vector3.Cross(Vector3.up, forward) * zone.Side;
                for (int c = 0; c <= Across; c++)
                {
                    float across = zone.Depth * c / Across;
                    var p = OnRoad(at + outward * (zone.Inner + across), out var up);
                    vertices.Add(p + up * Lift - origin);
                    normals.Add(up);
                    uvs.Add(new Vector4(across, along, 0f, 0f));
                }
                Vector3 edge = vertices[^1];
                for (int h = 0; h < 2; h++)
                {
                    vertices.Add(edge + Vector3.up * (LightHeight * h));
                    normals.Add(-outward);
                    uvs.Add(new Vector4(zone.Depth, along, 1f, h));
                }
            }
            const int Row = Across + 3;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < Row - 1; c++)
                {
                    if (c == Across) continue; // the road's edge to the light's foot: the same place
                    int a = r * Row + c, b = a + 1, d = a + Row, e = d + 1;
                    triangles.AddRange(zone.Side > 0f ? new[] { a, d, b, b, d, e } : new[] { a, b, d, b, e, d });
                }
            var mesh = new Mesh { name = "DriftZone" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>The road there, or the course's own height where none is found near it.</summary>
        static Vector3 OnRoad(Vector3 p, out Vector3 up)
        {
            up = Vector3.up;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.5f, Vector3.down, Hits, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 found = p;
            for (int i = 0; i < n; i++)
            {
                var hit = Hits[i];
                float off = Mathf.Abs(hit.point.y - p.y);
                if (hit.rigidbody || hit.normal.y < 0.8f || off > 0.6f || off >= best) continue;
                (best, found, up) = (off, hit.point, hit.normal);
            }
            return found;
        }
    }
}
