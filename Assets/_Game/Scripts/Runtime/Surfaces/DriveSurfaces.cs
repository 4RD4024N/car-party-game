using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Surfaces
{
    /// <summary>Resolves the <see cref="DriveSurface"/> under a tyre; a colour guess changes looks and sound only, never handling. Cached per collider until a scene loads.</summary>
    public static class DriveSurfaces
    {
        enum Kind : byte { Fixed, Provider, Triangles, Texture }

        struct Entry
        {
            public Kind kind;
            public DriveSurface surface;
            public bool guessed;
            public IDriveSurfaceProvider provider;
            public MapGrounds.Entry triangles;
            public Texture2D texture;
            public Color tint;
        }

        static readonly Dictionary<Collider, Entry> known = new();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"),
            BaseMapId = Shader.PropertyToID("_BaseMap"), MainTexId = Shader.PropertyToID("_MainTex");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            known.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => known.Clear();

        public static void Forget() => known.Clear();

        public static DriveSurfaceRegistry Registry => DriveSurfaceRegistry.Instance;

        public static DriveSurface Default
        {
            get
            {
                var registry = Registry;
                if (registry.fallback) return registry.fallback;
                return registry.fallback = DriveSurfaceRegistry.CreateDefault(true).fallback;
            }
        }

        public static DriveSurface At(Vector3 point, int mask = ~0)
        {
            if (!Physics.Raycast(point + Vector3.up * 0.6f, Vector3.down, out var hit, 1.6f, mask, QueryTriggerInteraction.Ignore))
                return Default;
            return Of(hit);
        }

        public static DriveSurface Of(in RaycastHit hit)
        {
            Resolve(hit, out var looks, out _);
            return looks;
        }

        /// <summary><paramref name="handling"/> is asphalt where the ground is only guessed.</summary>
        public static void Resolve(in RaycastHit hit, out DriveSurface looks, out DriveSurface handling)
        {
            var collider = hit.collider;
            if (!collider)
            {
                looks = handling = Default;
                return;
            }
            if (!known.TryGetValue(collider, out var entry))
            {
                if (known.Count > 4096) known.Clear();
                entry = Learn(collider);
                known[collider] = entry;
            }

            switch (entry.kind)
            {
                case Kind.Provider:
                {
                    var alive = entry.provider as Object;
                    var here = alive ? entry.provider.SurfaceAt(hit.point) : null;
                    if (here)
                    {
                        looks = handling = here;
                        return;
                    }
                    break;
                }
                case Kind.Triangles:
                {
                    var here = entry.triangles.At(hit.triangleIndex);
                    looks = here ? here : Default;
                    handling = entry.triangles.handling ? looks : Default;
                    return;
                }
                case Kind.Texture:
                {
                    var c = entry.texture.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y) * entry.tint;
                    looks = Guess(c) ?? Default;
                    handling = Default;
                    return;
                }
            }
            looks = entry.surface ? entry.surface : Default;
            handling = entry.guessed ? Default : looks;
        }

        static Entry Learn(Collider collider)
        {
            var registry = Registry;
            var tag = collider.GetComponentInParent<DriveSurfaceTag>();
            if (tag && tag.Surface) return new Entry { kind = Kind.Fixed, surface = tag.Surface };

            var renderer = collider.GetComponent<Renderer>();
            if (!renderer) renderer = collider.GetComponentInParent<Renderer>();
            var material = renderer ? renderer.sharedMaterial : null;

            var named = ByName(registry, collider, material);
            var provider = collider.GetComponent<IDriveSurfaceProvider>();
            if (provider != null) return new Entry { kind = Kind.Provider, provider = provider, surface = named };
            // before the names: a material's name speaks for the whole mesh ("turf" made the golf course's paths grass)
            var grounds = collider is MeshCollider { convex: false } floor && MapGrounds.Instance ? MapGrounds.Instance.Find(floor.sharedMesh) : null;
            if (grounds != null) return new Entry { kind = Kind.Triangles, triangles = grounds };
            if (named) return new Entry { kind = Kind.Fixed, surface = named };
            if (!material) return new Entry { kind = Kind.Fixed, surface = registry.fallback };

            var tint = Tint(material);
            // readable mesh and texture: sample the colour at the hit
            var texture = (material.HasProperty(BaseMapId) ? material.GetTexture(BaseMapId)
                : material.HasProperty(MainTexId) ? material.GetTexture(MainTexId) : null) as Texture2D;
            if (texture && texture.isReadable && collider is MeshCollider meshCollider && meshCollider.sharedMesh
                && meshCollider.sharedMesh.isReadable)
                return new Entry { kind = Kind.Texture, texture = texture, tint = tint };

            var guess = Guess(tint);
            return guess ? new Entry { kind = Kind.Fixed, surface = guess, guessed = true }
                : new Entry { kind = Kind.Fixed, surface = registry.fallback };
        }

        static DriveSurface ByName(DriveSurfaceRegistry registry, Collider collider, Material material)
        {
            string own = collider.name.ToLowerInvariant();
            var parent = collider.transform.parent;
            string up = parent ? parent.name.ToLowerInvariant() : null;
            string mat = material ? material.name.ToLowerInvariant() : null;
            return Match(registry, own) ?? Match(registry, up) ?? Match(registry, mat);
        }

        public static DriveSurface Match(DriveSurfaceRegistry registry, string name)
        {
            if (string.IsNullOrEmpty(name) || !registry) return null;
            foreach (var surface in registry.surfaces)
            {
                if (!surface || surface.keywords == null) continue;
                foreach (var word in surface.keywords)
                    if (!string.IsNullOrEmpty(word) && name.Contains(word)) return surface;
            }
            return null;
        }

        static Color Tint(Material material) =>
            material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId)
            : material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.white;

        /// <summary>Green is grass, brown is earth; grey or dark gives null.</summary>
        public static DriveSurface Guess(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.2f || v < 0.15f) return null;
            var registry = Registry;
            if (h > 0.17f && h < 0.45f) return registry.greenGuess;
            if (h > 0.03f && h <= 0.17f && v > 0.3f) return registry.brownGuess;
            return null;
        }
    }
}
