using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Import of ArtSource/StuntKit's models and the paints they wear, gathered into Resources/StuntHazardKit.asset. Materials that exist are kept as they are.</summary>
    public class StuntKitBuilder : AssetPostprocessor
    {
        const string Folder = "Assets/_Game/Art/StuntKit", Model = Folder + "/StuntKit.fbx", Kit = "Assets/_Game/Resources/StuntHazardKit.asset";

        void OnPreprocessModel()
        {
            if (assetPath != Model || assetImporter is not ModelImporter importer) return;
            importer.importAnimation = importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importNormals = ModelImporterNormals.Import;
        }

        [MenuItem("CarParty/Stunt/Build obstacle kit")]
        public static void Build()
        {
            var paints = new Dictionary<string, Material>();
            Material Paint(string name)
            {
                if (paints.TryGetValue(name, out var known)) return known;
                string path = $"{Folder}/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = Make(name);
                    AssetDatabase.CreateAsset(material, path);
                }
                return paints[name] = material;
            }
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var filters = root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
            Material[] Of(MeshFilter f) => f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => Paint(m.name)).ToArray();
            var parts = new List<StuntHazardKit.Part>();
            foreach (var pair in filters.OrderBy(p => p.Key))
            {
                if (pair.Key.EndsWith("_LOD1")) continue;
                filters.TryGetValue(pair.Key + "_LOD1", out var far);
                parts.Add(new StuntHazardKit.Part
                {
                    name = pair.Key, near = pair.Value.sharedMesh, nearPaints = Of(pair.Value),
                    far = far ? far.sharedMesh : null, farPaints = far ? Of(far) : null,
                });
            }
            var kit = AssetDatabase.LoadAssetAtPath<StuntHazardKit>(Kit);
            if (!kit) AssetDatabase.CreateAsset(kit = ScriptableObject.CreateInstance<StuntHazardKit>(), Kit);
            kit.parts = parts.ToArray();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssetIfDirty(kit);
        }

        static Material Make(string name)
        {
            Material Painted(Color color, float smooth, MapPaint.Kind kind, float strength, float metallic = 0f)
            {
                var m = MapPaint.Create(color, smooth, kind);
                m.SetFloat("_DetailStrength", strength);
                m.SetFloat("_Metallic", metallic);
                return m;
            }
            Material Lit(Color color, float smooth, float metallic, Color glow)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metallic);
                if (glow.maxColorComponent <= 0f) return m;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return m;
            }
            switch (name)
            {
                // padded, a little shiny
                case "Kit_Pink": return Painted(new Color(0.96f, 0.07f, 0.44f), 0.48f, MapPaint.Kind.Fabric, 0.35f);
                case "Kit_White": return Painted(new Color(0.93f, 0.93f, 0.91f), 0.45f, MapPaint.Kind.Fabric, 0.35f);
                case "Kit_Navy": return Painted(new Color(0.09f, 0.14f, 0.27f), 0.42f, MapPaint.Kind.Metal, 0.6f);
                case "Kit_Steel": return Painted(new Color(0.42f, 0.45f, 0.5f), 0.45f, MapPaint.Kind.Metal, 0.7f, 0.25f);
                case "Kit_Dark": return Painted(new Color(0.1f, 0.105f, 0.12f), 0.3f, MapPaint.Kind.Metal, 0.4f);
                case "Kit_Chrome": return Lit(new Color(0.78f, 0.8f, 0.84f), 0.72f, 0.85f, Color.black);
                case "Kit_Amber": return Lit(new Color(1f, 0.55f, 0.08f), 0.5f, 0f, new Color(1f, 0.42f, 0.04f) * 2.2f);
                case "Kit_Lamp": return Lit(new Color(1f, 0.1f, 0.05f), 0.4f, 0f, new Color(1f, 0.06f, 0.03f) * 4f);
                case "Kit_Go": return Lit(new Color(0.1f, 1f, 0.3f), 0.4f, 0f, new Color(0.04f, 1f, 0.2f) * 3f);
                case "Kit_Foam": return Lit(new Color(0.88f, 0.98f, 1f), 0.4f, 0f, new Color(0.16f, 0.24f, 0.26f));
                case "Kit_Warning":
                    var stripe = Painted(Color.white, 0.4f, MapPaint.Kind.Paint, 0.35f);
                    stripe.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/WarningStripe.png"));
                    return stripe;
                case "Kit_Water":
                    var water = Lit(new Color(0.3f, 0.82f, 0.9f, 0.72f), 0.8f, 0f, new Color(0.02f, 0.16f, 0.19f));
                    water.SetFloat("_Surface", 1f);
                    water.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    water.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    water.SetFloat("_ZWrite", 0f);
                    water.SetOverrideTag("RenderType", "Transparent");
                    water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    water.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    return water;
                default: return Painted(Color.magenta, 0.3f, MapPaint.Kind.Paint, 0.4f);
            }
        }
    }
}
