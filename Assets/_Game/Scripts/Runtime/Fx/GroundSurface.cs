using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>What a tyre is on, as far as its effects go: smoke off a road, earth and grass off a field, dust off sand.</summary>
    public enum Ground { Road, Grass, Dirt }

    /// <summary>
    /// A guess at the ground under a point, for the tyres' effects only: from what is drawn there - the material's
    /// name (a surface's: "Surface_Grass"...) and its colour, or its texture's colour at the spot where the mesh can
    /// tell. Remembered per collider (a collider is one kind of ground but for textured meshes).
    /// </summary>
    public static class GroundSurface
    {
        static readonly Dictionary<Collider, (Ground ground, bool perPoint)> known = new();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"),
            BaseMapId = Shader.PropertyToID("_BaseMap"), MainTexId = Shader.PropertyToID("_MainTex");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => known.Clear();

        public static Ground At(Vector3 point, int mask = ~0)
        {
            if (!Physics.Raycast(point + Vector3.up * 0.6f, Vector3.down, out var hit, 1.6f, mask, QueryTriggerInteraction.Ignore))
                return Ground.Road;
            return Of(hit);
        }

        public static Ground Of(RaycastHit hit)
        {
            var collider = hit.collider;
            if (!collider) return Ground.Road;
            if (known.TryGetValue(collider, out var entry) && !entry.perPoint) return entry.ground;
            if (known.Count > 2048) known.Clear();

            var renderer = collider.GetComponent<Renderer>();
            if (!renderer) renderer = collider.GetComponentInParent<Renderer>();
            var material = renderer ? renderer.sharedMaterial : null;
            if (!material)
            {
                known[collider] = (Ground.Road, false);
                return Ground.Road;
            }
            string name = material.name.ToLowerInvariant();
            if (name.Contains("grass") || name.Contains("lawn") || name.Contains("field")) return Remember(collider, Ground.Grass);
            if (name.Contains("dirt") || name.Contains("sand") || name.Contains("mud") || name.Contains("gravel") || name.Contains("soil")
                || name.Contains("earth") || name.Contains("dust"))
                return Remember(collider, Ground.Dirt);

            // A textured mesh that can say where on its texture the hit is: that colour, for this spot only.
            var texture = (material.HasProperty(BaseMapId) ? material.GetTexture(BaseMapId)
                : material.HasProperty(MainTexId) ? material.GetTexture(MainTexId) : null) as Texture2D;
            if (texture && texture.isReadable && collider is MeshCollider meshCollider && meshCollider.sharedMesh
                && meshCollider.sharedMesh.isReadable)
            {
                known[collider] = (Ground.Road, true);
                var c = texture.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y);
                return Classify(c * Tint(material));
            }
            return Remember(collider, Classify(Tint(material)));
        }

        /// <summary>The look of dust thrown up from a ground (alpha: how thick).</summary>
        public static Color DustColor(Ground ground) => ground switch
        {
            Ground.Grass => new Color(0.62f, 0.58f, 0.44f, 0.4f),
            Ground.Dirt => new Color(0.74f, 0.62f, 0.46f, 0.6f),
            _ => new Color(0.9f, 0.9f, 0.9f, 0.5f),
        };

        /// <summary>The colour of the bits a tyre kicks up (clods of earth, torn grass).</summary>
        public static Color BitsColor(Ground ground) => ground == Ground.Grass
            ? (Random.value < 0.6f ? new Color(0.3f, 0.55f, 0.18f) : new Color(0.38f, 0.28f, 0.17f))
            : new Color(0.45f, 0.34f, 0.22f);

        static Ground Remember(Collider collider, Ground ground)
        {
            known[collider] = (ground, false);
            return ground;
        }

        static Color Tint(Material material) =>
            material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId)
            : material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.white;

        static Ground Classify(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.2f || v < 0.15f) return Ground.Road;
            if (h > 0.17f && h < 0.45f) return Ground.Grass;
            if (h > 0.03f && h <= 0.17f && v > 0.3f) return Ground.Dirt;
            return Ground.Road;
        }
    }
}
