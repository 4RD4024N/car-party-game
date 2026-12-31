using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>A car drawn again as a shell of light (CarParty/Fx Ghost); its own materials are untouched. Draw it every frame it should show.</summary>
    public sealed class CarShell
    {
        static readonly int FadeId = Shader.PropertyToID("_Fade"), DissolveId = Shader.PropertyToID("_Dissolve"), SpanId = Shader.PropertyToID("_Span"),
            ColorId = Shader.PropertyToID("_Color"), ScanId = Shader.PropertyToID("_Scan");
        static Material body, overlay;
        static MaterialPropertyBlock block;

        readonly List<(MeshFilter filter, Renderer renderer)> parts = new();

        /// <summary>In place of the car (which the caller hides): see-through, hiding its own insides. Null without the shader.</summary>
        public static Material Body => body ? body : body = Make("FxGhostBody", overlay: false);
        /// <summary>Laid over the car as it is: only adds light. Null without the shader.</summary>
        public static Material Overlay => overlay ? overlay : overlay = Make("FxGhostOverlay", overlay: true);

        static Material Make(string name, bool overlay)
        {
            var shader = Shader.Find("CarParty/Fx Ghost");
            if (!shader || !shader.isSupported) return null;
            var material = new Material(shader) { name = name };
            if (overlay)
            {
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Offset", -1f);
                material.SetFloat("_Fill", 0.3f);
            }
            return material;
        }

        /// <summary>The car's solid meshes as they are now (glass, glows and other see-through parts are left out).</summary>
        public CarShell(GameObject car)
        {
            foreach (var filter in car.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh && Solid(renderer)) parts.Add((filter, renderer));
            }
        }

        /// <summary>Drawn as a body with a surface of its own. What is laid over the picture (the neon's pool of light is a box round the
        /// car) is drawn after the last solid thing, though still before the see-through ones.</summary>
        public static bool Solid(MeshRenderer renderer)
        {
            if (!renderer || !renderer.enabled || renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
            var own = renderer.sharedMaterial;
            return own && own.renderQueue <= (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
        }

        /// <summary>The box round all that is solid on the car (bumpers, wing, wheels, hat), in the car's own space; leaving out parts whose name starts with except.</summary>
        public static bool TryBounds(Transform car, string except, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var filter in car.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || !Solid(filter.GetComponent<MeshRenderer>())) continue;
                bool left = false;
                for (var t = filter.transform; t && t != car && !left; t = t.parent) left = t.name.StartsWith(except, System.StringComparison.Ordinal);
                if (left) continue;
                var b = filter.sharedMesh.bounds;
                var toCar = car.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    var corner = toCar.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                    if (!any) bounds = new Bounds(corner, Vector3.zero); else bounds.Encapsulate(corner);
                    any = true;
                }
            }
            return any;
        }

        /// <summary>Draws the shell this frame. fade: 0 nothing .. 1 full; dissolve: 0 whole .. 1 burnt away from the ground up;
        /// scan: 0 .. 1 a line of light sweeping from the wheels to the roof in place of the whole shell (under 0: none).</summary>
        public void Draw(Material material, Color colour, float fade, float dissolve = 0f, float scan = -1f)
        {
            if (!material || fade <= 0.001f) return;
            float low = float.MaxValue, high = float.MinValue;
            foreach (var (filter, renderer) in parts)
            {
                if (!filter || !renderer) continue;
                var bounds = renderer.bounds;
                low = Mathf.Min(low, bounds.min.y);
                high = Mathf.Max(high, bounds.max.y);
            }
            if (low > high) return;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(FadeId, fade);
            block.SetFloat(DissolveId, dissolve);
            block.SetFloat(ScanId, scan);
            block.SetVector(SpanId, new Vector4(low, high, 0f, 0f));
            block.SetColor(ColorId, colour);
            foreach (var (filter, renderer) in parts)
            {
                if (!filter || !renderer || !renderer.enabled || !filter.gameObject.activeInHierarchy) continue;
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var matrix = filter.transform.localToWorldMatrix;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    Graphics.DrawMesh(mesh, matrix, material, filter.gameObject.layer, null, sub, block, false, false);
            }
        }
    }
}
