using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The sumo's maps, each from a plan (ArtSource/Maps/SumoPlans): ArtSource/Maps/_build/SumoMaps.py makes the meshes and a list of starts and
    /// shared prefabs, this puts them in a scene. A mesh is named PREFIX_part__Kind_rrggbb; its material and collider come from the name.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoPlanVersion = 1;
        const string SumoPlanFolder = Root + "/Art/Arenas/Sumo";
        const string SumoPlanLists = "ArtSource/Maps/SumoPlans";
        const string SumoPlanStampPrefix = "SumoPlan #";
        const float SumoLandReach = 290f; // m round the middle: the map's own light

        [Serializable] class SumoBuilt { public float[] starts; public SumoBuiltProp[] props; public SumoBuiltSpin spin; }
        [Serializable] class SumoBuiltSpin { public float x, y, z, speed; public float[] axis; }

        [Serializable]
        class SumoBuiltProp
        {
            public string prefab;
            public float x, y, z, yaw, scale;
            public float[] solid;
        }

        sealed class SumoPlan
        {
            public string scene, id;
            public Vector3 sun;
            public Color sunColour, fog, sky, above, side, under;
            public float sunPower, haze;
            public SkyStyle style;
            public Color shallow, deep;     // its water
            public float clarity = 1.4f, ripple = 0.22f, foam = 0.12f;
        }

        static Color Hue(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <summary>Apart from each other: a check that loads every map at once finds each one's floor alone.</summary>
        static Vector3 SumoPlanOrigin(int i) => new(-2400f + 600f * (i % 3), 300f, 3200f + 600f * (i / 3));

        static string SumoPlanModel(SumoPlan plan) => $"{SumoPlanFolder}/{plan.id}.fbx";
        static string SumoPlanList(SumoPlan plan) => $"{SumoPlanLists}/{plan.id}.built.json";
        static string SumoPlanScene(SumoPlan plan) => $"{MapsFolder}/{plan.scene}.unity";

        static string SumoPlanStamp(SumoPlan plan)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => File.Exists(path) ? Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            return Hash128.Compute(Hash(SumoPlanModel(plan)) + "|" + Hash(SumoPlanList(plan)) + "|v" + SumoPlanVersion).ToString().Substring(0, 10);
        }

        static bool SumoPlanOutOfDate(SumoPlan plan) => File.Exists(SumoPlanModel(plan)) && File.Exists(SumoPlanList(plan))
            && (!File.Exists(SumoPlanScene(plan)) || !File.ReadAllText(SumoPlanScene(plan)).Contains("m_Name: " + SumoPlanStampPrefix + SumoPlanStamp(plan)));

        static void BuildSumoPlan(int index)
        {
            var plan = SumoPlans[index];
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigurePrefixedImport(SumoPlanModel(plan));
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SumoPlanModel(plan)));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = plan.scene;
            root.transform.position = SumoPlanOrigin(index);
            var list = JsonUtility.FromJson<SumoBuilt>(File.ReadAllText(SumoPlanList(plan)));
            new GameObject(SumoPlanStampPrefix + SumoPlanStamp(plan));

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) DressSumoPart(plan, r);
            SpinSumoParts(root.transform, list.spin);

            var middle = new GameObject("MK_ARENA_CENTER").transform;
            middle.SetParent(root.transform, false);
            var starts = new Transform[list.starts.Length / 4];
            for (int i = 0; i < starts.Length; i++)
            {
                starts[i] = new GameObject($"MK_SPAWN_{i + 1}").transform;
                starts[i].SetParent(root.transform, false);
                starts[i].SetLocalPositionAndRotation(new Vector3(list.starts[i * 4], list.starts[i * 4 + 1], list.starts[i * 4 + 2]), Quaternion.Euler(0f, list.starts[i * 4 + 3], 0f));
            }
            PlaceSumoProps(root.transform, list.props);

            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var arenas = so.FindProperty("arenas");
            arenas.arraySize = 1;
            var entry = arenas.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("name").stringValue = plan.id;
            entry.FindPropertyRelative("center").objectReferenceValue = middle;
            AssignArray(entry.FindPropertyRelative("spawns"), starts);
            entry.FindPropertyRelative("hill").objectReferenceValue = null;
            entry.FindPropertyRelative("hillRadius").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<DriftAtmosphere>().Within(SumoLandReach).ClearToSky().Sky(plan.style)
                .Configure(plan.sun, plan.sunColour, plan.sunPower, plan.fog, plan.haze, plan.sky, plan.above, plan.side, plan.under, 1f);

            // grass and sand sound and look what they are, and hold a car nearly as well as stone
            var ground = root.AddComponent<DriveSurfaceScene>();
            var strength = new SerializedObject(ground);
            strength.FindProperty("physicsStrength").floatValue = 0.25f;
            strength.ApplyModifiedPropertiesWithoutUndo();

            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}", field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            SaveWithNetworkIds(scene, SumoPlanScene(plan));
            Debug.Log($"[CarParty] {plan.scene} built from {plan.id}: {starts.Length} starts, {list.props.Length} props.");
        }

        static void DressSumoPart(SumoPlan plan, MeshRenderer r)
        {
            var go = r.gameObject;
            string[] name = go.name.Split(new[] { "__" }, StringSplitOptions.None);
            string part = name[0], kind = name.Length > 1 ? name[1] : "";
            if (part.StartsWith("FLOOR_"))
            {
                AddMeshCollider(go);
                string ground = part.Split('_')[1];
                var surface = AssetDatabase.LoadAssetAtPath<DriveSurface>($"{Root}/Resources/DriveSurfaces/{ground}.asset");
                if (surface) DriveSurfaceTag.Set(go, surface);
                else Debug.LogError($"[CarParty] {plan.id}: no drive surface {ground}");
            }
            else if (part.StartsWith("SOLID_")) AddMeshCollider(go);
            else if (part.StartsWith("COL_"))
            {
                AddMeshCollider(go);
                Object.DestroyImmediate(r);
                MakeStatic(go);
                return;
            }
            if (part.StartsWith("WATER_"))
            {
                r.sharedMaterial = SumoPlanWater(plan);
                r.shadowCastingMode = ShadowCastingMode.Off;
                return;
            }
            r.sharedMaterial = SumoPlanMaterial(kind);
            if (part.StartsWith("DECO_land") || part.StartsWith("FLOOR_")) r.shadowCastingMode = ShadowCastingMode.Off;
            if (!part.StartsWith("SPIN_")) MakeStatic(go);
        }

        /// <summary>Parts named SPIN_ are drawn round their own hub and turn on it.</summary>
        static void SpinSumoParts(Transform root, SumoBuiltSpin spin)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("SPIN_")).Select(r => r.transform).ToArray();
            if (parts.Length == 0 || spin?.axis is not { Length: 3 }) return;
            var hub = new GameObject("Spin").transform;
            hub.SetParent(root, false);
            hub.localPosition = new Vector3(spin.x, spin.y, spin.z);
            foreach (var part in parts) part.SetParent(hub, false);
            hub.gameObject.AddComponent<DriftSpin>().Configure(new Vector3(spin.axis[0], spin.axis[1], spin.axis[2]), spin.speed, 0f);
        }

        /// <summary>One material for a kind of ground or stuff in one colour, shared by the maps: Turf_8a8f5a, Wood_7d6248, Glow_ffd9a0.</summary>
        static Material SumoPlanMaterial(string kind)
        {
            string path = $"{SumoPlanFolder}/Materials/Sumo_{kind}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var part = kind.Split('_');
            var paint = part[0] switch
            {
                "Turf" => MapPaint.Kind.Grass, "Cliff" => MapPaint.Kind.Rock, "Straw" => MapPaint.Kind.Grass,
                _ => Enum.TryParse(part[0], out MapPaint.Kind k) ? k : MapPaint.Kind.Paint,
            };
            if (!m)
            {
                Directory.CreateDirectory($"{SumoPlanFolder}/Materials");
                m = new Material(Shader.Find(MapPaint.ShaderName));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Hue(part[1]));
            m.SetFloat("_Smoothness", part[0] == "Glass" ? 0.75f : 0.22f);
            m.SetFloat("_Metallic", 0f);
            MapPaint.Style(m, paint);
            m.SetFloat("_GroundAmount", 1f);
            m.SetFloat("_GroundDrift", 0.7f);
            if (part[0] == "Glow") m.SetColor("_EmissionColor", Hue(part[1]) * 0.3f);
            // the shelves these floors are: the pattern reads from the car, not only up close
            if (paint is MapPaint.Kind.Wood or MapPaint.Kind.Paver or MapPaint.Kind.Stone) m.SetFloat("_FloorStrength", 0.85f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SumoPlanWater(SumoPlan plan)
        {
            string path = $"{SumoPlanFolder}/Materials/Water_{plan.id}.mat";
            var from = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Resources/MapLook/MapWaterTemplate.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory($"{SumoPlanFolder}/Materials");
                m = new Material(from);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.CopyPropertiesFromMaterial(from);
            m.SetColor("_ShallowColor", plan.shallow);
            m.SetColor("_DeepColor", plan.deep);
            m.SetFloat("_Clarity", plan.clarity);
            m.SetFloat("_DepthFade", plan.clarity * 1.2f);
            m.SetFloat("_Caustics", 0.35f);
            m.SetFloat("_FoamWidth", plan.foam);
            m.SetFloat("_FoamStrength", 0.6f);
            m.SetFloat("_RippleStrength", plan.ripple);
            m.SetFloat("_RippleSize", 6f);
            m.SetFloat("_Reflection", 0.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The shared trees and bushes in quieter greens, so the floor and its edge stay the first thing seen.</summary>
        static Material CalmLeaves(Material from)
        {
            if (!from || !from.name.StartsWith("Flora_")) return from;
            string path = $"{SumoPlanFolder}/Materials/{from.name}_Calm.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory($"{SumoPlanFolder}/Materials");
                m = new Material(from);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.CopyPropertiesFromMaterial(from);
            foreach (string name in new[] { "_BaseColor", "_DeepColor" })
            {
                Color.RGBToHSV(from.GetColor(name), out float h, out float s, out float v);
                m.SetColor(name, Color.HSVToRGB(h, s * 0.9f, v * 0.94f));
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void PlaceSumoProps(Transform root, SumoBuiltProp[] props)
        {
            var parent = new GameObject("Props").transform;
            parent.SetParent(root, false);
            foreach (var p in props)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{p.prefab}.prefab");
                if (!prefab)
                {
                    Debug.LogError($"[CarParty] sumo: no prefab {p.prefab}");
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetLocalPositionAndRotation(new Vector3(p.x, p.y, p.z), Quaternion.Euler(0f, p.yaw, 0f) * prefab.transform.localRotation);
                go.transform.localScale = prefab.transform.localScale * p.scale;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(CalmLeaves).ToArray();
                // looked at only, unless the plan gives it a box
                foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
                if (p.solid is { Length: 3 })
                {
                    var box = new GameObject("Solid " + prefab.name).AddComponent<BoxCollider>();
                    box.transform.SetParent(parent, false);
                    box.transform.SetLocalPositionAndRotation(new Vector3(p.x, p.y + p.solid[1] / 2f, p.z), Quaternion.Euler(0f, p.yaw, 0f));
                    box.size = new Vector3(p.solid[0], p.solid[1], p.solid[2]);
                }
            }
        }
    }
}
