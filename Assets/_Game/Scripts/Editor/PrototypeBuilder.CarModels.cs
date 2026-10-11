using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Imports the Kenney Car Kit bodies (CC0, Assets/_Game/Art/CarKit) and fits each one onto the shared car
    /// physics: faces +Z, about as long as the collider, wheel bottoms where the suspension rests, and the
    /// colormap strips that make up the paintable body.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string CarKitPath = Root + "/Art/CarKit";
        const string CarLibraryPath = CarKitPath + "/CarModelLibrary.asset";
        const float MaxBodyLength = 3.8f;
        const float MaxBodyWidth = 2.0f; // the collider is 1.8 wide
        /// <summary>Wheel bottom in car space with the suspension fully extended (anchor 0.45 - rest 0.45 - radius 0.35).</summary>
        const float WheelRestBottom = -0.35f;

        static readonly (string file, string name)[] CarModels =
        {
            ("sedan", "Sedan"), ("sedan-sports", "Spor Sedan"), ("hatchback-sports", "Hatchback"), ("race", "Formula"),
            ("race-future", "Fütüristik"), ("suv", "SUV"), ("truck", "Kamyonet"), ("van", "Van"),
        };

        static readonly string[] WheelNodes = { "wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right" };

        [MenuItem("Car Party/Rebuild Car Model Library")]
        public static CarModelLibrary BuildCarModelLibrary()
        {
            var colormap = ImportColormap();
            var material = CreateMaterial("CarKit", Color.white, 0.35f);
            material.SetTexture("_BaseMap", colormap);
            EditorUtility.SetDirty(material);

            var entries = new List<CarModelLibrary.Entry>();
            foreach (var (file, name) in CarModels)
            {
                string path = $"{CarKitPath}/Models/{file}.fbx";
                ConfigureModelImporter(path);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset)
                {
                    Debug.LogError($"[CarParty] Missing car model {path}");
                    continue;
                }
                entries.Add(FitModel(asset, name, colormap));
            }

            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<CarModelLibrary>();
                AssetDatabase.CreateAsset(library, CarLibraryPath);
            }
            var so = new SerializedObject(library);
            so.FindProperty("material").objectReferenceValue = material;
            so.FindProperty("colormap").objectReferenceValue = colormap;
            so.ApplyModifiedPropertiesWithoutUndo();
            typeof(CarModelLibrary).GetField("models", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(library, entries.ToArray());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        static Texture2D ImportColormap()
        {
            string path = CarKitPath + "/colormap.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ConfigureModelImporter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer) return;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.SaveAndReimport();
        }

        static CarModelLibrary.Entry FitModel(GameObject asset, string displayName, Texture2D colormap)
        {
            var temp = (GameObject)Object.Instantiate(asset);
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;
                var wheels = WheelNodes.Select(n => FindChild(temp.transform, n)).ToArray();
                if (wheels.Any(w => !w)) Debug.LogError($"[CarParty] {asset.name}: wheel nodes missing");

                Vector3 Center(Transform t) => t.GetComponentInChildren<Renderer>().bounds.center;
                float frontZ = (Center(wheels[0]).z + Center(wheels[1]).z) * 0.5f;
                float backZ = (Center(wheels[2]).z + Center(wheels[3]).z) * 0.5f;
                bool facesBack = frontZ < backZ;
                var rotation = facesBack ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

                var bounds = new Bounds(Center(wheels[0]), Vector3.zero);
                foreach (var r in temp.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                float scale = Mathf.Min(MaxBodyLength / bounds.size.z, MaxBodyWidth / bounds.size.x);

                var wheelBounds = wheels[0].GetComponentInChildren<Renderer>().bounds;
                float wheelBottom = wheelBounds.center.y - wheelBounds.extents.y;
                float wheelbaseMid = (frontZ + backZ) * 0.5f;
                Vector3 pivot = new(bounds.center.x, wheelBottom, wheelbaseMid);
                Vector3 position = new Vector3(0f, WheelRestBottom, 0f) - rotation * (pivot * scale);

                var strips = BodyStrips(FindChild(temp.transform, "body"), colormap, asset.name);
                Debug.Log($"[CarParty] {asset.name}: size {bounds.size}, scale {scale:0.00}, facesBack {facesBack}, " +
                          $"wheel r {wheelBounds.extents.y * scale:0.00}, strips [{string.Join(",", strips)}]");

                return new CarModelLibrary.Entry
                {
                    displayName = displayName,
                    model = asset,
                    localPosition = position,
                    localRotation = rotation,
                    scale = scale,
                    wheelNodes = WheelNodes,
                    bodyStrips = strips,
                };
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        /// <summary>
        /// The paintable body: the coloured (saturated) colormap strip covering the most surface of the body mesh.
        /// Grey chassis, dark trim, glass and lights stay as designed.
        /// </summary>
        static int[] BodyStrips(Transform body, Texture2D colormap, string modelName)
        {
            var mesh = body ? body.GetComponentInChildren<MeshFilter>().sharedMesh : null;
            if (!mesh) return System.Array.Empty<int>();

            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var triangles = mesh.triangles;
            var area = new Dictionary<int, float>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector2 uv = (uvs[triangles[i]] + uvs[triangles[i + 1]] + uvs[triangles[i + 2]]) / 3f;
                int column = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * CarModelLibrary.StripColumns), 0, CarModelLibrary.StripColumns - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * CarModelLibrary.StripRows), 0, CarModelLibrary.StripRows - 1);
                int strip = row * CarModelLibrary.StripColumns + column;
                area[strip] = area.GetValueOrDefault(strip) + Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            }

            int stripWidth = colormap.width / CarModelLibrary.StripColumns;
            int stripHeight = colormap.height / CarModelLibrary.StripRows;
            Color Average(int strip)
            {
                var pixels = colormap.GetPixels(strip % CarModelLibrary.StripColumns * stripWidth,
                    strip / CarModelLibrary.StripColumns * stripHeight, stripWidth, stripHeight);
                var sum = Color.clear;
                foreach (var p in pixels) sum += p;
                return sum / pixels.Length;
            }

            var ranked = area.OrderByDescending(kv => kv.Value).ToList();
            Debug.Log($"[CarParty] {modelName} strip areas: " +
                      string.Join(", ", ranked.Take(6).Select(kv => $"{kv.Key}={kv.Value:0.00} #{ColorUtility.ToHtmlStringRGB(Average(kv.Key))}")));

            bool Paint(int strip)
            {
                Color.RGBToHSV(Average(strip), out _, out float s, out float v);
                return s > 0.3f && v > 0.4f;
            }

            var paint = ranked.Where(kv => Paint(kv.Key)).Select(kv => kv.Key).Take(1).ToArray();
            if (paint.Length == 0) Debug.LogWarning($"[CarParty] {modelName}: no paintable body strip found");
            return paint;
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindChild(child, name);
                if (found) return found;
            }
            return null;
        }
    }
}
