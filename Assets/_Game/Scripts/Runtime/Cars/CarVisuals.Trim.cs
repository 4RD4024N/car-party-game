using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // non-paint, non-lamp materials as per-car copies: CarDirt feeds them, CarDamage cracks the glass
    public partial class CarVisuals
    {
        public const string GlassShaderName = "CarParty/Car Glass", PaneShaderName = "CarParty/Car Pane";
        const string TyreShaderName = "CarParty/Car Tyre", WheelShaderName = "CarParty/Car Wheel", TrimShaderName = "CarParty/Car Trim",
            LitShaderName = "Universal Render Pipeline/Lit";
        // rims and steel wheels read as paint, not chrome
        const float WheelMetallic = 0.2f;

        static Shader glassShader, paneShader, tyreShader, wheelShader, trimShader;

        // plain body material: no lamp (they glow and are CarLights' business), and nothing with maps the trim shader would drop
        static bool IsPlainTrim(Material m, string name) =>
            (IsLens(name) || !name.Contains("Lens") && !name.Contains("Lamp")) && !m.IsKeywordEnabled("_EMISSION") && !m.IsKeywordEnabled("_NORMALMAP")
            && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP");
        static readonly int ChromeId = Shader.PropertyToID("_Chrome"), KindId = Shader.PropertyToID("_Kind"), SurfaceMapId = Shader.PropertyToID("_SurfaceMap");
        static readonly int AxleId = Shader.PropertyToID("_Axle"), HubId = Shader.PropertyToID("_Hub"), DiscId = Shader.PropertyToID("_Disc");

        /// <summary>A per-car wheel material (tyre, rim or disc; a painted rim's copy too) that CarDirt may write to.</summary>
        public static bool IsWheelPart(Material m) => m && m.shader && (m.shader == tyreShader || m.shader == wheelShader);

        static bool IsWheelMetal(string name) => name.StartsWith("Rim") || name.StartsWith("Steel") || name.Contains("Disc");

        // glass and trim copies by the model's material: one per car, shared by its renderers
        readonly Dictionary<Material, Material> glassCopies = new();

        /// <summary>Glass (and whatever else takes the body's grime) besides the paint. CarDamage adds its cracked panes.</summary>
        public readonly List<Material> GrimedMaterials = new();

        // tyre, rim and disc copies, one per wheel renderer and slot
        readonly List<Material> wheelCopies = new();

        /// <summary>Bumps with every new body, so what follows its materials binds again.</summary>
        public int BodyVersion { get; private set; }

        void ClearTrim()
        {
            foreach (var copy in glassCopies.Values)
                if (copy) DestroySafe(copy);
            foreach (var copy in wheelCopies)
                if (copy) DestroySafe(copy);
            if (plateMaterial) DestroySafe(plateMaterial);
            glassCopies.Clear();
            GrimedMaterials.Clear();
            wheelCopies.Clear();
        }

        void DressTrim(CarModelLibrary.Entry entry)
        {
            if (!Dressed || !entry.ownMaterials || !body) return;
            if (!glassShader) glassShader = Shader.Find(GlassShaderName);
            if (!paneShader) paneShader = Shader.Find(PaneShaderName);
            if (!tyreShader) tyreShader = Shader.Find(TyreShaderName);
            if (!wheelShader) wheelShader = Shader.Find(WheelShaderName);
            if (!trimShader) trimShader = Shader.Find(TrimShaderName);
            string paintName = PaintName(entry);
            var lampRig = body.Find(LampRigName);
            var wheels = new List<Transform>();
            foreach (string node in entry.wheelNodes) wheels.Add(FindDeep(body, node));

            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (lampRig && r.transform.IsChildOf(lampRig)) continue;
                int wheel = wheels.FindIndex(w => w && (r.transform == w || r.transform.IsChildOf(w)));
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (!m || !m.shader || m.shader.name != LitShaderName) continue;
                    string n = NameOf(m);
                    if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)
                    {
                        if (wheel >= 0 || !paneShader || !n.StartsWith("Glass")) continue;
                        if (!glassCopies.TryGetValue(m, out var pane))
                        {
                            pane = TrimCopy(m, paneShader);
                            bool window = n == "Glass";
                            pane.SetFloat(MirrorId, window ? WindowMirror : LampMirror);
                            pane.SetColor(BaseColorId, PaneTint(m.GetColor(BaseColorId), window));
                            glassCopies[m] = pane;
                            GrimedMaterials.Add(pane);
                        }
                        materials[i] = pane;
                        changed = true;
                        continue;
                    }
                    if (wheel >= 0 && tyreShader && IsTyre(n) && r is MeshRenderer)
                    {
                        var tyre = TrimCopy(m, tyreShader);
                        tyre.SetFloat(SmoothnessId, 0.22f);
                        WearModelTyre(tyre, r, i, entry.model.name, transform.right);
                        wheelCopies.Add(tyre);
                        materials[i] = tyre;
                        changed = true;
                    }
                    // the caliper stands still and stays as it is
                    else if (wheel >= 0 && wheelShader && IsWheelMetal(n) && r is MeshRenderer && !r.name.StartsWith("caliper"))
                    {
                        var metal = TrimCopy(m, wheelShader);
                        if (m.HasProperty(MetallicId)) metal.SetFloat(MetallicId, Mathf.Min(m.GetFloat(MetallicId), WheelMetallic));
                        if (m.HasProperty(SmoothnessId)) metal.SetFloat(SmoothnessId, m.GetFloat(SmoothnessId));
                        metal.SetFloat(DiscId, n.Contains("Disc") ? 1f : 0f);
                        ShapeTyre(metal, r, i);
                        wheelCopies.Add(metal);
                        materials[i] = metal;
                        changed = true;
                    }
                    else if (wheel < 0 && glassShader && n.StartsWith("Glass") && !n.Contains("Lamp"))
                    {
                        if (!glassCopies.TryGetValue(m, out var glass))
                        {
                            glass = TrimCopy(m, glassShader);
                            glass.SetFloat(SmoothnessId, 0.82f);
                            glassCopies[m] = glass;
                            GrimedMaterials.Add(glass);
                        }
                        materials[i] = glass;
                        changed = true;
                    }
                    else if (wheel < 0 && trimShader && !n.StartsWith(paintName) && !n.StartsWith("Glass") && IsPlainTrim(m, n))
                    {
                        if (!glassCopies.TryGetValue(m, out var trim))
                        {
                            trim = TrimCopy(m, trimShader);
                            if (m.HasProperty(MetallicId)) trim.SetFloat(MetallicId, m.GetFloat(MetallicId));
                            if (m.HasProperty(SmoothnessId)) trim.SetFloat(SmoothnessId, m.GetFloat(SmoothnessId));
                            SetSurface(trim, n);
                            glassCopies[m] = trim;
                            GrimedMaterials.Add(trim);
                        }
                        materials[i] = trim;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = materials;
            }
        }

        /// <summary>What a Car Trim material is made of, by the model's material name: polished metal, grained plastic, gloss black or rubber.
        /// A car with one atlas says it in the texture's alpha (ArtSource/RealCars/caratlas.py, CHROME and KIND: keep the names alike).</summary>
        public static void SetSurface(Material trim, string name)
        {
            bool atlas = name.StartsWith("Trim_Atlas");
            // the older cars' plain materials joined on import (CarTrimPalette): each corner's column of the texture says it all
            bool palette = name.StartsWith("Trim_Palette");
            trim.SetFloat(SurfaceMapId, palette ? 2f : atlas ? 1f : 0f);
            var (chrome, kind) = atlas || palette ? (0f, 0f) : SurfaceOf(name);
            trim.SetFloat(ChromeId, chrome);
            trim.SetFloat(KindId, kind);
        }

        public static (float chrome, float kind) SurfaceOf(string name) => (
            name.StartsWith("ChromeDark") ? 0.6f : name.StartsWith("Chrome") ? 1f : name.StartsWith("Exhaust") ? 0.4f : 0f,
            name.StartsWith("Trim") || name.StartsWith("Cladding") || name.StartsWith("Dash") || name.StartsWith("Bumper") && !name.StartsWith("BumperSteel") ? 1f
                : name.StartsWith("Gloss") || name.StartsWith("Blade") ? 2f
                : name.StartsWith("LensRed") || name.StartsWith("LensAmber") || name.StartsWith("TailLens") || name.StartsWith("TurnLens") ? 4f
                : IsLens(name) ? 2f
                : name.StartsWith("Rubber") || name.StartsWith("Hose") || name.StartsWith("BedMat") ? 3f : 0f);

        static readonly int MirrorId = Shader.PropertyToID("_Mirror");
        // how much of the surroundings a pane shows head on
        const float WindowMirror = 0.08f, LampMirror = 0.04f;

        // darker than modelled, or the pane lies over what is behind it like milk; the driver still shows, the plain cabin round them less
        static Color PaneTint(Color own, bool window) => new(own.r * 0.5f, own.g * 0.5f, own.b * 0.5f, window ? Mathf.Max(own.a, 0.7f) : own.a);

        // the lamps' coloured and clear lenses; LensWhite also marks dials inside, so it stays plain
        static bool IsLens(string name) =>
            name.StartsWith("Lens") && !name.StartsWith("LensWhite") || name.StartsWith("LampLens") || name.StartsWith("TailLens") || name.StartsWith("TurnLens");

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

        // a tyre's (rim's, disc's) box in its own space is a flat disc: the thin axis is the axle, the wide ones its diameter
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
