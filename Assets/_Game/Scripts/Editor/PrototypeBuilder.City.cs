using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The cops-and-robbers city (Assets/_Game/Art/City/City.fbx, modelled in Blender, see ArtSource/City).</summary>
    public static partial class PrototypeBuilder
    {
        const string CityFolder = Root + "/Art/City";
        const string CityModelPath = CityFolder + "/City.fbx";
        const string CityPalettePath = CityFolder + "/city_palette.png";
        const string FootballModelPath = Root + "/Art/Arenas/FootballField.fbx";
        const string SumoModelPath = Root + "/Art/Arenas/SumoArenas.fbx";
        /// <summary>Where the city sits in the Playground scene: far east, clear of the playground and the arenas.</summary>
        static readonly Vector3 CityOrigin = new(700f, 0f, 0f);

        /// <summary>Kilograms per breakable type (BRK_&lt;type&gt;_nn); a car is ~800-1900 kg.</summary>
        static readonly Dictionary<string, float> BreakableMass = new()
        {
            ["lamp"] = 120f, ["trafficlight"] = 150f, ["sign"] = 40f, ["hydrant"] = 70f, ["bench"] = 60f,
            ["trash"] = 25f, ["mailbox"] = 40f, ["bollard"] = 50f, ["phonebooth"] = 120f, ["fence"] = 30f,
            ["barrier"] = 25f, ["cone"] = 4f, ["tree_small"] = 80f, ["crate"] = 30f, ["planter"] = 60f,
            ["newsstand"] = 50f, ["rail"] = 25f, ["crossing_arm"] = 20f, ["piece"] = 30f,
        };

        /// <summary>The city's game markers (MK_ empties in the FBX).</summary>
        class CityMarkers
        {
            public Transform[] cops, robbers, loot, escapes, respawns;
            public Transform hideout, policeStation, bank;
        }

        /// <summary>
        /// Puts the city and the cops-and-robbers mode into the existing Playground scene (keeping everything else in
        /// it): replaces a previous city, and adds the mode to the GameManager's list.
        /// </summary>
        [MenuItem("Car Party/Add City To Playground")]
        public static void AddCityToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name == "City").ToList()) Object.DestroyImmediate(root);

            var gameManager = Object.FindFirstObjectByType<GameManager>();
            if (!gameManager)
            {
                Debug.LogError("[CarParty] The Playground scene has no GameManager.");
                return;
            }
            var systems = gameManager.gameObject;
            foreach (var old in systems.GetComponents<CopsAndRobbersMode>()) Object.DestroyImmediate(old);
            foreach (var old in systems.GetComponents<LootState>()) Object.DestroyImmediate(old);

            var mode = AddCopsAndRobbers(systems);
            var so = new SerializedObject(gameManager);
            var modes = so.FindProperty("modes");
            var list = new List<Object>();
            for (int i = 0; i < modes.arraySize; i++)
            {
                var existing = modes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (existing) list.Add(existing);
            }
            list.Add(mode);
            AssignArray(modes, list.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] City added to the Playground at {CityOrigin}; modes: {list.Count}");
        }

        /// <summary>The city, its loot and drop-off markers, and the mode (with its LootState) on <paramref name="systems"/>.</summary>
        static CopsAndRobbersMode AddCopsAndRobbers(GameObject systems)
        {
            var (city, markers) = BuildCity();

            // Gold bags (shown by LootState) and the lit drop-off zones (hideout + escapes).
            var gold = CreateMaterial("LootGold", new Color(1f, 0.78f, 0.15f), 0.7f);
            var lootBeam = CreateFxMaterial("LootBeam", additive: true, SoftParticleTexture());
            lootBeam.SetColor("_BaseColor", new Color(1f, 0.75f, 0.2f, 0.35f));
            var zoneGlow = CreateFxMaterial("DropZoneGlow", additive: true, SoftParticleTexture());
            zoneGlow.SetColor("_BaseColor", new Color(0.2f, 1f, 0.35f, 0.3f));
            EditorUtility.SetDirty(lootBeam);
            EditorUtility.SetDirty(zoneGlow);

            var modeObjects = new GameObject("CopsAndRobbers").transform;
            modeObjects.SetParent(city.transform, false);
            var lootObjects = new GameObject[markers.loot.Length];
            for (int i = 0; i < markers.loot.Length; i++)
            {
                var bag = new GameObject($"Loot_{i + 1:00}");
                bag.transform.SetParent(modeObjects, false);
                bag.transform.position = markers.loot[i].position;
                var sack = CreateVisual(PrimitiveType.Sphere, "Sack", bag.transform, new Vector3(0f, 1.2f, 0f), Quaternion.identity,
                    new Vector3(1.1f, 1.2f, 1.1f), gold);
                CreateVisual(PrimitiveType.Cylinder, "Knot", sack.transform, new Vector3(0f, 0.55f, 0f), Quaternion.identity,
                    new Vector3(0.35f, 0.15f, 0.35f), gold);
                CreateVisual(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), Quaternion.identity,
                    new Vector3(0.8f, 14f, 0.8f), lootBeam);
                bag.SetActive(false);
                lootObjects[i] = bag;
            }

            var zones = new List<Transform> { markers.hideout };
            zones.AddRange(markers.escapes);
            zones.RemoveAll(z => !z);
            var zoneObjects = new GameObject[zones.Count];
            for (int i = 0; i < zones.Count; i++)
            {
                float scale = Mathf.Max(zones[i].lossyScale.x, zones[i].lossyScale.z);
                float radius = scale > 1.5f ? scale * 0.5f + 1f : 9f; // as CopsAndRobbersMode.DropRadius
                var zone = new GameObject($"DropZone_{zones[i].name}");
                zone.transform.SetParent(modeObjects, false);
                Vector3 ground = zones[i].position;
                ground.y = CityOrigin.y;
                zone.transform.position = ground;
                CreateVisual(PrimitiveType.Cylinder, "Ring", zone.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 0.04f, radius * 2f), zoneGlow);
                CreateVisual(PrimitiveType.Cylinder, "Column", zone.transform, new Vector3(0f, 3f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 3f, radius * 2f), zoneGlow);
                zone.SetActive(false);
                zoneObjects[i] = zone;
            }

            var lootState = systems.AddComponent<LootState>();
            var lootSo = new SerializedObject(lootState);
            AssignArray(lootSo.FindProperty("loot"), lootObjects);
            AssignArray(lootSo.FindProperty("dropZones"), zoneObjects);
            lootSo.ApplyModifiedPropertiesWithoutUndo();

            // Round spawns by slot (before the mode sorts the teams): alternately a cop and a robber spot.
            var mixed = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                if (i < markers.cops.Length) mixed.Add(markers.cops[i]);
                if (i < markers.robbers.Length) mixed.Add(markers.robbers[i]);
            }
            return AddMode<CopsAndRobbersMode>(systems, mixed.ToArray(),
                ("copSpawns", markers.cops), ("robberSpawns", markers.robbers), ("lootPoints", markers.loot),
                ("dropZones", zones.ToArray()), ("respawnPoints", markers.respawns), ("lootState", lootState),
                ("fallHeight", CityOrigin.y - 5f), ("roundTimeLimit", 180f), ("policeCarModel", 0));
        }

        /// <summary>
        /// Instantiates the city FBX at <see cref="CityOrigin"/> and sets it up by its name prefixes:
        /// ROAD_/SOLID_ visible with mesh colliders, COL_ invisible colliders, BLD_/DECO_/WATER_ visual only,
        /// BRK_ networked rigid props (box collider from the mesh, mass by type), MK_ markers.
        /// </summary>
        static (GameObject city, CityMarkers markers) BuildCity()
        {
            ConfigureCityImport();
            var material = CreateMaterial("CityPalette", Color.white, 0.15f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            EditorUtility.SetDirty(material);

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CityModelPath);
            var city = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(city, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            city.name = "City";
            city.transform.position = CityOrigin;

            SetupPrefixedObjects(city, material);

            var all = city.GetComponentsInChildren<Transform>(true);
            Transform[] Markers(string prefix) => all.Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();
            var markers = new CityMarkers
            {
                cops = Markers("MK_SPAWN_COP_"),
                robbers = Markers("MK_SPAWN_ROBBER_"),
                loot = Markers("MK_LOOT_"),
                escapes = Markers("MK_ESCAPE_"),
                respawns = Markers("MK_RESPAWN_"),
                hideout = all.FirstOrDefault(t => t.name == "MK_HIDEOUT"),
                policeStation = all.FirstOrDefault(t => t.name == "MK_POLICE_STATION"),
                bank = all.FirstOrDefault(t => t.name == "MK_BANK"),
            };
            Debug.Log($"[CarParty] City built: {markers.cops.Length} cop / {markers.robbers.Length} robber spawns, " +
                      $"{markers.loot.Length} loot, {markers.escapes.Length} escapes, {markers.respawns.Length} respawns, " +
                      $"{city.GetComponentsInChildren<Rigidbody>().Length} breakables");
            return (city, markers);
        }

        /// <summary>
        /// Sets up a model made with the prefix rules (city, arenas): ROAD_/SOLID_ visible with mesh colliders, COL_
        /// invisible colliders, BLD_/DECO_/WATER_ visual only, BRK_ networked rigid props (box collider from the mesh,
        /// mass by type), ROT_&lt;deg/s&gt;_ kinematic turning obstacles, MK_ markers (no renderer).
        /// </summary>
        static void SetupPrefixedObjects(GameObject root, Material material)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true).ToList())
            {
                if (t == root.transform) continue;
                var go = t.gameObject;
                foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
                if (go.TryGetComponent(out Renderer renderer)) renderer.sharedMaterial = material;
                string name = go.name;

                if (name.StartsWith("ROAD_") || name.StartsWith("SOLID_"))
                {
                    AddMeshCollider(go);
                    MakeStatic(go);
                }
                else if (name.StartsWith("COL_"))
                {
                    AddMeshCollider(go);
                    if (renderer) Object.DestroyImmediate(renderer);
                    MakeStatic(go);
                }
                else if (name.StartsWith("BLD_") || name.StartsWith("DECO_") || name.StartsWith("WATER_"))
                {
                    MakeStatic(go);
                    // Clouds hang over the whole place: their shadows would blot the ground.
                    if (renderer && name.Contains("cloud")) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name.StartsWith("BRK_") && go.GetComponent<MeshFilter>())
                {
                    go.AddComponent<BoxCollider>(); // sized to the mesh
                    AddBody(go, BreakableMass.TryGetValue(BreakableType(name), out float mass) ? mass : 40f);
                    MakeNetworked(go);
                }
                else if (name.StartsWith("ROT_"))
                {
                    // ROT_35_sweeper: 35 degrees a second about the vertical through its origin.
                    AddMeshCollider(go);
                    var body = go.AddComponent<Rigidbody>();
                    body.isKinematic = true;
                    var parts = name.Split('_');
                    float speed = parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : 30f;
                    go.AddComponent<CarParty.Modes.Rotator>().DegreesPerSecond = speed;
                }
                else if (name.StartsWith("MK_") && renderer)
                {
                    Object.DestroyImmediate(renderer);
                }
            }
        }

        static void AddMeshCollider(GameObject go)
        {
            if (!go.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return;
            go.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }

        static void MakeStatic(GameObject go) =>
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        static void ConfigureCityImport() => ConfigurePrefixedImport(CityModelPath);

        /// <summary>Model import for prefixed models: no materials, colliders, animation, cameras or lights; the palette flat.</summary>
        static void ConfigurePrefixedImport(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter model)
            {
                bool changed = model.materialImportMode != ModelImporterMaterialImportMode.None || model.addCollider
                               || model.importAnimation || model.importCameras || model.importLights;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.addCollider = false;
                model.importAnimation = false;
                model.importCameras = false;
                model.importLights = false;
                model.animationType = ModelImporterAnimationType.None;
                if (changed) model.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(CityPalettePath) is TextureImporter palette)
            {
                // Flat colour cells: no blending between neighbours.
                bool changed = palette.filterMode != FilterMode.Point || palette.mipmapEnabled
                               || palette.textureCompression != TextureImporterCompression.Uncompressed;
                palette.filterMode = FilterMode.Point;
                palette.mipmapEnabled = false;
                palette.textureCompression = TextureImporterCompression.Uncompressed;
                palette.wrapMode = TextureWrapMode.Clamp;
                if (changed) palette.SaveAndReimport();
            }
        }


        /// <summary>Logs what the city FBX holds: objects per name prefix, markers, breakable types, bounds.</summary>
        [MenuItem("Car Party/Report City")]
        public static void ReportCity() => ReportPrefixedModel(CityModelPath);

        /// <summary>Batch mode: -executeMethod ...ReportArenas logs the football field and the sumo arena set.</summary>
        [MenuItem("Car Party/Report Arenas")]
        public static void ReportArenas()
        {
            ReportPrefixedModel(FootballModelPath);
            ReportPrefixedModel(SumoModelPath);
        }

        /// <summary>Logs a prefixed (ROAD_/BLD_/BRK_/MK_...) model: objects per prefix, markers, breakables, bounds.</summary>
        static void ReportPrefixedModel(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset)
            {
                Debug.LogError($"[CityReport] No model at {path}");
                return;
            }
            var all = asset.GetComponentsInChildren<Transform>(true).Where(t => t != asset.transform).ToList();
            string Prefix(string name) => name.Contains('_') ? name.Substring(0, name.IndexOf('_') + 1) : name;
            var lines = new List<string> { $"[CityReport] {path}: {all.Count} objects; root rot {asset.transform.localEulerAngles} scale {asset.transform.localScale}" };
            foreach (var group in all.GroupBy(t => Prefix(t.name)).OrderBy(g => g.Key))
            {
                int tris = group.Sum(t => t.TryGetComponent(out MeshFilter f) && f.sharedMesh ? f.sharedMesh.triangles.Length / 3 : 0);
                lines.Add($"  {group.Key}: {group.Count()} objects, {tris} tris");
            }
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in asset.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            lines.Add($"  bounds {bounds.center:F1} size {bounds.size:F1}");
            var breakables = all.Where(t => t.name.StartsWith("BRK_"));
            lines.Add("  BRK types: " + string.Join(", ", breakables.GroupBy(t => BreakableType(t.name)).Select(g => $"{g.Key}×{g.Count()}")));
            lines.Add("  BRKSET: " + string.Join(", ", all.Where(t => t.name.StartsWith("BRKSET_")).Select(t => $"{t.name}({t.childCount})")));
            foreach (var t in all.Where(t => t.name.StartsWith("MK_") || t.name.StartsWith("ARENA_") || t.name.StartsWith("ROT_")).OrderBy(t => t.name))
                lines.Add($"  {t.name}: parent {t.parent.name} pos {t.position:F1} fwd {t.forward:F2} up {t.up:F2} scale {t.lossyScale:F1}");
            foreach (var t in all.Where(t => t.name.StartsWith("BRK_")).Take(6))
            {
                var r = t.GetComponent<Renderer>();
                lines.Add($"  sample {t.name}: pos {t.position:F2} parent {t.parent.name} bounds min {(r ? r.bounds.min : Vector3.zero):F2} max {(r ? r.bounds.max : Vector3.zero):F2}");
            }
            Debug.Log(string.Join("\n", lines));
        }

        /// <summary>"BRK_lamp_014" → "lamp", "BRK_tree_small_3" → "tree_small", "BRK_piece_2" → "piece".</summary>
        static string BreakableType(string name)
        {
            var parts = name.Split('_');
            int end = parts.Length;
            while (end > 2 && int.TryParse(parts[end - 1].Split('.')[0], out _)) end--;
            return string.Join("_", parts.Skip(1).Take(end - 1));
        }
    }
}
