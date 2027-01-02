using System;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The party modes' maps: what ArtSource/Maps/_build/PartyMaps.py made (a model and a list) put together as Resources/PartyMaps/&lt;id&gt;.prefab.
    /// Names, materials and colliders go by the sumo maps' rules (PrototypeBuilder.SumoPlans.cs); docs/PARTY_MAPS.md tells the rest.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int PartyMapVersion = 1;
        const string PartyMapModels = Root + "/Art/Arenas/Party";
        const string PartyMapLists = "ArtSource/Maps/PartyPlans";
        const string PartyMapPrefabs = Root + "/Resources/PartyMaps";
        const string PartyStampPrefix = "PartyMap #";

        [Serializable] class PartyBuilt : SumoBuilt { public PartyPoint[] points; public PartyHub[] hubs; public PartyMaterial[] materials; public PartyAir air; public PartyWater water; }
        [Serializable] class PartyPoint { public string name; public float x, y, z, yaw; }
        [Serializable] class PartyHub { public string name; public float x, y, z, yaw, speed; public float[] axis; public bool body; }
        [Serializable] class PartyMaterial { public string kind, path; }

        /// <summary>Colours as rrggbb. reach: how far from the middle this light holds.</summary>
        [Serializable]
        class PartyAir
        {
            public string style = "Day", sunColour = "FFF0D6", fog = "BCCBD0", sky = "3B82C6", above = "84AACC", side = "C2C0B2", under = "5E5A4C";
            public float[] sun = { 40f, 30f, 0f };
            public float sunPower = 1.5f, haze = 0.0015f, reach = 400f, runs = 0.55f;
        }

        [Serializable]
        class PartyWater
        {
            public string shallow = "2F8C92", deep = "0C4654";
            public float clarity = 1.4f, ripple = 0.3f, foam = 0.3f, wave;
        }

        static bool IsPartyMapModel(string path) => path.Contains("/Art/Arenas/Party/") && path.EndsWith(".fbx");

        static string[] PartyMapIds() => Directory.Exists(PartyMapModels)
            ? Directory.GetFiles(PartyMapModels, "*.fbx").Select(Path.GetFileNameWithoutExtension).Where(id => File.Exists($"{PartyMapLists}/{id}.built.json")).ToArray()
            : Array.Empty<string>();

        static string PartyMapStamp(string id)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path)));
            return Hash128.Compute(Hash($"{PartyMapModels}/{id}.fbx") + "|" + Hash($"{PartyMapLists}/{id}.built.json") + "|v" + PartyMapVersion).ToString().Substring(0, 10);
        }

        static bool PartyMapOutOfDate(string id)
        {
            string prefab = $"{PartyMapPrefabs}/{id}.prefab";
            return !File.Exists(prefab) || !File.ReadAllText(prefab).Contains("m_Name: " + PartyStampPrefix + PartyMapStamp(id));
        }

        [MenuItem("Car Party/Maps/Party/Update")]
        public static void UpdatePartyMaps()
        {
            var stale = PartyMapIds().Where(PartyMapOutOfDate).ToArray();
            if (stale.Length == 0) return;
            AssetDatabase.Refresh();
            KeepingOpenScenes(() => Array.ForEach(stale, id =>
            {
                // one recipe gone wrong does not hold up the rest
                try { BuildPartyMap(id); }
                catch (Exception e) { Debug.LogError($"[CarParty] party map {id}: {e}"); }
            }));
        }

        static void BuildPartyMap(string id)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string model = $"{PartyMapModels}/{id}.fbx";
            ConfigurePrefixedImport(model);
            var list = JsonUtility.FromJson<PartyBuilt>(File.ReadAllText($"{PartyMapLists}/{id}.built.json"));
            var air = list.air;
            var water = list.water;
            var plan = new SumoPlan
            {
                id = "party_" + id, style = Enum.TryParse(air.style, out SkyStyle style) ? style : SkyStyle.Day, sun = new Vector3(air.sun[0], air.sun[1], air.sun[2]),
                sunColour = Hue(air.sunColour), sunPower = air.sunPower, fog = Hue(air.fog), haze = air.haze, sky = Hue(air.sky), above = Hue(air.above), side = Hue(air.side),
                under = Hue(air.under), shallow = Hue(water.shallow), deep = Hue(water.deep), clarity = water.clarity, ripple = water.ripple, foam = water.foam, wave = water.wave, runs = air.runs,
            };
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = id;
            root.transform.position = Vector3.zero;
            new GameObject(PartyStampPrefix + PartyMapStamp(id)).transform.SetParent(root.transform, false);

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                string kind = r.name.Split(new[] { "__" }, StringSplitOptions.None).Last();
                var own = list.materials?.FirstOrDefault(m => m.kind == kind);
                DressSumoPart(plan, r, own == null ? null : AssetDatabase.LoadAssetAtPath<Material>($"{Root}/{own.path}.mat"));
                if (own != null && r && !r.sharedMaterial) Debug.LogError($"[CarParty] {id}: no material {own.path}");
            }
            StepPartyParts(root.transform);
            SpinSumoParts(root.transform, list.spin);
            SetUpSumoRunner(root.transform, list.run);
            SetUpSumoPlates(root.transform);
            SetUpSumoJets(root.transform, list.jets);
            SetUpSumoTraffic(root.transform, list.traffic);
            LightSumoPlan(root.transform, list.lights);
            PlaceSumoProps(root.transform, list.props);
            var hubs = list.hubs.Select(h => new PartyMap.Hub { name = h.name, at = PartyHubOf(root.transform, h) }).ToArray();

            // grass and sand sound and look what they are, and hold a car nearly as well as stone
            var strength = new SerializedObject(root.AddComponent<DriveSurfaceScene>());
            strength.FindProperty("physicsStrength").floatValue = 0.25f;
            strength.ApplyModifiedPropertiesWithoutUndo();
            var sky = new GameObject("Atmosphere");
            sky.transform.SetParent(root.transform, false);
            sky.AddComponent<DriftAtmosphere>().Within(air.reach).ClearToSky().Sky(plan.style)
                .Configure(plan.sun, plan.sunColour, plan.sunPower, plan.fog, plan.haze, plan.sky, plan.above, plan.side, plan.under, 1f);

            root.AddComponent<PartyMap>().Configure(list.points.Select(p => new PartyMap.Point { name = p.name, at = new Vector3(p.x, p.y, p.z), yaw = p.yaw }).ToArray(), hubs);
            Directory.CreateDirectory(PartyMapPrefabs);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PartyMapPrefabs}/{id}.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] party map {id} built: {root.GetComponentsInChildren<Renderer>().Length} renderers, {list.points.Length} points, {list.props.Length} props.");
        }

        /// <summary>LOD_name_level_ parts: level 0 from close by, 1 from a little way off, 2 from far; one group a name (wide..: big things, seen whole from further).</summary>
        static void StepPartyParts(Transform root)
        {
            foreach (var group in root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("LOD_")).GroupBy(r => r.name.Split('_')[1]).ToArray())
            {
                var hub = new GameObject("Steps " + group.Key).transform;
                hub.SetParent(root, false);
                var levels = group.GroupBy(r => r.name.Split('_')[2]).OrderBy(l => l.Key).Select(l => l.ToArray()).ToArray();
                var bounds = group.First().bounds;
                foreach (var r in group)
                {
                    bounds.Encapsulate(r.bounds);
                    r.transform.SetParent(hub, true);
                }
                foreach (var r in levels.Last()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var steps = hub.gameObject.AddComponent<LODGroup>();
                // LOD_wide..: as big as a car or a statue, whole to some thirty metres and its second shape to a hundred
                bool wide = group.Key.StartsWith("wide");
                float[] until = { wide ? 0.7f : 0.8f, wide ? 0.4f : 0.3f, 0f };
                steps.SetLODs(levels.Select((l, i) => new LOD(i == levels.Length - 1 ? 0f : until[i], l)).ToArray());
                // small things in a wide bed: measured as five metres, so the near ones are drawn from about 16 m
                steps.localReferencePoint = hub.InverseTransformPoint(bounds.center);
                steps.size = wide ? 23f : 5f;
            }
        }

        /// <summary>HUB_name_ parts under their own hub, where the recipe put it; HUB_name_solid ones push.</summary>
        static Transform PartyHubOf(Transform root, PartyHub h)
        {
            string prefix = $"HUB_{h.name}_";
            var hub = new GameObject("Moves " + h.name).transform;
            var parts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith(prefix)).Select(r => r.transform).ToArray();
            hub.SetParent(root, false);
            foreach (var part in parts)
            {
                part.SetParent(hub, false);
                if (!part.name.StartsWith(prefix + "solid")) continue;
                var push = part.gameObject.AddComponent<MeshCollider>();
                push.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                push.convex = h.body;
            }
            hub.SetLocalPositionAndRotation(new Vector3(h.x, h.y, h.z), Quaternion.Euler(0f, h.yaw, 0f));
            if (h.body) CarriedSumoBody(hub);
            if (h.axis is { Length: 3 } && h.speed != 0f) hub.gameObject.AddComponent<DriftSpin>().Configure(new Vector3(h.axis[0], h.axis[1], h.axis[2]), h.speed, 0f);
            return hub;
        }
    }
}
