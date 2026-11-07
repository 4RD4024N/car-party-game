using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// HIRSIZ POLİS's "Hapishane Adası" (MapPlan 3.20.4): its own map scene, Map_Cops_Prison, from the whole-scene model
    /// Art/Arenas/CopsPrison.fbx (ArtSource/Maps/_build/CopsPrison.py) - a prison island in a foggy bay on a grey morning.
    /// <list type="bullet">
    /// <item>The markers as Map_City's: MK_SPAWN_COP_ in the prison yard (the cops' base), MK_SPAWN_ROBBER_ inside the old
    /// boathouse, MK_HIDEOUT there, MK_ESCAPE_ on the two wharves (one on the mainland, over the causeway), MK_LOOT_ and
    /// MK_RESPAWN_; <see cref="MapLinks"/> hands them, the bags and the lit zones to the Playground's mode and
    /// <see cref="LootState"/>.</item>
    /// <item>The sea is one WATER_ mesh at -1.4: the mode's <c>Soaked</c> puts a car in it back on the nearest marker. The
    /// land is at 0, so the mode's fall height of -5 holds here too.</item>
    /// <item>Seawall with an invisible top, parapets along the causeway with one too, invisible fences on the water round
    /// each dock and a 30 m shell round the whole bay: nobody leaves, and no bot sees a straight line across open water.</item>
    /// <item><see cref="CopsPrisonRig"/>: searchlights, patrol boat, swell, gulls, the foghorn. <see cref="DriftAtmosphere"/>:
    /// grey morning fog.</item>
    /// </list>
    /// Built again by <see cref="BuildCopsPrisonIfOutOfDate"/> when the model changes (a stamp in the scene).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CopsPrisonVersion = 1;
        public const string CopsPrisonScene = "Map_Cops_Prison";
        const string CopsPrisonModel = Root + "/Art/Arenas/CopsPrison.fbx";
        const string CopsPrisonStampPrefix = "CopsPrison #";
        // Where the city stands (never loaded at the same time): clear of the Playground; y = 0, as the mode's fall height wants.
        static readonly Vector3 CopsPrisonOrigin = new(700f, 0f, 0f);

        static string CopsPrisonScenePath => $"{MapsFolder}/{CopsPrisonScene}.unity";

        static string CopsPrisonStamp()
        {
            var bytes = File.Exists(CopsPrisonModel) ? File.ReadAllBytes(CopsPrisonModel) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + CopsPrisonVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another version of it.</summary>
        public static bool CopsPrisonMapOutOfDate()
        {
            if (!File.Exists(CopsPrisonModel)) return false;
            return !File.Exists(CopsPrisonScenePath)
                   || !File.ReadAllText(CopsPrisonScenePath).Contains("m_Name: " + CopsPrisonStampPrefix + CopsPrisonStamp());
        }

        /// <summary>The upkeep: Map_Cops_Prison built again if its model changed (the open scenes kept).</summary>
        public static void BuildCopsPrisonIfOutOfDate()
        {
            if (!CopsPrisonMapOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCopsPrisonMap();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Hırsız Polis/Rebuild Hapishane Adası (Map_Cops_Prison)")]
        public static void BuildCopsPrisonMap()
        {
            if (!File.Exists(CopsPrisonModel))
            {
                Debug.LogError($"[CarParty] {CopsPrisonModel} is missing: run ArtSource/Maps/_build/CopsPrison.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rootObject = InstantiatePrefixedModel(CopsPrisonModel, "CopsPrison", CopsPrisonOrigin);
            var root = rootObject.transform;
            new GameObject(CopsPrisonStampPrefix + CopsPrisonStamp());

            CopsPrisonMaterials(root);

            // ---- the mode's objects: the bags and the lit zones (as the city's)
            var lootBeam = CreateFxMaterial("LootBeam", additive: true, SoftParticleTexture());
            lootBeam.SetColor("_BaseColor", new Color(1f, 0.75f, 0.2f, 0.35f));
            var zoneGlow = CreateFxMaterial("DropZoneGlow", additive: true, SoftParticleTexture());
            zoneGlow.SetColor("_BaseColor", new Color(0.2f, 1f, 0.35f, 0.3f));
            EditorUtility.SetDirty(lootBeam);
            EditorUtility.SetDirty(zoneGlow);

            var modeObjects = new GameObject("CopsAndRobbers").transform;
            modeObjects.SetParent(root, true);
            var lootMarks = FindAllPrefixed(root, "MK_LOOT_");
            var lootObjects = new GameObject[lootMarks.Length];
            for (int i = 0; i < lootMarks.Length; i++)
            {
                var bag = new GameObject($"Loot_{i + 1:00}");
                bag.transform.SetParent(modeObjects, false);
                bag.transform.position = lootMarks[i].position;
                DressLootBag(bag);
                CreateVisual(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), Quaternion.identity,
                    new Vector3(0.8f, 14f, 0.8f), lootBeam);
                bag.SetActive(false);
                lootObjects[i] = bag;
            }

            // The zones: own markers with the exact size (a zone's radius is half its scale + 1, as DropRadius reads it).
            var zones = new List<Transform>();
            var zoneObjects = new List<GameObject>();
            void Zone(string marker, float radius, float groundOver)
            {
                var mark = FindPrefixed(root, marker);
                if (!mark)
                {
                    Debug.LogError($"[CarParty] {CopsPrisonModel} has no {marker}.");
                    return;
                }
                var zone = new GameObject($"Zone_{marker}").transform;
                zone.SetParent(modeObjects, true);
                zone.position = mark.position;
                zone.rotation = Quaternion.identity;
                float scale = (radius - 1f) * 2f;
                zone.localScale = new Vector3(scale, 1f, scale);
                zones.Add(zone);

                var look = new GameObject($"DropZone_{marker}");
                look.transform.SetParent(modeObjects, true);
                Vector3 ground = mark.position;
                ground.y = CopsPrisonOrigin.y + groundOver;
                look.transform.position = ground;
                CreateVisual(PrimitiveType.Cylinder, "Ring", look.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 0.04f, radius * 2f), zoneGlow);
                CreateVisual(PrimitiveType.Cylinder, "Column", look.transform, new Vector3(0f, 3f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 3f, radius * 2f), zoneGlow);
                look.SetActive(false);
                zoneObjects.Add(look);
            }
            // The hideout first (as the city's list); the docks' decks are 4 cm over the land.
            Zone("MK_HIDEOUT", 13f, 0.03f);
            Zone("MK_ESCAPE_A", 9f, 0.04f);
            Zone("MK_ESCAPE_B", 9f, 0.04f);

            // ---- the moving parts
            var searchlights = FindAllPrefixed(root, "MOV_CopsPrisonSearch_");
            var beams = FindAllPrefixed(root, "MOV_CopsPrisonBeam_");
            var aims = FindAllPrefixed(root, "MK_SEARCHAIM_");
            for (int i = 0; i < searchlights.Length; i++)
            {
                if (i >= beams.Length || i >= aims.Length) break;
                beams[i].SetParent(searchlights[i], true);
                if (beams[i].TryGetComponent(out Renderer beam)) beam.sharedMaterial = CopsPrisonBeamMaterial();
                if (beam) beam.shadowCastingMode = ShadowCastingMode.Off;
                aims[i].SetParent(searchlights[i], true);
                var light = new GameObject("Spot").AddComponent<Light>();
                light.transform.SetParent(searchlights[i], false);
                light.transform.SetPositionAndRotation(searchlights[i].position, Quaternion.LookRotation(aims[i].position - searchlights[i].position, Vector3.up));
                light.type = LightType.Spot;
                light.color = new Color(1f, 0.95f, 0.8f);
                light.spotAngle = 19f;
                light.innerSpotAngle = 11f;
                light.range = 70f;
                light.intensity = 420f;
                light.shadows = LightShadows.None;
            }
            var bobbers = FindAllPrefixed(root, "MOV_CopsPrisonBoat_").Concat(FindAllPrefixed(root, "MOV_CopsPrisonBuoy_")).ToArray();
            var centre = FindPrefixed(root, "MK_PATROL_C");
            var axisA = FindPrefixed(root, "MK_PATROL_A");
            var axisB = FindPrefixed(root, "MK_PATROL_B");
            var bow = FindPrefixed(root, "MK_PATROL_BOW");
            var patrol = FindPrefixed(root, "MOV_CopsPrisonPatrol");
            var horn = FindPrefixed(root, "MK_FOGHORN");
            var hornLamp = FindPrefixed(root, "MOV_CopsPrisonHornLamp");
            if (hornLamp && hornLamp.TryGetComponent(out Renderer hornLampRenderer))
            {
                hornLampRenderer.sharedMaterial = CopsPrisonGlowMaterial();
                hornLampRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            var rig = rootObject.AddComponent<CopsPrisonRig>();
            rig.Configure(searchlights, bobbers, FindAllPrefixed(root, "MOV_CopsPrisonGulls_"), FindPrefixed(root, "MOV_CopsPrisonFoam"),
                FindPrefixed(root, "MOV_CopsPrisonFlag"), patrol,
                centre ? centre.position : Vector3.zero,
                centre && axisA ? axisA.position - centre.position : Vector3.zero,
                centre && axisB ? axisB.position - centre.position : Vector3.zero,
                bow && patrol ? Vector3.ProjectOnPlane(bow.position - patrol.position, Vector3.up) : Vector3.zero,
                hornLamp ? hornLamp.GetComponent<Renderer>() : null, horn);
            EditorUtility.SetDirty(rig);

            // ---- a few warm lamps in the grey: the wall lamps, the wharves, the causeway, inside the boathouse
            foreach (var lamp in FindAllPrefixed(root, "MK_LAMP_"))
            {
                var light = new GameObject("Lamp").AddComponent<Light>();
                light.transform.SetParent(lamp, false);
                light.transform.position = lamp.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.78f, 0.5f);
                light.range = 18f;
                light.intensity = lamp.name.StartsWith("MK_LAMP_B") ? 26f : 40f;
                light.shadows = LightShadows.None;
            }

            // The floor of the world: a big trigger far under the bay.
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = CopsPrisonOrigin + Vector3.down * 30f;
            kill.layer = 2; // Ignore Raycast
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(1400f, 10f, 1400f);

            // ---- a grey morning: a weak high sun through the overcast, fog the sky's own colour so the bay ends in it
            var fog = new Color(0.66f, 0.71f, 0.74f);
            rootObject.AddComponent<DriftAtmosphere>().Within(900f).ClearToSky().Configure(new Vector3(38f, 72f, 0f), new Color(0.86f, 0.9f, 0.95f), 0.75f,
                fog, 0.0072f, fog,
                new Color(0.62f, 0.68f, 0.74f), new Color(0.58f, 0.62f, 0.64f), new Color(0.36f, 0.4f, 0.42f), 1f);

            // ---- the markers into the Playground's mode, the bags and zones into its LootState (Map_City's links)
            var cops = FindAllPrefixed(root, "MK_SPAWN_COP_");
            var robbers = FindAllPrefixed(root, "MK_SPAWN_ROBBER_");
            var respawns = FindAllPrefixed(root, "MK_RESPAWN_");
            var mixed = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                if (i < cops.Length) mixed.Add(cops[i]);
                if (i < robbers.Length) mixed.Add(robbers[i]);
            }
            string modeType = $"{typeof(CopsAndRobbersMode).FullName}, {typeof(CopsAndRobbersMode).Assembly.GetName().Name}";
            string lootType = $"{typeof(LootState).FullName}, {typeof(LootState).Assembly.GetName().Name}";
            MapLinks.Link Link(string type, string field, Object[] values) =>
                new() { target = "GameSystems", component = type, field = field, array = true, values = values };
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                Link(lootType, "loot", lootObjects),
                Link(lootType, "dropZones", zoneObjects.ToArray<Object>()),
                Link(modeType, "spawnPoints", mixed.ToArray()),
                Link(modeType, "copSpawns", cops),
                Link(modeType, "robberSpawns", robbers),
                Link(modeType, "lootPoints", lootMarks),
                Link(modeType, "dropZones", zones.ToArray<Object>()),
                Link(modeType, "respawnPoints", respawns),
            });
            EditorUtility.SetDirty(links);

            SaveWithNetworkIds(scene, CopsPrisonScenePath);
            Debug.Log($"[CarParty] {CopsPrisonScene} (Hapishane Adası) built from {CopsPrisonModel}: {cops.Length} cop / {robbers.Length} robber starts, " +
                      $"{lootMarks.Length} loot, {zones.Count} drop-offs, {respawns.Length} respawns, {searchlights.Length} searchlights.");
        }

        // Self-lit lamps and windows-in-the-fog; the sea a little glossy.
        static void CopsPrisonMaterials(Transform root)
        {
            var glow = CopsPrisonGlowMaterial();
            var sea = CopsPrisonSeaMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("GLOW_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("WATER_"))
                {
                    r.sharedMaterial = sea;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("MOV_CopsPrisonFoam")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Material CopsPrisonPaletteMaterial(string file, string shader)
        {
            string path = $"{Root}/Art/Arenas/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find(shader);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            return m;
        }

        static Material CopsPrisonGlowMaterial()
        {
            var m = CopsPrisonPaletteMaterial("Palette_Glow_Prison", "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_EmissionColor", Color.white * 2.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CopsPrisonSeaMaterial()
        {
            var m = CopsPrisonPaletteMaterial("CopsPrison_Sea", "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.72f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // The searchlight's shaft: see-through, unlit, both sides (the camera may stand in it), no depth written.
        static Material CopsPrisonBeamMaterial()
        {
            var m = CopsPrisonPaletteMaterial("CopsPrison_Beam", "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.13f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
