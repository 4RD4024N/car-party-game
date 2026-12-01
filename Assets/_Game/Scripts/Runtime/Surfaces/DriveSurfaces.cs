using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Surfaces
{
    /// <summary>
    /// Which ground (<see cref="DriveSurface"/>) a tyre is on, from what it touches. In order:
    /// <list type="number">
    /// <item>a <see cref="DriveSurfaceTag"/> on the collider or a parent;</item>
    /// <item>an <see cref="IDriveSurfaceProvider"/> next to it (ground that changes from spot to spot);</item>
    /// <item>the registry's keywords in the collider's object name, its parent's, or its material's
    /// ("ROAD_LobbyRunoff__Gravel", "LobbyGround_Grass", "TrackCurb");</item>
    /// <item>a guess from what is drawn there (the texture's colour at the spot, or the material's tint): green is
    /// grass, brown is earth;</item>
    /// <item>else asphalt.</item>
    /// </list>
    /// A guess only changes how the ground looks and sounds, never the handling (<see cref="Resolve"/>): a green party
    /// arena floor stays a fair floor. Remembered per collider; forgotten when a scene loads.
    /// </summary>
    public static class DriveSurfaces
    {
        enum Kind : byte { Fixed, Provider, Texture }

        struct Entry
        {
            public Kind kind;
            public DriveSurface surface;   // Fixed: the ground; Provider: where it has no answer
            public bool guessed;           // surface came from a colour guess (looks only)
            public IDriveSurfaceProvider provider;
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

        /// <summary>Forget what every collider was (a tag changed, a map rebuilt in place).</summary>
        public static void Forget() => known.Clear();

        public static DriveSurfaceRegistry Registry => DriveSurfaceRegistry.Instance;

        /// <summary>Plain asphalt: the ground nothing else matched. Never null.</summary>
        public static DriveSurface Default
        {
            get
            {
                var registry = Registry;
                if (registry.fallback) return registry.fallback;
                return registry.fallback = DriveSurfaceRegistry.CreateDefault(true).fallback;
            }
        }

        /// <summary>The ground straight below <paramref name="point"/> (looks), or asphalt over nothing.</summary>
        public static DriveSurface At(Vector3 point, int mask = ~0)
        {
            if (!Physics.Raycast(point + Vector3.up * 0.6f, Vector3.down, out var hit, 1.6f, mask, QueryTriggerInteraction.Ignore))
                return Default;
            return Of(hit);
        }

        /// <summary>The ground a hit is on, as it looks and sounds (a guess included).</summary>
        public static DriveSurface Of(in RaycastHit hit)
        {
            Resolve(hit, out var looks, out _);
            return looks;
        }

        /// <summary>
        /// The ground a hit is on: <paramref name="looks"/> for its effects and sounds, <paramref name="handling"/> for
        /// its grip and drag (asphalt where the ground is only guessed at).
        /// </summary>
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
            if (named) return new Entry { kind = Kind.Fixed, surface = named };
            if (!material) return new Entry { kind = Kind.Fixed, surface = registry.fallback };

            var tint = Tint(material);
            // A textured mesh that can say where on its texture the hit is: that colour, at each spot.
            var texture = (material.HasProperty(BaseMapId) ? material.GetTexture(BaseMapId)
                : material.HasProperty(MainTexId) ? material.GetTexture(MainTexId) : null) as Texture2D;
            if (texture && texture.isReadable && collider is MeshCollider meshCollider && meshCollider.sharedMesh
                && meshCollider.sharedMesh.isReadable)
                return new Entry { kind = Kind.Texture, texture = texture, tint = tint };

            var guess = Guess(tint);
            return guess ? new Entry { kind = Kind.Fixed, surface = guess, guessed = true }
                : new Entry { kind = Kind.Fixed, surface = registry.fallback };
        }

        /// <summary>The first registry ground whose keyword is in the collider's, its parent's or its material's name.</summary>
        static DriveSurface ByName(DriveSurfaceRegistry registry, Collider collider, Material material)
        {
            string own = collider.name.ToLowerInvariant();
            var parent = collider.transform.parent;
            string up = parent ? parent.name.ToLowerInvariant() : null;
            string mat = material ? material.name.ToLowerInvariant() : null;
            // The object's own name is the most specific: it wins over its parent's and its material's.
            return Match(registry, own) ?? Match(registry, up) ?? Match(registry, mat);
        }

        /// <summary>The first registry ground with a keyword in <paramref name="name"/> (lower case), or null.</summary>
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

        /// <summary>A ground guessed from a colour: green grass, brown earth; grey or dark: nothing to go by (null).</summary>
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
