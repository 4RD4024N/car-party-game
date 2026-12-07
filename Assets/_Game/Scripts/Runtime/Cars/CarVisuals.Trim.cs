using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // glass and tyres of a model with its own materials, on the car's own shaders (Car Glass, Car Tyre) so they dirty with the paint
    // per-car copies: CarDirt feeds them, CarDamage cracks the glass
    public partial class CarVisuals
    {
        public const string GlassShaderName = "CarParty/Car Glass";
        const string TyreShaderName = "CarParty/Car Tyre", LitShaderName = "Universal Render Pipeline/Lit";

        static Shader glassShader, tyreShader;
        static readonly int AxleId = Shader.PropertyToID("_Axle"), HubId = Shader.PropertyToID("_Hub");

        readonly Dictionary<Material, Material> glassCopies = new();

        /// <summary>Glass (and whatever else takes the body's grime) besides the paint. CarDamage adds its cracked panes.</summary>
        public readonly List<Material> GrimedMaterials = new();

        /// <summary>One tyre material per wheel renderer; wheel is its index in the model's wheel nodes.</summary>
        public readonly List<(int wheel, Material material)> TyreMaterials = new();

        /// <summary>Bumps with every new body, so what follows its materials binds again.</summary>
        public int BodyVersion { get; private set; }

        void ClearTrim()
        {
            foreach (var copy in glassCopies.Values)
                if (copy) Destroy(copy);
            foreach (var (_, tyre) in TyreMaterials)
                if (tyre) Destroy(tyre);
            glassCopies.Clear();
            GrimedMaterials.Clear();
            TyreMaterials.Clear();
        }

        void DressTrim(CarModelLibrary.Entry entry)
        {
            if (!Application.isPlaying || !entry.ownMaterials || !body) return;
            if (!glassShader) glassShader = Shader.Find(GlassShaderName);
            if (!tyreShader) tyreShader = Shader.Find(TyreShaderName);
            var wheels = new List<Transform>();
            foreach (string node in entry.wheelNodes) wheels.Add(FindDeep(body, node));

            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                int wheel = wheels.FindIndex(w => w && (r.transform == w || r.transform.IsChildOf(w)));
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (!m || !m.shader || m.shader.name != LitShaderName) continue;
                    // see-through panes stay on their own shader
                    if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) continue;
                    string n = NameOf(m);
                    if (wheel >= 0 && tyreShader && IsTyre(n) && r is MeshRenderer)
                    {
                        var tyre = TrimCopy(m, tyreShader);
                        tyre.SetFloat(SmoothnessId, 0.22f);
                        ShapeTyre(tyre, r, i);
                        TyreMaterials.Add((wheel, tyre));
                        materials[i] = tyre;
                        changed = true;
                    }
                    else if (wheel < 0 && glassShader && n.StartsWith("Glass") && !n.Contains("Lamp"))
                    {
                        if (!glassCopies.TryGetValue(m, out var glass))
                        {
                            glass = TrimCopy(m, glassShader);
                            glass.SetFloat(SmoothnessId, 0.88f);
                            glassCopies[m] = glass;
                            GrimedMaterials.Add(glass);
                        }
                        materials[i] = glass;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = materials;
            }
        }

        static Material TrimCopy(Material source, Shader shader)
        {
            var copy = new Material(shader) { name = NameOf(source) + " (car)" };
            if (source.HasProperty(BaseMapId))
            {
                copy.SetTexture(BaseMapId, source.GetTexture(BaseMapId));
                copy.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId));
                copy.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId));
            }
            if (source.HasProperty(BaseColorId)) copy.SetColor(BaseColorId, source.GetColor(BaseColorId));
            if (source.HasProperty(CullId)) copy.SetFloat(CullId, source.GetFloat(CullId));
            return copy;
        }

        // a tyre's box in its own space is a flat disc: the thin axis is the axle, the wide ones its diameter
        static void ShapeTyre(Material tyre, Renderer renderer, int slot)
        {
            if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return;
            var mesh = filter.sharedMesh;
            Bounds box = slot < mesh.subMeshCount ? mesh.GetSubMesh(slot).bounds : mesh.bounds;
            Vector3 size = box.size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            Vector3 axle = Vector3.zero;
            axle[thin] = 1f;
            float radius = Mathf.Max(size[(thin + 1) % 3], size[(thin + 2) % 3]) * 0.5f;
            if (radius <= 0f) return;
            tyre.SetVector(AxleId, axle);
            tyre.SetVector(HubId, new Vector4(box.center.x, box.center.y, box.center.z, radius));
        }
    }
}
