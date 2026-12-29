using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cars
{
    /// <summary>One car model as a street car (parked ones and traffic, TrafficCar.Dress), made by PrototypeBuilder.CarLods.cs: a player's car
    /// is some fifty parts that dent and come off, these never do. Near: the body in one mesh and four wheels, thinned by distance;
    /// further off one light mesh in two draws; its shadow is one plain shape. Players' cars keep their own meshes. A file to a model: a map
    /// reads the ones it parks, and they go with it.</summary>
    [PreferBinarySerialization]
    public sealed class CarLodTable : ScriptableObject
    {
        /// <summary>The folder under Resources; a file has its model's name.</summary>
        public const string ResourceFolder = "CarLods";

        [Serializable]
        public sealed class Part
        {
            public Mesh mesh;
            public Material[] materials = Array.Empty<Material>();
            [Tooltip("Which of the materials takes the car's colour; -1: none.")]
            public int paint = -1;
            // in the car's own space
            public Vector3 position;
            public Quaternion rotation = Quaternion.identity;
        }

        [Serializable]
        public sealed class Street
        {
            public Part body = new();
            [Tooltip("Front-left, front-right, back-left, back-right.")]
            public Part[] wheels = Array.Empty<Part>();
            public Part far = new();
            [Tooltip("A player's car from far (CarFar): finer than far; paint, everything else, and its wheels last.")]
            public Mesh player;
            public Mesh shadow;
            public Material paintSource;
            [Tooltip("Of all its parts together, car space.")]
            public Bounds bounds;
        }

        public string stamp;
        public Street street = new();

        // by model name; null: asked for, there is none
        static readonly Dictionary<string, CarLodTable> Read = new();

        /// <summary>Lets go of the models read so far: a street still standing keeps its own, the rest is freed with the old map.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Release()
        {
            Read.Clear();
            Reading.Clear();
        }

        /// <summary>The model's street car, or null (a skinned model, or a table not made yet).</summary>
        public static Street Of(GameObject model)
        {
            if (!model) return null;
            if (!Read.TryGetValue(model.name, out var table) || !table && !Application.isPlaying)
                Read[model.name] = table = Resources.Load<CarLodTable>(ResourceFolder + "/" + model.name);
            return table && table.street.body.mesh ? table.street : null;
        }

        static readonly Dictionary<string, ResourceRequest> Reading = new();

        /// <summary>Has the model's table read off the main thread; true once Of has it without waiting.</summary>
        public static bool Ready(GameObject model)
        {
            if (!model || Read.ContainsKey(model.name)) return true;
            if (!Reading.TryGetValue(model.name, out var request))
                Reading[model.name] = request = Resources.LoadAsync<CarLodTable>(ResourceFolder + "/" + model.name);
            if (!request.isDone) return false;
            Reading.Remove(model.name);
            Read[model.name] = request.asset as CarLodTable;
            return true;
        }

        // m: the light mesh takes over from here (at High detail; lower settings bring it nearer)
        const float NearTo = 50f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Puts the street car under parent in this colour. drawnTo: not drawn past about this many metres (0: always).
        /// Returns its wheels (FL, FR, BL, BR); the caller destroys the material.</summary>
        public static Transform[] Spawn(Street street, Transform parent, Color color, out Material paint, float drawnTo = 0f)
        {
            paint = new Material(street.paintSource) { name = "StreetCar (instance)" };
            paint.SetColor(BaseColorId, color);
            var near = new Renderer[street.wheels.Length + 2];
            near[0] = Show(street.body, "Body", parent, paint);
            var wheels = new Transform[street.wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                near[i + 1] = Show(street.wheels[i], "Wheel" + i, parent, paint);
                wheels[i] = near[i + 1].transform;
            }
            var far = Show(street.far, "Far", parent, paint);
            var shade = new GameObject("Shadow");
            shade.transform.SetParent(parent, false);
            shade.AddComponent<MeshFilter>().sharedMesh = street.shadow;
            var shadow = shade.AddComponent<MeshRenderer>();
            shadow.sharedMaterial = street.far.materials[^1];
            shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            near[^1] = shadow;

            var group = parent.gameObject.AddComponent<LODGroup>();
            float size = Mathf.Max(street.bounds.size.x, street.bounds.size.y, street.bounds.size.z);
            group.SetLODs(new[]
            {
                new LOD(Share(size, NearTo), near),
                new LOD(drawnTo > 0f ? Share(size, drawnTo) : 0f, new Renderer[] { far, shadow }),
            });
            group.localReferencePoint = street.bounds.center;
            group.size = size;
            return wheels;
        }

        // a LODGroup's screen share at a distance, 60 degree view, High detail
        static float Share(float size, float distance) => Mathf.Clamp(size * 2f / (1.155f * distance), 0.001f, 0.95f);

        static MeshRenderer Show(Part part, string name, Transform parent, Material paint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(part.position, part.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = part.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var materials = part.materials;
            if (part.paint >= 0)
            {
                materials = (Material[])materials.Clone();
                materials[part.paint] = paint;
            }
            renderer.sharedMaterials = materials;
            return renderer;
        }
    }
}
