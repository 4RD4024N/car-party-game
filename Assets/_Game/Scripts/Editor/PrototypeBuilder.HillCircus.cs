using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// TAÇ KAPMA's first own map, <b>Map_Hill_01 - Sirk Çadırı</b> (docs/MapPlan.md 3.3.1): the inside of a big top at
    /// night, made in Blender (ArtSource/Maps/_build/HillCircus.py → Art/Arenas/HillCircus.fbx) and put together here:
    /// <list type="bullet">
    /// <item>the model by its prefixes (ROAD_/SOLID_ colliders, COL_ the invisible net and shell, GLOW_ lit by
    /// themselves, ANIM_ left free for <see cref="HillCircusRig"/>);</item>
    /// <item>a one-arena <see cref="SumoArenaSet"/> (the ring on the drum: MK_HILL, its radius from the marker's scale;
    /// eight starts) that the scene's <see cref="MapLinks"/> hands to the Playground's King of the Hill mode, as the sumo
    /// islands did;</item>
    /// <item>the rig (cannon, trapeze, spots, bunting, crowd), the lights - four follow spots and four colour washes on
    /// the truss, warm fills on the stands, the entrance lamps - and the night air (<see cref="DriftAtmosphere"/>).</item>
    /// </list>
    /// The edge is a drop: past the 0.4 m curb the safety net 6 m down catches the car (below the mode's fall height,
    /// FloorY - 3, so it comes back at a start); an invisible shell round the pit and a lid keep anything launched in.
    /// Built again by the upkeep when the model changes (<see cref="BuildHillCircusMapIfOutOfDate"/>).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>The scene's name (one of KingOfTheHillMode's mapScenes).</summary>
        public const string HillCircusScene = "Map_Hill_01";
        const string HillCircusModelPath = Root + "/Art/Arenas/HillCircus.fbx";
        const int HillCircusVersion = 2;
        const string HillCircusStampPrefix = "HillCircus #";
        // Where the big top stands: the sumo islands' spot (never loaded at the same time), its floor top 8 m up.
        static readonly Vector3 HillCircusOrigin = new(0f, 8f, 115f);

        static string HillCircusStamp()
        {
            var bytes = File.Exists(HillCircusModelPath) ? File.ReadAllBytes(HillCircusModelPath) : new byte[0];
            string hash = System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            return Hash128.Compute(hash + "|v" + HillCircusVersion).ToString().Substring(0, 10);
        }

        static string HillCircusScenePath => $"{MapsFolder}/{HillCircusScene}.unity";

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool HillCircusMapOutOfDate()
        {
            if (!File.Exists(HillCircusModelPath)) return false;
            return !File.Exists(HillCircusScenePath)
                   || !File.ReadAllText(HillCircusScenePath).Contains("m_Name: " + HillCircusStampPrefix + HillCircusStamp());
        }

        /// <summary>The upkeep: the big top built again if its model changed (the open scenes put back after).</summary>
        public static void BuildHillCircusMapIfOutOfDate()
        {
            if (!HillCircusMapOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildHillCircusMap();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Taç Kapma/Rebuild Sirk Çadırı (Map_Hill_01)")]
        public static void BuildHillCircusMap()
        {
            if (!File.Exists(HillCircusModelPath))
            {
                Debug.LogError($"[CarParty] {HillCircusModelPath} is missing: run ArtSource/Maps/_build/HillCircus.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(HillCircusModelPath, "HillCircus", HillCircusOrigin).transform;
            new GameObject(HillCircusStampPrefix + HillCircusStamp());

            // Glowing parts: bulbs, lenses, the fuse, the entrance star, the camera flashes.
            var glow = HillCircusGlowMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("GLOW_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            // The canvas and the crowd throw no shadows over the ring (the follow spots' would be all canvas).
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("DECO_HillCircusTent") || r.name.StartsWith("DECO_HillCircusValance") || r.name.StartsWith("ANIM_HillCircusBunting"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The ARENA_ node, if it holds the markers (an empty ARENA_ beside them would leave the ring unset).
            var arena = FindPrefixed(root, "ARENA_") ?? root;
            if (!FindPrefixed(arena, "MK_HILL")) arena = root;
            var set = root.gameObject.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            var hill = FindPrefixed(arena, "MK_HILL");
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
            AssignArray(element.FindPropertyRelative("spawns"), starts);
            element.FindPropertyRelative("hill").objectReferenceValue = hill;
            element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 6f;
            so.ApplyModifiedPropertiesWithoutUndo();

            HillCircusLights(root);
            var rig = root.gameObject.AddComponent<HillCircusRig>();
            rig.Collect();
            EditorUtility.SetDirty(rig);

            // Night in the big top: the moon all but gone, the air hazy and warm-dark, the camera clearing to it.
            root.gameObject.AddComponent<DriftAtmosphere>().Within(260f).ClearToSky().Configure(
                new Vector3(70f, 30f, 0f), new Color(0.45f, 0.5f, 0.8f), 0.06f,
                new Color(0.07f, 0.035f, 0.06f), 0.0055f, new Color(0.03f, 0.015f, 0.04f),
                new Color(0.3f, 0.22f, 0.36f), new Color(0.4f, 0.25f, 0.2f), new Color(0.12f, 0.08f, 0.07f), 0.85f);

            // The map's link into the Playground's King of the Hill mode: this arena set.
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(KingOfTheHillMode).FullName}, {typeof(KingOfTheHillMode).Assembly.GetName().Name}",
                    field = "arenas", values = new Object[] { set },
                },
            });
            EditorUtility.SetDirty(links);
            SaveWithNetworkIds(scene, HillCircusScenePath);
            Debug.Log($"[CarParty] {HillCircusScene} (Sirk Çadırı) built from {HillCircusModelPath}: {starts.Length} starts, " +
                      $"ring {(hill ? Mathf.Abs(hill.lossyScale.x) : 0f):0.0} m.");
        }

        static Material HillCircusGlowMaterial()
        {
            const string path = Root + "/Art/Arenas/Palette_Glow_Circus.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            material.SetTexture("_BaseMap", palette);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.3f);
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", palette);
            material.SetColor("_EmissionColor", Color.white * 1.9f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Follow spots (warm white, narrow: the rig keeps them on the king) and colour washes on the truss, each at its
        // can's lens pointing straight down at rest; warm fills on the stands and the canvas; the entrance lamps.
        static void HillCircusLights(Transform root)
        {
            Light Spot(Transform can, Color colour, float angle, float intensity, bool shadows)
            {
                var lens = FindPrefixed(can, "MK_LENS_");
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(can, true);
                light.transform.SetPositionAndRotation(lens ? lens.position : can.position + Vector3.down * 1.3f,
                    Quaternion.LookRotation(Vector3.down, Vector3.forward));
                light.type = LightType.Spot;
                light.color = colour;
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.6f;
                light.range = 48f;
                light.intensity = intensity;
                light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                return light;
            }
            var follow = FindAllPrefixed(root, "ANIM_HillCircusFollowSpot_");
            for (int i = 0; i < follow.Length; i++) Spot(follow[i], new Color(1f, 0.94f, 0.8f), 22f, 1100f, shadows: i < 2);
            Color[] washes = { new(1f, 0.25f, 0.75f), new(0.2f, 0.85f, 1f), new(1f, 0.6f, 0.15f), new(0.55f, 0.3f, 1f) };
            var wash = FindAllPrefixed(root, "ANIM_HillCircusWashSpot_");
            for (int i = 0; i < wash.Length; i++) Spot(wash[i], washes[i % washes.Length], 58f, 380f, shadows: false);

            var fills = new GameObject("Fills").transform;
            fills.SetParent(root, false);
            var center = FindPrefixed(root, "MK_ARENA_CENTER");
            Vector3 c = center ? center.position : root.position;
            void Point(Vector3 at, Color colour, float range, float intensity)
            {
                var light = new GameObject("Fill").AddComponent<Light>();
                light.transform.SetParent(fills, true);
                light.transform.position = at;
                light.type = LightType.Point;
                light.color = colour;
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
            }
            for (int k = 0; k < 4; k++)
            {
                float a = (45f + 90f * k) * Mathf.Deg2Rad;
                Point(c + new Vector3(Mathf.Cos(a) * 44f, 13f, Mathf.Sin(a) * 44f), new Color(1f, 0.6f, 0.38f), 26f, 110f);
            }
            Point(c + Vector3.up * 30f, new Color(0.55f, 0.32f, 0.55f), 48f, 160f);
            Point(c + Vector3.up * 9f, new Color(1f, 0.85f, 0.65f), 30f, 45f);
            foreach (var lamp in FindAllPrefixed(root, "MK_LAMP_"))
                Point(lamp.position, new Color(1f, 0.72f, 0.4f), 18f, 70f);
        }
    }
}
