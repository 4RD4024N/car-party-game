using System.IO;
using System.Linq;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The race tracks off the countryside: desert and airport in the drift maps' own materials and kit, and the marina's second
    /// track. What RaceModeTracks needs per track: land and bands, the parts beside the generator, the look, what stands round it.
    /// </summary>
    public static partial class RaceBiomes
    {
        const string Biomes = "Assets/_Game/TrackGen/Biomes/", Drift = "Assets/_Game/TrackGen/Materials/Drift/M_Drift_", Race = "Assets/_Game/TrackGen/Materials/Race/M_Race_";
        const string DesertBiome = "Assets/_Game/CombatGen/Themes/Military/Biome_Military.asset", DunesBiome = Biomes + "Biome_Dunes.asset";
        const string AirportBiome = Biomes + "Biome_Airport.asset", MarinaScene = "Assets/_Game/Scenes/Maps/Map_Race_Marina.unity";

        public static bool IsDesert(string key) => key.StartsWith("Desert");
        public static bool IsAirport(string key) => key.StartsWith("Airport");
        /// <summary>A track whose look is set here, not by <see cref="RaceLook"/>.</summary>
        public static bool Covers(string key) => IsDesert(key) || IsAirport(key) || key == "MarinaCoast";

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) Debug.LogError($"[RaceBiomes] no {path}.");
            return asset;
        }

        // ---- the definition

        /// <summary>Land, bands, biome and circuit; the preset's own seed, amplitude, scale and rock slope are in already.</summary>
        public static void Configure(TrackDefinition d, string key)
        {
            var t = d.terrain;
            d.bands ??= new TrackBandSettings();
            d.trackside ??= new TracksideSettings();
            d.barriers ??= new TrackBarrierSettings();
            if (key == "MarinaCoast")
            {
                GulfNightKit.ApplyTrackSettings(d);
                // the sea along the lap's far side, close by the road
                t.coastHeading = 262f;
                t.coastStart = 0.3f;
                // stands at the tight bends only: round every one of them they hide the sea and cost the most
                d.trackside.grandstandBelowSpeed = 20f;
                return;
            }
            t.resolution = HeightmapResolution._1025;
            if (IsDesert(key))
            {
                GulfNightKit.ApplyCircuit(d);
                d.circuit = TrackKitBuilder.DesertCircuit();
                d.biome = key == "DesertDunes" ? Dunes() : Load<TrackBiome>(DesertBiome);
                t.erosion = key == "DesertDunes" ? 0f : 0.3f;
                t.heightOffset = 1.5f;
                t.platform = 5f;
                t.blend = 55f;
                t.maxSlope = 0.5f;
                t.dirtAroundBarrier = 2.4f;
                return;
            }
            d.biome = Load<TrackBiome>(AirportBiome);
            d.circuit = null; // the biome has a venue of its own: masts, stands, town
            d.pit ??= new TrackPitSettings();
            d.pit.enabled = true;
            t.margin = 380f;
            t.octaves = 3;
            t.heightOffset = 3f;
            t.erosion = 0f;
            t.platform = 5f;
            t.blend = 48f;
            t.maxSlope = 0.45f;
            t.dirtAroundBarrier = 0.8f;
            // paved to the barriers, as an airfield is; in the hangar and between a hairpin's legs there is no room for more
                        d.bands.grassWidth = 0f;
            d.bands.pavedApron = 2f;
            d.bands.runoffMin = 3.2f;
            d.bands.runoffMax = key == "AirportHangar" ? 8f : 14f;
            d.bands.runoffPerSpeedSquared = key == "AirportHangar" ? 0.004f : 0.008f;
            d.bands.asphaltRunoffAboveSpeed = 0f;
            d.bands.barrierGap = 0.1f; // no grass showing at the foot of the walls
            d.barriers.tyreWallMinRunoff = 3.4f;
            d.trackside.grandstandBelowSpeed = 28f;
            t.flatZones = Field(key).slabs.Select(s => AirfieldGround.Zone(s, 16f)).ToList();
        }

        /// <summary>The open sand: straw and scrub in tufts, palms in a few groves, no cactus and hardly a stone.</summary>
        static TrackBiome Dunes()
        {
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(DunesBiome);
            if (biome) return biome;
            AssetDatabase.CopyAsset(DesertBiome, DunesBiome);
            biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(DunesBiome);
            biome.scatter.RemoveAll(r => r.name.StartsWith("Saguaro") || r.name.StartsWith("Boulder"));
            foreach (var rule in biome.scatter)
            {
                rule.density *= 0.45f;
                rule.maxSlope = Mathf.Min(rule.maxSlope, 16f);
            }
            foreach (var palm in Load<TrackBiome>(GulfNightKit.BiomePath).scatter.Where(r => r.name.StartsWith("Palm")).Reverse())
            {
                var rule = JsonUtility.FromJson<ScatterRule>(JsonUtility.ToJson(palm));
                rule.prefab = palm.prefab;
                rule.minBeyondBarrier = 6f;
                rule.maxSlope = 14f;
                rule.patchiness = 0.68f;
                rule.patchScale = 95f;
                biome.scatter.Insert(0, rule);
            }
            EditorUtility.SetDirty(biome);
            return biome;
        }

        // ---- the generator's own

        /// <summary>The parts beside the generator and its materials.</summary>
        public static void Apply(TrackGenerator generator, string key)
        {
            var go = generator.gameObject;
            if (key == "MarinaCoast") LikeTheMarina(generator);
            else if (IsDesert(key)) Desert(generator, go, key == "DesertDunes");
            else if (IsAirport(key)) Airport(generator, go, key);
            EditorUtility.SetDirty(generator);
        }

        static C Part<C>(GameObject go) where C : Component => go.TryGetComponent(out C part) ? part : go.AddComponent<C>();

        static void Desert(TrackGenerator generator, GameObject go, bool dunes)
        {
            if (dunes) Part<DuneShaper>(go).Set(5, 22f, 105f, 62f);
            else Part<MesaShaper>(go).Set(9, 17f, 20f, 40f, 135f, new Vector2(0.42f, 0.74f));
            Sand(go);

            var land = dunes ? Make("DesertDunes_Terrain", Drift + "Desert_Land.mat", m =>
            {
                Set(m, "_GrassLush", "E3B878");
                Set(m, "_GrassDry", "EDCB90");
                Set(m, "_GrassDark", "CF9C5E");
                Set(m, "_DirtColor", "CB9A60");
                Set(m, "_RockColor", "D09B62");
                Set(m, "_RockDark", "A97347");
                m.SetFloat("_Strata", 0.15f);
            }) : Load<Material>(Drift + "Desert_Land.mat");
            foreach (var band in new[] { BandType.Asphalt, BandType.EdgeLine, BandType.Kerb, BandType.Runoff })
                generator.SetBandMaterial(band, Load<Material>($"{Drift}Desert_{band}.mat"));
            generator.SetBandMaterial(BandType.Grass, land);
            generator.SetBandMaterial(BandType.Gravel, Make("Desert_Gravel", Race + "Meadow_Gravel.mat", m =>
            {
                foreach (string name in new[] { "_GrassLush", "_GrassDry", "_GrassDark", "_DirtColor", "_RockColor", "_RockDark" }) m.SetColor(name, land.GetColor(name));
                m.SetFloat("_Flowers", 0f);
                Set(m, "_GravelColor", "D9BE93");
                Set(m, "_GravelDark", "A98659");
            }));
            generator.TerrainMaterial = land;
            generator.SetBarrierMaterial(BarrierType.Armco, Load<Material>(Race + "ArmcoSteel.mat"));
            generator.SetBarrierMaterial(BarrierType.Concrete, Load<Material>(Drift + "Desert_Concrete.mat"));
            generator.GrassTufts = GrassKit.For(dunes ? "Race_Dunes" : "Race_Desert", land, new Color(0.8f, 0.67f, 0.33f, 0.9f));
            generator.Dressing = TracksideKit.For(dunes ? "Race_DesertDunes" : "Race_DesertCanyon");
        }

        /// <summary>The land beyond the kerbs drives as sand.</summary>
        static void Sand(GameObject go)
        {
            var ground = DriveSurfaceRegistryAsset("Sand");
            var so = new SerializedObject(go.GetComponent<TrackDriveSurfaces>());
            so.FindProperty("grass").objectReferenceValue = ground;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Object DriveSurfaceRegistryAsset(string name)
        {
            var registry = CarParty.Surfaces.DriveSurfaceRegistry.Instance;
            var ground = registry ? registry.Find(name) : null;
            if (!ground) Debug.LogError($"[RaceBiomes] no {name} drive surface.");
            return ground;
        }

        /// <summary>Everything the first marina's generator wears, but its definition.</summary>
        static void LikeTheMarina(TrackGenerator generator)
        {
            var scene = SceneManager.GetSceneByPath(MarinaScene);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(MarinaScene, OpenSceneMode.Additive);
            var marina = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TrackGenerator>(true)).First(g => g);
            var from = new SerializedObject(marina);
            var to = new SerializedObject(generator);
            var p = from.GetIterator();
            for (bool enter = true; p.NextVisible(enter); enter = false)
                if (p.name is not ("m_Script" or "definition")) to.CopyFromSerializedProperty(p);
            to.ApplyModifiedPropertiesWithoutUndo();
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        static Material Make(string name, string source, System.Action<Material> set)
        {
            string path = $"{Race}{name}.mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made) return made;
            made = new Material(Load<Material>(source)) { name = Path.GetFileNameWithoutExtension(path) };
            set(made);
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        static void Set(Material m, string property, string hex)
        {
            if (m.HasProperty(property) && ColorUtility.TryParseHtmlString("#" + hex, out var colour)) m.SetColor(property, colour);
        }
    }
}
