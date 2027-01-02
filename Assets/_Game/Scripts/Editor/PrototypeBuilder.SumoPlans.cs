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
        const int SumoPlanVersion = 2;
        const string SumoPlanFolder = Root + "/Art/Arenas/Sumo";
        const string SumoPlanLists = "ArtSource/Maps/SumoPlans";
        const string SumoPlanStampPrefix = "SumoPlan #";
        const float SumoLandReach = 290f; // m round the middle: the map's own light

        [Serializable] class SumoBuilt { public float[] starts; public SumoBuiltProp[] props; public SumoBuiltSpin spin; public SumoBuiltRun run; public SumoBuiltJets jets; public SumoBuiltTraffic traffic; public float[] lights; public SumoBuiltLook[] looks; }

        /// <summary>Parts of this kind wear a material of the project (its path under _Game): the track kit's wire mesh, its crowd.</summary>
        [Serializable] class SumoBuiltLook { public string kind, path; }

        /// <summary>lanes: axis (0 x, 1 z), the street's middle across it, from, to: four numbers each. CARS_ parts are the cars, nose to +z.</summary>
        [Serializable] class SumoBuiltTraffic { public float ground, block, lane; public float[] lanes; }
        [Serializable] class SumoBuiltSpin { public float x, y, z, speed; public float[] axis; }

        /// <summary>What goes across (RUN_ parts, drawn from their nose at the origin): where the nose is at the strike, its way, and its boxes as six numbers each.</summary>
        [Serializable] class SumoBuiltRun { public float x, y, z, yaw, speed, push, lead, lane, length, width; public float[] boxes; }

        /// <summary>zones: x y z, yaw, width height depth, push x y z, ten numbers each. JET_n_ parts show zone n, GATE_n_ parts let it out.</summary>
        [Serializable] class SumoBuiltJets { public bool water; public float run, lasts, lift; public int few; public float[] zones; }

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
            public float clarity = 1.4f, ripple = 0.22f, foam = 0.12f, wave;
            public float wet, runs = 0.55f; // standing water on its floors, rain runs down its walls
            public float rim = 1f;          // the sky's light round the outline of its rock: dark stone in a crater wears little of it
        }

        static Color Hue(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <summary>Apart from each other: a check that loads every map at once finds each one's floor alone.</summary>
        static Vector3 SumoPlanOrigin(int i) => new(-2400f + 2200f * (i % 3), 300f, 5900f + 2200f * (i / 3));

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

            var looks = (list.looks ?? Array.Empty<SumoBuiltLook>()).ToDictionary(l => l.kind, l => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/{l.path}.mat"));
            foreach (var (kind, look) in looks)
                if (!look) Debug.LogError($"[CarParty] {plan.id}: no material for {kind}");
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                DressSumoPart(plan, r, looks.TryGetValue(r.name.Substring(r.name.IndexOf("__", StringComparison.Ordinal) + 2), out var own) ? own : null);
            SpinSumoParts(root.transform, list.spin);
            SetUpSumoCrane(root.transform);
            SetUpSumoRunner(root.transform, list.run);
            SetUpSumoPlates(root.transform);
            SetUpSumoJets(root.transform, list.jets);
            SetUpSumoTraffic(root.transform, list.traffic);
            LightSumoPlan(root.transform, list.lights);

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

        static void DressSumoPart(SumoPlan plan, MeshRenderer r, Material own = null)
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
            if (part.StartsWith("PLATE_") && !part.EndsWith("_crust")) // the crust is drawn on a plate, not driven on
            {
                AddMeshCollider(go);
                DriveSurfaceTag.Set(go, AssetDatabase.LoadAssetAtPath<DriveSurface>($"{Root}/Resources/DriveSurfaces/Stone.asset"));
            }
            r.sharedMaterial = own ? own : SumoPlanMaterial(kind, plan);
            if (kind.StartsWith("Flow") || kind.StartsWith("Plume") || kind.StartsWith("Fire") || kind.StartsWith("Lava")) r.shadowCastingMode = ShadowCastingMode.Off;
            if (part.StartsWith("DECO_land") || part.StartsWith("FLOOR_")) r.shadowCastingMode = ShadowCastingMode.Off;
            if (part.StartsWith("DECO_city") || part.StartsWith("DECO_ceiling") || part.StartsWith("DECO_fans") || part.StartsWith("DECO_paint") || part.StartsWith("DECO_lines") || part.StartsWith("DECO_wear") || part.StartsWith("DECO_lit")) r.shadowCastingMode = ShadowCastingMode.Off;
            if (!new[] { "SPIN_", "JIB_", "HOOK_", "CABLE_", "RUN_", "PLATE_", "JET_", "GATE_", "CARS_", "HUB_" }.Any(part.StartsWith)) MakeStatic(go);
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

        /// <summary>JIB_, HOOK_ and CABLE_ parts are a tower crane over the middle of the map: what slews, what hangs from it, and a metre of its rope.</summary>
        static void SetUpSumoCrane(Transform root)
        {
            Transform jib = GatherSumoParts(root, "JIB_"), load = GatherSumoParts(root, "HOOK_"), rope = GatherSumoParts(root, "CABLE_");
            if (!jib || !load || !rope) return;
            var box = load.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(2.1f, 1.6f, 7.5f);
            CarriedSumoBody(load);
            var beacon = load.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.StartsWith("HOOK_beacon"));
            root.gameObject.AddComponent<SumoCrane>().Configure(jib, load, rope, beacon, 15f, 31.6f);
        }

        /// <summary>The parts of one prefix under a hub of their own at the map's middle; null when there are none.</summary>
        static Transform GatherSumoParts(Transform root, string prefix)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith(prefix)).Select(r => r.transform).ToArray();
            if (parts.Length == 0) return null;
            var hub = new GameObject("Moves " + prefix.Trim('_').ToLowerInvariant()).transform;
            hub.SetParent(root, false);
            foreach (var part in parts) part.SetParent(hub, false);
            return hub;
        }

        static Rigidbody CarriedSumoBody(Transform hub)
        {
            var body = hub.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        static void SetUpSumoRunner(Transform root, SumoBuiltRun run)
        {
            var hub = GatherSumoParts(root, "RUN_");
            if (!hub || run?.boxes is not { Length: > 0 }) return;
            for (int i = 0; i + 5 < run.boxes.Length; i += 6)
            {
                var box = hub.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(run.boxes[i], run.boxes[i + 1], run.boxes[i + 2]);
                box.size = new Vector3(run.boxes[i + 3], run.boxes[i + 4], run.boxes[i + 5]);
            }
            var plumes = hub.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("RUN_plume")).ToArray();
            var lamps = root.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("DECO_alarm")).ToArray();
            root.gameObject.AddComponent<SumoRunner>().Configure(CarriedSumoBody(hub), plumes, lamps, new Vector3(run.x, run.y, run.z), Quaternion.Euler(0f, run.yaw, 0f),
                run.speed, run.push, run.lead, run.lane, run.length, run.width);
        }

        static void SetUpSumoPlates(Transform root)
        {
            var hubs = new List<Rigidbody>();
            var looks = new List<Renderer>();
            for (int i = 0; GatherSumoParts(root, $"PLATE_{i}_") is { } hub; i++)
            {
                hubs.Add(CarriedSumoBody(hub));
                looks.Add(hub.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("_top")));
            }
            if (hubs.Count > 0) root.gameObject.AddComponent<SumoPlates>().Configure(hubs.ToArray(), looks.ToArray());
        }

        static void SetUpSumoJets(Transform root, SumoBuiltJets jets)
        {
            if (jets?.zones is not { Length: > 0 }) return;
            var zones = new SumoJets.Zone[jets.zones.Length / 10];
            for (int i = 0; i < zones.Length; i++)
            {
                float N(int k) => jets.zones[i * 10 + k];
                var shows = GatherSumoParts(root, $"JET_{i}_");
                zones[i] = new SumoJets.Zone
                {
                    middle = new Vector3(N(0), N(1), N(2)), yaw = N(3), size = new Vector3(N(4), N(5), N(6)), push = new Vector3(N(7), N(8), N(9)),
                    shows = shows ? shows.GetComponentsInChildren<Renderer>() : Array.Empty<Renderer>(), gate = GatherSumoParts(root, $"GATE_{i}_"),
                };
                foreach (var show in zones[i].shows) show.enabled = false;
            }
            root.gameObject.AddComponent<SumoJets>().Configure(zones, jets.water, jets.run, jets.lasts, jets.lift, jets.few);
        }

        static void SetUpSumoTraffic(Transform root, SumoBuiltTraffic traffic)
        {
            if (traffic?.lanes is not { Length: > 0 }) return;
            var parts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("CARS_")).ToArray();
            if (parts.Length == 0) return;
            foreach (var r in parts)
                if (!r.sharedMaterial.enableInstancing)
                {
                    r.sharedMaterial.enableInstancing = true;
                    EditorUtility.SetDirty(r.sharedMaterial);
                }
            var bodies = parts.Where(r => r.name.StartsWith("CARS_body")).ToArray();
            var rest = parts.Except(bodies).ToArray();
            Mesh[] Meshes(MeshRenderer[] of) => of.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Material[] Looks(MeshRenderer[] of) => of.Select(r => r.sharedMaterial).ToArray();
            root.gameObject.AddComponent<SumoTraffic>().Configure(Meshes(bodies), Looks(bodies), Meshes(rest), Looks(rest),
                root.worldToLocalMatrix * parts[0].transform.localToWorldMatrix, traffic.lanes, traffic.ground, traffic.block, traffic.lane);
            foreach (var r in parts) Object.DestroyImmediate(r.gameObject);
        }

        /// <summary>Lamps: x y z, pitch, yaw, spot angle (0: all round), r g b, intensity, range: eleven numbers each.</summary>
        static void LightSumoPlan(Transform root, float[] lights)
        {
            for (int i = 0; lights != null && i + 10 < lights.Length; i += 11)
            {
                var light = new GameObject("Lamp").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.SetLocalPositionAndRotation(new Vector3(lights[i], lights[i + 1], lights[i + 2]), Quaternion.Euler(lights[i + 3], lights[i + 4], 0f));
                light.type = lights[i + 5] > 0f ? LightType.Spot : LightType.Point;
                light.spotAngle = Mathf.Max(1f, lights[i + 5]);
                light.innerSpotAngle = light.spotAngle * 0.55f;
                light.color = new Color(lights[i + 6], lights[i + 7], lights[i + 8]);
                light.intensity = lights[i + 9];
                light.range = lights[i + 10];
                light.shadows = LightShadows.None;
            }
        }

        static Material SumoShaderMaterial(string kind, string shader, Action<Material> set)
        {
            string path = $"{SumoPlanFolder}/Materials/Sumo_{kind}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory($"{SumoPlanFolder}/Materials");
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = Shader.Find(shader);
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        // the football volcano map is gone; its two lava materials stay as what these are copied from
        static Material SumoLava(string kind, string from, Action<Material> set) => SumoShaderMaterial(kind, "CarParty/Football Lava", m =>
        {
            m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Arenas/FootballMat/FootballLava_{from}.mat"));
            set(m);
        });

        /// <summary>One material for a kind of ground or stuff in one colour, shared by the maps: Turf_8a8f5a, Wood_7d6248, Glow_ffd9a0. A third
        /// word is what the map makes of it: Screed_979b9e_wet, Basalt_3a3436_hot.</summary>
        static Material SumoPlanMaterial(string kind, SumoPlan plan)
        {
            switch (kind.Split('_')[0])
            {
                case "Lava": return SumoLava(kind, "Lake", m => { m.SetFloat("_Tile", 44f); m.SetFloat("_Glow", 3.4f); m.SetFloat("_Heat", 0.44f); });
                case "LavaFall": return SumoLava(kind, "Fall", m => m.SetFloat("_Glow", 3.6f));
                case "Plume": return SumoShaderMaterial(kind, "CarParty/Fx Jet", m => m.SetColor("_Color", Hue(kind.Split('_')[1]) * 1.7f));
                // the dark inside something: the haze doesn't lighten it
                case "Void": return SumoShaderMaterial(kind, "Unlit/Color", m => m.SetColor("_Color", Hue(kind.Split('_')[1])));
                // rubber, oil, drains: laid over the floor as a multiply, each piece says which (SumoDetail.decal)
                case "Wear": return SumoShaderMaterial(kind, "CarParty/Park Wear", m => m.SetFloat("_Far", 120f));
                case "Fire": return SumoShaderMaterial(kind, "CarParty/Sumo Fire", _ => { });
                case "Flow":
                    return SumoShaderMaterial(kind, "CarParty/Sumo Flow", m =>
                    {
                        m.SetColor("_BaseColor", Hue(kind.Split('_')[1]));
                        m.SetTexture("_FoamNoise", AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Resources/MapLook/MapWaterTemplate.mat").GetTexture("_FoamNoise"));
                        m.SetFloat("_White", kind.EndsWith("white") ? 0.8f : 0.6f);
                        m.SetFloat("_Width", kind.EndsWith("side") ? 7f : kind.EndsWith("wake") ? 42f : 0f);
                        m.SetFloat("_Fade", kind.EndsWith("wake") ? 300f : 0f);
                        // a flood stands this deep behind its head
                        m.SetFloat("_Deep", kind.EndsWith("flood") ? 1.7f : 0f);
                        if (kind.EndsWith("flood")) m.SetFloat("_White", 0.62f);
                    });
            }
            // the city's walls: the shared ones, windows drawn by their shader
            if (kind.StartsWith("Facade")) return AssetDatabase.LoadAssetAtPath<Material>($"{Root}/TrackGen/Biomes/GulfNight/Materials/GV_{kind}.mat");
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
            if (part[0] == "Glow") m.SetColor("_EmissionColor", Hue(part[1]) * (part.Length <= 2 ? 0.3f : part[1].StartsWith("fff") || part[1].StartsWith("ffd") || part[1].StartsWith("ffe") ? 2.4f : 1.15f));
            string extra = part.Length > 2 ? part[2] : "";
            m.SetFloat("_Wet", extra == "wet" ? 0.75f : extra == "damp" ? 0.4f : 0f);
            m.SetColor("_Heat", extra == "hot" ? new Color(2.2f, 0.32f, 0.02f, 0.1f) : extra == "warm" ? new Color(1.1f, 0.2f, 0.02f, 0f) : Color.clear);
            m.SetFloat("_Runs", extra == "runs" ? plan.runs : 0f);
            if (part[0] is "Rock" or "Basalt" or "Strata") m.SetFloat("_Rim", plan.rim);
            if (extra is "leaf" or "dim") m.SetFloat("_Rim", 0.12f);   // a pale outline makes stone of foliage, and plaster of stone by night
            var under = extra.StartsWith("worn") ? Hue(extra.Substring(4)) : Color.clear;
            m.SetColor("_Worn", new Color(under.r, under.g, under.b, under.a * 0.6f));
            bool land = extra.StartsWith("cap");
            var cap = land ? Hue(extra.Substring(3)) : Color.clear;
            m.SetColor("_Cap", new Color(cap.r, cap.g, cap.b, land ? 0.8f : 0f));
            if (land) m.SetFloat("_GroundAmount", 0.55f);
            if (paint is MapPaint.Kind.Deck or MapPaint.Kind.Plate or MapPaint.Kind.Screed) m.SetFloat("_GroundDrift", 0.4f);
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
            if (plan.wave > 0f)
            {
                m.SetFloat("_WaveHeight", plan.wave);
                m.SetFloat("_WaveLength", 46f);
                m.SetFloat("_CrestFoam", 0.5f);
                m.SetFloat("_RippleSize", 11f);
            }
            m.SetFloat("_Reflection", plan.wave > 0f ? 0.28f : 0.5f);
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
                // trees across a gorge are small on the screen and still what makes it a slope
                if (new Vector2(p.x, p.z).magnitude > 55f)
                    foreach (var group in go.GetComponentsInChildren<LODGroup>())
                    {
                        var steps = group.GetLODs();
                        for (int i = 0; i < steps.Length; i++) steps[i].screenRelativeTransitionHeight = i == steps.Length - 1 ? 0.004f : Mathf.Max(0.35f - 0.1f * i, steps[i].screenRelativeTransitionHeight);
                        group.SetLODs(steps);
                    }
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
