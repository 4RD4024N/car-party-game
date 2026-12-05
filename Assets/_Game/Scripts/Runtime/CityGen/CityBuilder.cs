using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.CityGen
{
    /// <summary>Turns a <see cref="CityLayout"/> into GameObjects under a container placed at the city's middle (not rotated): flat ground merged into one mesh per colour, boxes shown as their art keys' models, parked cars.</summary>
    public static class CityBuilder
    {
        public const string GroundName = "Ground", BuildingsName = "Buildings", PropsName = "Props", EdgeName = "Edge", CarsName = "ParkedCars";

        /// <summary>Builds the city; meshes and materials made for it are added to <paramref name="owned"/> (destroy them with the city).</summary>
        public static void Build(CityLayout layout, Transform container, CarModelLibrary library, List<Object> owned)
        {
            var ground = Child(container, GroundName);
            var buildings = Child(container, BuildingsName);
            var props = Child(container, PropsName);
            var edge = Child(container, EdgeName);

            Surfaces(layout, ground, owned);
            Vector3 origin = container.position;
            foreach (var box in layout.boxes)
            {
                var parent = box.kind switch
                {
                    CityBoxKind.Building => buildings,
                    CityBoxKind.Ground => ground,
                    CityBoxKind.Wall or CityBoxKind.Skyline or CityBoxKind.Portal => edge,
                    _ => props,
                };
                Make(box, parent, origin);
            }
            if (library && library.Count > 0 && layout.parkedCars.Count > 0) ParkedCars(layout, Child(container, CarsName), library, owned);
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Make(CityBox box, Transform parent, Vector3 origin)
        {
            var rotation = Quaternion.Euler(0f, box.yaw, 0f);
            Vector3 at = origin + box.center;
            var go = box.cylinder
                ? ArenaKit.Cylinder(parent, box.name, at, box.size.x, box.size.y, box.color, box.collider, box.art)
                : ArenaKit.Box(parent, box.name, at, box.size, box.color, rotation, box.collider, box.art);
            if (box.cylinder) go.transform.rotation = rotation;
            var renderer = go.GetComponent<Renderer>();
            bool dressed = renderer && !renderer.enabled;
            if (box.hidden && renderer) renderer.enabled = false;
            if (dressed && box.look != Vector3.zero) FitArt(go, box.look);
            if (!dressed && box.fallback != null) Make(box.fallback, parent, origin);
            if (box.kind == CityBoxKind.Ground && renderer) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A dressed thin collider (a post) whose model is wider: the model's box is set to <paramref name="look"/>, centred on the post (as TrafficCity does).</summary>
        static void FitArt(GameObject post, Vector3 look)
        {
            Transform model = null;
            foreach (Transform child in post.transform) model = child;
            if (!model) return;
            Vector3 size = post.transform.localScale;
            var ratio = new Vector3(look.x / size.x, look.y / size.y, look.z / size.z);
            model.localScale = Vector3.Scale(model.localScale, ratio);
            model.localPosition = Vector3.Scale(model.localPosition, ratio);
        }

        static void Surfaces(CityLayout layout, Transform parent, List<Object> owned)
        {
            var byColor = new Dictionary<Color32, (List<Vector3> vertices, List<int> triangles)>();
            var order = new List<Color32>();
            foreach (var surface in layout.surfaces)
            {
                if (surface.poly == null || surface.poly.Length < 3) continue;
                Color32 key = surface.color;
                if (!byColor.TryGetValue(key, out var mesh))
                {
                    byColor[key] = mesh = (new List<Vector3>(), new List<int>());
                    order.Add(key);
                }
                int first = mesh.vertices.Count;
                foreach (var p in surface.poly) mesh.vertices.Add(new Vector3(p.x, surface.y, p.y));
                // convex and counter-clockwise from above (x, z): fanned clockwise as Unity sees it from +y
                for (int k = 1; k < surface.poly.Length - 1; k++)
                {
                    mesh.triangles.Add(first);
                    mesh.triangles.Add(first + k + 1);
                    mesh.triangles.Add(first + k);
                }
            }
            foreach (var key in order)
            {
                var (vertices, triangles) = byColor[key];
                var mesh = new Mesh { name = "CityGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                var normals = new Vector3[vertices.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.normals = normals;
                // metres as UVs, for textured surfaces
                var uvs = new Vector2[vertices.Count];
                for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2(vertices[i].x, vertices[i].z) * 0.25f;
                mesh.uv = uvs;
                mesh.RecalculateBounds();
                owned.Add(mesh);
                var go = new GameObject("CityGround");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ArenaKit.Lit(key);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static void ParkedCars(CityLayout layout, Transform parent, CarModelLibrary library, List<Object> owned)
        {
            var random = new System.Random(layout.seed * 7919 + 11);
            Vector3 origin = parent.position;
            foreach (var pose in layout.parkedCars)
            {
                int model = library.Selectable(random.Next(library.Count));
                var paint = TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)];
                var root = new GameObject("ParkedCar").transform;
                root.SetParent(parent, false);
                root.SetPositionAndRotation(origin + pose.position, pose.Rotation);
                var bounds = TrafficCar.Dress(root, library, model, paint, out _, out var material);
                if (material) owned.Add(material);
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
        }
    }
}
