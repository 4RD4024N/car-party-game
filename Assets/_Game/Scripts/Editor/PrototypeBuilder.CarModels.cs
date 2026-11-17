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
        /// <summary>
        /// Realistic replacements: RealCars/{file}/{file}.fbx stands in for the Kenney model of the same name, with its
        /// own PBR materials (CarPaint is painted) and its lamps under its own LampRig node.
        /// </summary>
        const string RealCarsPath = Root + "/Art/RealCars";
        const float MaxBodyLength = 3.8f;
        const float MaxBodyWidth = 2.0f; // the collider is 1.8 wide
        /// <summary>
        /// Wheel bottom in car space with the car at rest on the ground: anchor 0.45 - the wheel centre's rest drop
        /// 0.29 (SimCarProfile.wheelCenterBelowAnchor) - radius 0.35. The model sits as modelled with the car standing;
        /// the suspension moves the wheels from there.
        /// </summary>
        const float WheelRestBottom = -0.19f;
        /// <summary>Wheel anchors' height (WheelSetup) and the wheel centre's rest drop below them (SimCarProfile).</summary>
        const float AnchorHeight = 0.45f;
        const float WheelCenterBelowAnchor = 0.29f;
        /// <summary>A realistic model keeps its size, unless it is longer than this (then it is scaled down to it).</summary>
        const float MaxRealCarLength = 6f;
        /// <summary>The shared car's hull (CreateCarObject): a slab between these heights, 0.1 m inside the body all round.</summary>
        const float HullBottom = 0.3f, HullTop = 1.0f, HullInset = 0.1f;

        static readonly (string file, string name)[] CarModels =
        {
            ("sedan", "Sedan"), ("sedan-sports", "Spor Sedan"), ("hatchback-sports", "Hatchback"), ("race", "Formula"),
            ("race-future", "Fütüristik"), ("suv", "SUV"), ("truck", "Kamyonet"), ("van", "Van"),
            // Realistic models of their own (no Kenney model of the name): new slots, after the others so the saved
            // choices of the slots before them stay as they were.
            ("fiat-126p-mavi", "Serçe Mavi"),
            // The night hunt's creature: only that mode hands it out (not in the garage).
            ("creature", "Yaratık"),
            // The muscle car.
            ("dodge-charger-1969", "Charger"),
            ("mercedes-w124", "Mercedes W124"),
            ("lada-niva", "Niva"),
            ("lamborghini-countach", "Countach"),
            ("lancia-delta-integrale", "Delta Integrale"),
            ("mitsubishi-l300", "L300"),
        };

        /// <summary>
        /// Every car in the library: the list above, then any realistic model dropped in Art/RealCars/{name}/{name}.fbx
        /// that the list does not name - in by itself, named after its folder ("fiat-126p-mavi" → "Fiat 126p Mavi"),
        /// driving as <see cref="TuningFor"/> says for its name (the base car's handling when it says nothing).
        /// Found ones follow in their folders' order.
        /// </summary>
        static List<(string file, string name)> AllCarModels()
        {
            var all = CarModels.ToList();
            if (!AssetDatabase.IsValidFolder(RealCarsPath)) return all;
            foreach (string folder in AssetDatabase.GetSubFolders(RealCarsPath).OrderBy(f => f, System.StringComparer.Ordinal))
            {
                string file = System.IO.Path.GetFileName(folder);
                if (all.Any(m => m.file == file) || !AssetImporter.GetAtPath($"{folder}/{file}.fbx")) continue;
                all.Add((file, DisplayNameOf(file)));
            }
            return all;
        }

        static string DisplayNameOf(string file) => string.Join(" ", file.Split('-', '_')
            .Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

        /// <summary>The library no longer matches Art/RealCars: a model in a folder that it lacks, or one it holds gone.</summary>
        static bool CarLibraryOutOfDate()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) return false;
            var held = Enumerable.Range(0, library.Count).Select(i => library[i].model).ToList();
            if (held.Any(m => !m)) return true;
            var names = held.Select(m => m.name).ToHashSet();
            return ImportedCarsOutOfDate(library) || AllCarModels().Any(m => !names.Contains(m.file)
                && (AssetImporter.GetAtPath($"{RealCarsPath}/{m.file}/{m.file}.fbx") || AssetImporter.GetAtPath($"{CarKitPath}/Models/{m.file}.fbx")));
        }

        /// <summary>Models players can't pick: a mode gives them out (see CarModelLibrary.Entry.selectable).</summary>
        static readonly HashSet<string> ModeOnlyModels = new() { "creature" };

        /// <summary>
        /// A realistic model not drawn to the game's naming (RealCars' export_realcar.py): its wheel nodes (any order:
        /// they are sorted by where they are), its paint material, and where its lamps are - whole nodes, or the
        /// triangles of a lens material - from which a LampRig is built beside it (see <see cref="BuildLampRig"/>).
        /// </summary>
        class ForeignCar
        {
            public string[] wheels;
            public string paint;
            public (string lamp, string node, string material)[] lamps;
        }

        // None at the moment: every realistic car is drawn to the spec. An entry looks like
        //   ["<file>"] = new ForeignCar { wheels = new[] { "<4 wheel nodes>" }, paint = "<paint material>",
        //       lamps = new (string, string, string)[] { ("Headlight", "<node>", null), ("Brake", null, "<lens material>"), ... } },
        // Lamp names: the side (_L / _R) is added by where each half sits. A lamp with no rear indicator of its own
        // blinks in its tail lamp (CarLights).
        static readonly Dictionary<string, ForeignCar> ForeignCars = new();

        /// <summary>How each model drives and sounds, relative to the base car (CarController's SimCarProfile).</summary>
        static CarTuning TuningFor(string file) => file switch
        {
            "sedan" => new CarTuning
            {
                summary = "Dengeli, önden çekişli; her işi görür.",
                powerScale = 0.89f, gripScale = 1f,
                frontDriveShare = 1f,
                gearCount = 5, shiftTime = 0.7f,
                antiRollScale = 1f, bodyRollPerG = 2.5f, bodyPitchPerG = 1.2f,
                engineSound = EngineSound.Standard,
            },
            "sedan-sports" => new CarTuning
            {
                summary = "Güçlü, arkadan itişli; gaza basınca kuyruk kayar.",
                powerScale = 1.24f, gripScale = 1.07f, steerScale = 1.05f, suspensionScale = 1.15f,
                centerOfMassOffset = -0.03f, frontDriveShare = 0f, topSpeedScale = 1.08f, handbrakeScale = 1.1f,
                downforceScale = 1.5f, gearCount = 6, shiftTime = 0.45f,
                antiRollScale = 1.3f, bodyRollPerG = 1.5f, bodyPitchPerG = 0.8f,
                engineSound = EngineSound.Sport, idlePitch = 0.85f, maxPitch = 2.6f, engineVolume = 1.05f,
            },
            "hatchback-sports" => new CarTuning
            {
                summary = "Hafif ve çevik, önden çekişli; keskin döner.",
                gripScale = 1.04f,
                massScale = 0.85f, powerScale = 1f, steerScale = 1.15f, suspensionScale = 1.1f,
                frontDriveShare = 1f, topSpeedScale = 0.97f, boostScale = 1.1f, handbrakeScale = 1.2f,
                gearCount = 5, shiftTime = 0.55f,
                antiRollScale = 1.1f, bodyRollPerG = 2.2f, bodyPitchPerG = 1f,
                engineSound = EngineSound.Buzzy, idlePitch = 0.95f, maxPitch = 2.7f, engineVolume = 0.95f,
            },
            "race" => new CarTuning
            {
                summary = "Yere yapışık ve en hızlısı; ama hafif, çarpınca uçar.",
                massScale = 0.75f, powerScale = 1.38f, gripScale = 1.19f, steerScale = 1.1f,
                suspensionScale = 1.4f, centerOfMassOffset = -0.08f, frontDriveShare = 0f, topSpeedScale = 1.15f,
                handbrakeScale = 0.8f, downforceScale = 4f, gearCount = 6, shiftTime = 0.25f,
                antiRollScale = 2.5f, bodyRollPerG = 0.3f, bodyPitchPerG = 0.2f,
                engineSound = EngineSound.V10, idlePitch = 0.9f, maxPitch = 3f, engineVolume = 1.05f,
            },
            "race-future" => new CarTuning
            {
                summary = "Elektrikli: anında tork ve en güçlü boost.",
                massScale = 0.9f, powerScale = 1.38f, gripScale = 1.09f, steerScale = 1.05f,
                suspensionScale = 1.2f, centerOfMassOffset = -0.05f, frontDriveShare = 0.5f, topSpeedScale = 1.1f,
                boostScale = 1.3f, downforceScale = 2.5f, gearCount = 1, shiftTime = 0f,
                antiRollScale = 1.5f, bodyRollPerG = 1f, bodyPitchPerG = 0.6f,
                engineSound = EngineSound.Electric, idlePitch = 0.6f, maxPitch = 2.4f, engineVolume = 0.9f,
            },
            "suv" => new CarTuning
            {
                summary = "Ağır ve güçlü V8; iter, zor itilir. Yumuşak, yatar.",
                massScale = 1.35f, powerScale = 1.26f, gripScale = 0.95f, steerScale = 0.92f,
                suspensionScale = 0.8f, centerOfMassOffset = 0.08f, frontDriveShare = 0.45f, topSpeedScale = 0.95f,
                boostScale = 0.95f, handbrakeScale = 0.9f, downforceScale = 0.5f, gearCount = 5, shiftTime = 0.9f,
                antiRollScale = 0.6f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.V8, idlePitch = 0.65f, maxPitch = 1.9f, engineVolume = 1.15f,
            },
            "truck" => new CarTuning
            {
                summary = "Arkadan itişli dizel kamyonet; ağır, drift sever.",
                massScale = 1.5f, powerScale = 1.09f, gripScale = 0.92f, steerScale = 0.9f,
                suspensionScale = 0.75f, centerOfMassOffset = 0.08f, frontDriveShare = 0f, topSpeedScale = 0.92f,
                boostScale = 0.9f, handbrakeScale = 1.3f, downforceScale = 0.5f, gearCount = 4, shiftTime = 1.05f,
                antiRollScale = 0.6f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.7f, maxPitch = 1.8f, engineVolume = 0.95f,
            },
            // fiat-126p-mavi: the blue 126p drawn to the RealCars spec (own names, CarPaint, LampRig). The little
            // rear-engined two-cylinder: light, slow and willing; it leans in bends and its tail steps out.
            "fiat-126p-mavi" => new CarTuning
            {
                summary = "Mavi Serçe: minicik, arkadan motorlu; hafif ve çevik. İtilince uçar.",
                massScale = 0.7f, powerScale = 0.55f, gripScale = 0.91f, steerScale = 1.15f,
                suspensionScale = 0.85f, centerOfMassOffset = 0.03f, frontDriveShare = 0f, topSpeedScale = 0.8f,
                boostScale = 1.2f, handbrakeScale = 1.25f, downforceScale = 0.4f, gearCount = 4, shiftTime = 0.8f,
                antiRollScale = 0.7f, bodyRollPerG = 4.5f, bodyPitchPerG = 2f,
                engineSound = EngineSound.Buzzy, idlePitch = 1.1f, maxPitch = 2.4f, engineVolume = 0.9f,
            },
            // The night hunt's creature: a heavy van-sized hunter with a quick start and a growling V8, made to catch
            // up with a hider who runs and to shove one aside that hides.
            "creature" => new CarTuning
            {
                summary = "Gece Avı'nın yaratığı: ağır, hızlı kalkışlı, homurdanan bir avcı.",
                massScale = 1.45f, powerScale = 1.32f, gripScale = 1f, steerScale = 1f,
                suspensionScale = 0.85f, centerOfMassOffset = 0.06f, frontDriveShare = 0.4f, topSpeedScale = 1f,
                boostScale = 1.05f, handbrakeScale = 1.1f, downforceScale = 0.6f, gearCount = 4, shiftTime = 0.8f,
                antiRollScale = 0.8f, bodyRollPerG = 3f, bodyPitchPerG = 1.6f,
                engineSound = EngineSound.V8, idlePitch = 0.55f, maxPitch = 1.7f, engineVolume = 1.2f,
            },
            // lamborghini-countach: the wedge with the rear wing, drawn to the RealCars spec. Mid-engined V12, rear
            // drive: very fast and grippy at speed, but wide and heavy-steering, and its tail bites under power.
            "lamborghini-countach" => new CarTuning
            {
                summary = "Ortadan motorlu V12, arkadan itişli; çok hızlı ve yere yapışık, ama gazda kuyruk kayar.",
                massScale = 1.05f, powerScale = 1.39f, gripScale = 1.06f, steerScale = 0.95f,
                suspensionScale = 1.3f, centerOfMassOffset = -0.06f, frontDriveShare = 0f, topSpeedScale = 1.12f,
                boostScale = 1f, handbrakeScale = 1.15f, downforceScale = 2f, gearCount = 5, shiftTime = 0.5f,
                antiRollScale = 1.8f, bodyRollPerG = 1f, bodyPitchPerG = 0.7f,
                engineSound = EngineSound.V10, idlePitch = 0.8f, maxPitch = 2.7f, engineVolume = 1.1f,
            },
            // lancia-delta-integrale: the flared rally hatch, drawn to the RealCars spec. Turbo four with permanent
            // four-wheel drive: light, grippy and quick off the line, short in the wheelbase so it turns in eagerly.
            "lancia-delta-integrale" => new CarTuning
            {
                summary = "Dört çeker ralli hatchback; hafif, yapışkan ve çevik. Virajda burnunu hemen kıvırır.",
                massScale = 0.9f, powerScale = 1.02f, gripScale = 1.04f, steerScale = 1.05f,
                suspensionScale = 1f, centerOfMassOffset = 0f, frontDriveShare = 0.45f, topSpeedScale = 1f,
                boostScale = 1.1f, handbrakeScale = 1.15f, downforceScale = 0.8f, gearCount = 5, shiftTime = 0.55f,
                antiRollScale = 1f, bodyRollPerG = 2.2f, bodyPitchPerG = 1.1f,
                engineSound = EngineSound.Standard, idlePitch = 0.75f, maxPitch = 2.3f, engineVolume = 1f,
            },
            // dodge-charger-1969: the muscle car, a slot of its own. Big-block V8 on the rear wheels: heavy and brutal in
            // a straight line, soft and lazy in bends, it lights up its tyres off the line and slides at a touch.
            "dodge-charger-1969" => new CarTuning
            {
                summary = "Muscle car: büyük V8, arkadan itişli. Düzlükte canavar, virajda yüzer; gaza basınca lastik yakar.",
                massScale = 1.25f, powerScale = 1.29f, gripScale = 0.95f, steerScale = 0.88f,
                suspensionScale = 0.85f, centerOfMassOffset = 0.04f, frontDriveShare = 0f, topSpeedScale = 1.1f,
                boostScale = 1.05f, handbrakeScale = 1.3f, downforceScale = 0.5f, gearCount = 3, shiftTime = 0.85f,
                antiRollScale = 0.75f, bodyRollPerG = 4f, bodyPitchPerG = 2.2f,
                engineSound = EngineSound.V8, idlePitch = 0.5f, maxPitch = 1.8f, engineVolume = 1.25f, engineDepth = 0.78f,
            },
            // mercedes-w124 (sedan's slot): the solid 80s saloon. Rear drive, a smooth six, heavy and planted; it
            // won't win a sprint but it shrugs off a shove.
            "mercedes-w124" => new CarTuning
            {
                summary = "Sağlam Alman sedanı: arkadan itişli, ağır ve oturaklı. İtilince kıpırdamaz.",
                massScale = 1.15f, powerScale = 0.96f, gripScale = 0.97f, steerScale = 0.95f,
                suspensionScale = 0.95f, centerOfMassOffset = 0f, frontDriveShare = 0f, topSpeedScale = 1f,
                boostScale = 1f, handbrakeScale = 1.05f, downforceScale = 1f, gearCount = 4, shiftTime = 0.75f,
                antiRollScale = 1f, bodyRollPerG = 2.8f, bodyPitchPerG = 1.4f,
                engineSound = EngineSound.Sport, idlePitch = 0.7f, maxPitch = 2.1f, engineVolume = 1f,
            },
            // lada-niva (suv's slot): the small 4x4. Light for an off-roader, a weak four and short gearing, permanent
            // four-wheel drive on long soft springs: slow, tippy, but it pulls itself out of anything.
            "lada-niva" => new CarTuning
            {
                summary = "Küçük dört çeker arazi aracı: güçsüz ama inatçı; yumuşak, yüksek ve kolay yatar.",
                massScale = 1.1f, powerScale = 0.69f, gripScale = 0.89f, steerScale = 1f,
                suspensionScale = 0.7f, centerOfMassOffset = 0.1f, frontDriveShare = 0.5f, topSpeedScale = 0.85f,
                boostScale = 1.1f, handbrakeScale = 1f, downforceScale = 0.4f, gearCount = 4, shiftTime = 0.9f,
                antiRollScale = 0.55f, bodyRollPerG = 5f, bodyPitchPerG = 2.3f,
                engineSound = EngineSound.Standard, idlePitch = 0.7f, maxPitch = 2f, engineVolume = 1f,
            },
            // mitsubishi-l300 (van's slot): the high-roof minibus. Tall, boxy and heavy with a diesel on the rear
            // wheels: the slowest to turn and the easiest to tip, but a wall to push against.
            "mitsubishi-l300" => new CarTuning
            {
                summary = "Yüksek tavanlı minibüs: ağır, dizel, arkadan itişli. Yavaş döner, virajda yatar, itilmez.",
                massScale = 1.55f, powerScale = 0.73f, gripScale = 0.87f, steerScale = 0.85f,
                suspensionScale = 0.8f, centerOfMassOffset = 0.14f, frontDriveShare = 0f, topSpeedScale = 0.85f,
                boostScale = 0.9f, handbrakeScale = 1f, downforceScale = 0.3f, gearCount = 5, shiftTime = 1.1f,
                antiRollScale = 0.5f, bodyRollPerG = 5.5f, bodyPitchPerG = 2.4f,
                engineSound = EngineSound.Diesel, idlePitch = 0.7f, maxPitch = 1.8f, engineVolume = 1f,
            },
            "van" => new CarTuning
            {
                summary = "En ağırı: sumo tankı. Yavaş döner, yerinden oynamaz.",
                massScale = 1.6f, powerScale = 0.89f, gripScale = 0.91f, steerScale = 0.85f,
                suspensionScale = 0.8f, centerOfMassOffset = 0.1f, frontDriveShare = 0f, topSpeedScale = 0.88f,
                boostScale = 0.9f, handbrakeScale = 0.9f, downforceScale = 0.3f, gearCount = 4, shiftTime = 1.2f,
                antiRollScale = 0.55f, bodyRollPerG = 5f, bodyPitchPerG = 2.2f,
                engineSound = EngineSound.Diesel, idlePitch = 0.65f, maxPitch = 1.7f, engineVolume = 0.95f,
            },
            _ => new CarTuning(),
        };

        /// <summary>Re-applies <see cref="TuningFor"/> to the existing library without re-fitting the models.</summary>
        public static void ApplyCarTunings()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library)
            {
                Debug.LogError($"[CarParty] No car model library at {CarLibraryPath}");
                return;
            }
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                entry.tuning = TuningFor(entry.model ? entry.model.name : "");
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
        }

        static readonly string[] WheelNodes = { "wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right" };

        /// <summary>True while the library is being built (its own re-imports of the models are expected, not stale).</summary>
        public static bool BuildingCarLibrary { get; private set; }

        public static CarModelLibrary BuildCarModelLibrary()
        {
            BuildingCarLibrary = true;
            try { return BuildCarModelLibraryNow(); }
            finally { BuildingCarLibrary = false; }
        }

        static CarModelLibrary BuildCarModelLibraryNow()
        {
            var colormap = ImportColormap();
            var material = CreateMaterial("CarKit", Color.white, 0.35f);
            material.SetTexture("_BaseMap", colormap);
            EditorUtility.SetDirty(material);

            var entries = new List<CarModelLibrary.Entry>();
            foreach (var (file, name) in AllCarModels())
            {
                // A realistic replacement with its own materials takes the slot when present (same index, same tuning).
                string realPath = $"{RealCarsPath}/{file}/{file}.fbx";
                bool real = AssetImporter.GetAtPath(realPath);
                string path = real ? realPath : $"{CarKitPath}/Models/{file}.fbx";
                ConfigureModelImporter(path, real);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset)
                {
                    Debug.LogError($"[CarParty] Missing car model {path}");
                    continue;
                }
                entries.Add(FitModel(asset, name, colormap, real, file));
            }

            AppendImportedVehicles(entries);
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

        /// <summary>
        /// Re-bakes the car bodies saved in the car prefab and the scenes from the current library (after the models or
        /// their fit changed), so the editor shows them right. At runtime CarVisuals builds them fresh anyway.
        /// </summary>
        public static void RebakeCarBodies()
        {
            RebakeCarPrefab();

            foreach (string scenePath in new[] { PlaygroundScenePath, ScenePath })
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var visuals in root.GetComponentsInChildren<CarVisuals>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(visuals)) continue; // follows the prefab
                    visuals.Build();
                    count++;
                }
                if (count > 0)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                }
                Debug.Log($"[CarParty] Rebaked {count} car bodies in {scenePath}");
            }
        }

        /// <summary>The car prefab's baked body from the current library (no scene opened).</summary>
        static void RebakeCarPrefab()
        {
            var prefab = PrefabUtility.LoadPrefabContents(CarPrefabPath);
            try
            {
                foreach (var visuals in prefab.GetComponentsInChildren<CarVisuals>(true)) visuals.Build();
                PrefabUtility.SaveAsPrefabAsset(prefab, CarPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        /// <summary>Logs each car model's hierarchy, pivots and bounds (in the model's own space, unscaled).</summary>
        public static void ReportCarModels()
        {
            foreach (var (file, _) in CarModels)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{CarKitPath}/Models/{file}.fbx");
                if (!asset) continue;
                var temp = (GameObject)Object.Instantiate(asset);
                try
                {
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    temp.transform.localScale = Vector3.one;
                    var lines = new List<string> { $"[CarReport] {file}: root rot {asset.transform.localEulerAngles} scale {asset.transform.localScale}" };
                    foreach (var t in temp.GetComponentsInChildren<Transform>())
                    {
                        if (t == temp.transform) continue;
                        var r = t.GetComponent<Renderer>();
                        string bounds = r ? $" bounds c{r.bounds.center:F3} s{r.bounds.size:F3}" : "";
                        lines.Add($"  {t.name}: pos {t.position:F3} lrot {t.localEulerAngles:F1} lscale {t.localScale:F3}{bounds}");
                    }
                    Debug.Log(string.Join("\n", lines));
                }
                finally
                {
                    Object.DestroyImmediate(temp);
                }
            }
        }

        /// <summary>Renders each car model (side, front three-quarter, front) to PNGs in Library/CarPreviews.</summary>
        public static void RenderCarModelPreviews()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.75f, 0.8f, 0.85f);
            cam.fieldOfView = 30f;
            var target = new RenderTexture(640, 400, 24);
            cam.targetTexture = target;
            var views = new (string name, Vector3 direction)[]
            {
                ("side", new Vector3(-1f, 0.15f, 0f)), ("front34", new Vector3(-0.8f, 0.45f, 1f)), ("front", new Vector3(0f, 0.1f, 1f)),
            };
            try
            {
                foreach (var (file, _) in CarModels)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{CarKitPath}/Models/{file}.fbx");
                    if (!asset) continue;
                    var temp = (GameObject)Object.Instantiate(asset);
                    temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    if (library) foreach (var r in temp.GetComponentsInChildren<Renderer>()) r.sharedMaterial = library.Material;
                    foreach (var (name, direction) in views)
                    {
                        Vector3 center = new(0f, 0.7f, 0f);
                        camGo.transform.position = center + direction.normalized * 9f;
                        camGo.transform.LookAt(center);
                        cam.Render();
                        RenderTexture.active = target;
                        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        image.Apply();
                        System.IO.File.WriteAllBytes($"{folder}/{file}_{name}.png", image.EncodeToPNG());
                        Object.DestroyImmediate(image);
                    }
                    Object.DestroyImmediate(temp);
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
            Debug.Log($"[CarParty] Car previews in {folder}");
        }

        /// <summary>
        /// One picture of every car in the library that comes from Art/RealCars, as its model imports: placed and
        /// scaled as on a car, its own materials, the paint in a body colour, the lamp shells hidden. A row per car,
        /// front and rear three-quarter views, in Library/CarPreviews/library.png. Also from the command line (not with
        /// -nographics): <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RenderCarLibrarySheet</c>.
        /// </summary>
        public static void RenderCarLibrarySheet()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            var entries = Enumerable.Range(0, library.Count).Select(i => library[i])
                .Where(e => e.model && e.ownMaterials && AssetDatabase.GetAssetPath(e.model).StartsWith(RealCarsPath + "/")).ToList();
            if (entries.Count == 0) { Debug.LogWarning("[CarParty] No car from Art/RealCars in the library"); return; }
            const int W = 800, H = 450;
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.52f, 0.56f);
            DynamicGI.UpdateEnvironment();
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(48f, 150f, 0f);     // over the front left shoulder
            var fill = new GameObject("PreviewFill").AddComponent<Light>();   // a weaker one over the rear right
            fill.type = LightType.Directional;
            fill.intensity = 0.7f;
            fill.transform.SetParent(lightGo.transform, false);
            fill.transform.rotation = Quaternion.Euler(40f, -40f, 0f);
            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.66f, 0.70f);
            cam.fieldOfView = 24f;
            var target = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = target;
            var views = new[] { new Vector3(-0.9f, 0.55f, 1.25f), new Vector3(0.9f, 0.55f, -1.25f) };
            var sheet = new Texture2D(W * views.Length, H * entries.Count, TextureFormat.RGB24, false);
            var cell = new Texture2D(W, H, TextureFormat.RGB24, false);
            var paint = new Color(0.16f, 0.36f, 0.72f);
            var made = new List<Object>();
            // Every shader ready before its first picture (compiled in the background, the first car comes out with
            // stand-in materials).
            bool wasAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                cam.Render(); // one frame for nothing: the first has no ambient light yet
                for (int row = 0; row < entries.Count; row++)
                {
                    var entry = entries[row];
                    var car = (GameObject)Object.Instantiate(entry.model);
                    car.transform.SetPositionAndRotation(entry.localPosition, entry.localRotation);
                    car.transform.localScale = Vector3.one * entry.scale;
                    var rig = car.transform.Find("LampRig");
                    if (rig) rig.gameObject.SetActive(false);
                    string paintName = string.IsNullOrEmpty(entry.paintMaterial) ? CarVisuals.DefaultPaintMaterial : entry.paintMaterial;
                    var bounds = new Bounds(Vector3.zero, Vector3.zero);
                    foreach (var r in car.GetComponentsInChildren<Renderer>())
                    {
                        if (bounds.size == Vector3.zero) bounds = r.bounds;
                        else bounds.Encapsulate(r.bounds);
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                        {
                            if (!materials[i] || !materials[i].name.StartsWith(paintName)) continue;
                            var painted = new Material(materials[i]);
                            painted.SetColor("_BaseColor", paint);
                            made.Add(painted);
                            materials[i] = painted;
                        }
                        r.sharedMaterials = materials;
                    }
                    for (int v = 0; v < views.Length; v++)
                    {
                        camGo.transform.position = bounds.center + views[v].normalized * bounds.size.magnitude * 1.55f;
                        camGo.transform.LookAt(bounds.center);
                        cam.Render(); // twice: a material's first frame can come out black (its shader variant is
                        cam.Render(); // prepared by drawing it once)
                        RenderTexture.active = target;
                        cell.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        cell.Apply();
                        sheet.SetPixels(v * W, (entries.Count - 1 - row) * H, W, H, cell.GetPixels());
                    }
                    Object.DestroyImmediate(car);
                }
                sheet.Apply();
                System.IO.File.WriteAllBytes($"{folder}/library.png", sheet.EncodeToPNG());
                Debug.Log($"[CarParty] {entries.Count} cars pictured in {folder}/library.png");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = wasAsync;
                RenderTexture.active = null;
                cam.targetTexture = null;
                foreach (var o in made) Object.DestroyImmediate(o);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(sheet);
                Object.DestroyImmediate(cell);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
            }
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

        static void ConfigureModelImporter(string path, bool ownMaterials = false)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer) return;
            if (ownMaterials)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.materialSearch = ModelImporterMaterialSearch.Local; // textures beside the model
                importer.bakeAxisConversion = true; // RealCarPostprocessor's fix needs it (and sets it itself too)
            }
            else importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = true; // CarDamage dents a copy of the body mesh at runtime
            // The Kenney originals are in metres; a Blender re-export (ArtSource/CarFix2) is in centimetres, like the lamp
            // rigs, and comes in a hundred times too small unless scaled back. Told apart by the file's own unit.
            importer.globalScale = importer.fileScale < 0.05f ? 100f : 1f;
            SelfImports.Add(path); // the automatic upkeep's own import, not a new model
            importer.SaveAndReimport();
        }

        static CarModelLibrary.Entry FitModel(GameObject asset, string displayName, Texture2D colormap, bool ownMaterials, string file)
        {
            var temp = (GameObject)Object.Instantiate(asset);
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;
                ForeignCars.TryGetValue(file, out var foreign);
                var wheels = (foreign != null ? foreign.wheels : WheelNodes).Select(n => FindChild(temp.transform, n)).ToArray();
                if (wheels.Any(w => !w)) Debug.LogError($"[CarParty] {asset.name}: wheel nodes missing");
                // Named its own way: front-left, front-right, back-left, back-right by where they are (the model faces
                // +Z; Unity's left is -X), whatever the names say (a mirrored export calls its right wheel "left").
                else if (foreign != null)
                    wheels = wheels.OrderByDescending(w => w.position.z).Take(2).OrderBy(w => w.position.x)
                        .Concat(wheels.OrderBy(w => w.position.z).Take(2).OrderBy(w => w.position.x)).ToArray();
                string[] wheelNodes = foreign != null ? wheels.Select(w => w ? w.name : "").ToArray() : WheelNodes;

                Vector3 Center(Transform t) => t.GetComponentInChildren<Renderer>().bounds.center;
                float frontZ = (Center(wheels[0]).z + Center(wheels[1]).z) * 0.5f;
                float backZ = (Center(wheels[2]).z + Center(wheels[3]).z) * 0.5f;
                bool facesBack = frontZ < backZ;
                var rotation = facesBack ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

                var bounds = new Bounds(Center(wheels[0]), Vector3.zero);
                foreach (var r in temp.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                // A Kenney model is fitted onto the shared car; a realistic one keeps its own size (and brings its chassis).
                float scale = ownMaterials ? Mathf.Min(1f, MaxRealCarLength / bounds.size.z)
                    : Mathf.Min(MaxBodyLength / bounds.size.z, MaxBodyWidth / bounds.size.x);

                var wheelBounds = wheels[0].GetComponentInChildren<Renderer>().bounds;
                float wheelBottom = wheelBounds.center.y - wheelBounds.extents.y;
                float wheelRadius = wheels.Average(w => w.GetComponentInChildren<Renderer>().bounds.extents.y) * scale;
                // Its tyres on the ground with the car standing: the wheel centre at rest, less the tyre's own radius.
                float restBottom = ownMaterials ? AnchorHeight - WheelCenterBelowAnchor - wheelRadius : WheelRestBottom;
                float wheelbaseMid = (frontZ + backZ) * 0.5f;
                Vector3 pivot = new(bounds.center.x, wheelBottom, wheelbaseMid);
                Vector3 position = new Vector3(0f, restBottom, 0f) - rotation * (pivot * scale);

                var strips = ownMaterials ? System.Array.Empty<int>() : BodyStrips(FindChild(temp.transform, "body"), colormap, asset.name);
                Debug.Log($"[CarParty] {asset.name}: size {bounds.size}, scale {scale:0.00}, facesBack {facesBack}, " +
                          $"wheel r {wheelBounds.extents.y * scale:0.00}, strips [{string.Join(",", strips)}]");

                // Its own chassis, measured on the model where the car puts it: the hull a slab inside the body (as the
                // shared car's), each wheel anchor straight over its wheel.
                Vector3 hullCenter = Vector3.zero, hullSize = Vector3.zero;
                var anchors = System.Array.Empty<Vector3>();
                if (ownMaterials)
                {
                    temp.transform.SetPositionAndRotation(position, rotation);
                    temp.transform.localScale = Vector3.one * scale;
                    Bounds? body = null;
                    foreach (var r in temp.GetComponentsInChildren<Renderer>())
                    {
                        if (wheels.Any(w => r.transform.IsChildOf(w))) continue; // the body: everything but the wheels
                        if (body is Bounds b) { b.Encapsulate(r.bounds); body = b; }
                        else body = r.bounds;
                    }
                    var shell = body ?? bounds;
                    hullCenter = new Vector3(shell.center.x, (HullBottom + HullTop) * 0.5f, shell.center.z);
                    hullSize = new Vector3(shell.size.x - 2f * HullInset, HullTop - HullBottom, shell.size.z - 2f * HullInset);
                    anchors = wheels.Select(w =>
                    {
                        Vector3 c = w.GetComponentInChildren<Renderer>().bounds.center;
                        return new Vector3(c.x, AnchorHeight, c.z);
                    }).ToArray();
                    Debug.Log($"[CarParty] {asset.name}: own chassis, hull {hullSize:F2} at {hullCenter:F2}, wheel r {wheelRadius:F2}, " +
                              $"anchors {string.Join(" ", anchors.Select(a => a.ToString("F2")))}");
                }

                // A model with its own materials carries its LampRig inside (Body/LampRig, as CarLights looks for it);
                // one named its own way gets one built from its lenses.
                var lampRig = ownMaterials
                    ? foreign != null ? BuildLampRig(asset, file, foreign) : null
                    : AssetDatabase.LoadAssetAtPath<GameObject>($"{CarKitPath}/Lamps/{asset.name}-lamps.fbx");
                Vector3 hoodCamera = FindHoodCamera(temp, position, rotation, scale);

                return new CarModelLibrary.Entry
                {
                    displayName = displayName,
                    model = asset,
                    selectable = !ModeOnlyModels.Contains(file),
                    lampRig = lampRig,
                    paintMaterial = foreign != null ? foreign.paint : CarVisuals.DefaultPaintMaterial,
                    localPosition = position,
                    localRotation = rotation,
                    scale = scale,
                    wheelNodes = wheelNodes,
                    bodyStrips = strips,
                    tuning = TuningFor(asset.name),
                    ownMaterials = ownMaterials,
                    ownChassis = ownMaterials,
                    hullCenter = hullCenter,
                    hullSize = hullSize,
                    wheelAnchors = anchors,
                    wheelRadius = ownMaterials ? wheelRadius : 0f,
                    hoodCamera = hoodCamera,
                };
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        /// <summary>
        /// A LampRig for a realistic model that has none: for each lamp, a glow shell over its lens (a copy of the
        /// lens triangles a few millimetres out along their normals, in the model's own space, as the rig sits inside
        /// the body), split into the car's left and right half. Lenses of a material shared front and back (an indicator)
        /// go to the front or the rear lamp by where they are. Saved beside the model as {file}-lamps (prefab and meshes).
        /// </summary>
        static GameObject BuildLampRig(GameObject asset, string file, ForeignCar car)
        {
            const float Lift = 0.004f;
            var model = (GameObject)Object.Instantiate(asset);
            var rig = new GameObject("LampRig");
            var meshes = new List<Mesh>();
            try
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                var space = model.transform.worldToLocalMatrix;
                // lamp + side -> its triangles' corners and normals, in the model's space
                var parts = new Dictionary<string, (List<Vector3> v, List<Vector3> n)>();
                foreach (var (lamp, node, materialName) in car.lamps)
                {
                    bool? front = lamp.StartsWith("TurnFront") || lamp == "Headlight" ? true : lamp.StartsWith("TurnRear") || lamp == "Brake" ? false : null;
                    foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = filter.sharedMesh;
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (!mesh || !renderer) continue;
                        if (node != null && filter.name != node) continue;
                        var toModel = space * filter.transform.localToWorldMatrix;
                        var vertices = mesh.vertices;
                        var normals = mesh.normals;
                        var materials = renderer.sharedMaterials;
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            if (materialName != null && (sub >= materials.Length || !materials[sub] || materials[sub].name != materialName)) continue;
                            var triangles = mesh.GetTriangles(sub);
                            for (int t = 0; t < triangles.Length; t += 3)
                            {
                                var corners = new Vector3[3];
                                var up = new Vector3[3];
                                for (int k = 0; k < 3; k++)
                                {
                                    int i = triangles[t + k];
                                    corners[k] = toModel.MultiplyPoint3x4(vertices[i]);
                                    up[k] = normals.Length > i ? toModel.MultiplyVector(normals[i]).normalized : Vector3.zero;
                                }
                                Vector3 middle = (corners[0] + corners[1] + corners[2]) / 3f;
                                if (front.HasValue && middle.z > 0f != front.Value) continue;
                                string key = lamp + (middle.x < 0f ? "_L" : "_R");
                                if (!parts.TryGetValue(key, out var part)) parts[key] = part = (new List<Vector3>(), new List<Vector3>());
                                for (int k = 0; k < 3; k++)
                                {
                                    part.v.Add(corners[k] + up[k] * Lift);
                                    part.n.Add(up[k]);
                                }
                            }
                        }
                    }
                }

                foreach (var (name, part) in parts.OrderBy(kv => kv.Key))
                {
                    var mesh = new Mesh { name = $"{file}-{name}" };
                    mesh.SetVertices(part.v);
                    mesh.SetNormals(part.n);
                    mesh.SetTriangles(Enumerable.Range(0, part.v.Count).ToArray(), 0);
                    mesh.RecalculateBounds();
                    meshes.Add(mesh);
                    var lamp = new GameObject(name);
                    lamp.transform.SetParent(rig.transform, false);
                    lamp.AddComponent<MeshFilter>().sharedMesh = mesh;
                    lamp.AddComponent<MeshRenderer>(); // CarLights gives it the glow material
                }
                foreach (string needed in new[] { "Headlight_L", "Headlight_R", "Brake_L", "Brake_R", "TurnFront_L", "TurnFront_R" })
                    if (!parts.ContainsKey(needed)) Debug.LogError($"[CarParty] {file}: no lens found for {needed}");

                string folder = $"{RealCarsPath}/{file}";
                string meshPath = $"{folder}/{file}-lamps.asset";
                AssetDatabase.DeleteAsset(meshPath);
                if (meshes.Count > 0)
                {
                    AssetDatabase.CreateAsset(meshes[0], meshPath);
                    for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], meshPath);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(rig, $"{folder}/{file}-lamps.prefab");
                Debug.Log($"[CarParty] {file}: lamp rig {string.Join(", ", parts.Select(kv => $"{kv.Key} ({kv.Value.v.Count / 3})"))}");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(rig);
            }
        }

        public static void ApplyCarLampRigs()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                if (entry.ownMaterials) continue; // its lamps are inside the model
                string path = $"{CarKitPath}/Lamps/{entry.model.name}-lamps.fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer && (!Mathf.Approximately(importer.globalScale, 100f) || !importer.isReadable))
                {
                    // Blender's FBX export carries centimeter units; Unity otherwise shrinks these meshes.
                    importer.globalScale = 100f;
                    importer.isReadable = true; // dented with the body (CarDamage)
                    importer.SaveAndReimport();
                }
                entry.lampRig = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!entry.lampRig) Debug.LogError($"[CarParty] Lamp rig missing: {path}");
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[CarParty] Assigned model-specific lamp rigs");
        }

        public static void ValidateCarLampRigs()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) { Debug.LogError("[CarParty] Car model library missing"); return; }
            string[] names = { "Headlight_L", "Headlight_R", "Brake_L", "Brake_R",
                "TurnFront_L", "TurnFront_R", "TurnRear_L", "TurnRear_R" };
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                var rigSource = entry.lampRig ? entry.lampRig : entry.model;
                if (!rigSource) { Debug.LogError($"[CarParty] {entry.displayName}: rig missing"); continue; }
                var root = (GameObject)Object.Instantiate(rigSource);
                try
                {
                    root.transform.SetPositionAndRotation(entry.localPosition, entry.localRotation);
                    root.transform.localScale = Vector3.one * entry.scale;
                    foreach (string name in names)
                    {
                        var child = FindChild(root.transform, name);
                        var mesh = child ? child.GetComponent<MeshFilter>() : null;
                        if (!mesh || !mesh.sharedMesh)
                        {
                            Debug.LogError($"[CarParty] {entry.displayName}: missing {name}");
                            continue;
                        }
                        var center = mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center);
                        bool front = name.Contains("Front") || name.Contains("Headlight");
                        if (Mathf.Abs(center.x) > 1.1f || center.y < -0.12f || center.y > 1.7f ||
                            (front ? center.z < 1.2f : center.z > -1.2f))
                            Debug.LogError($"[CarParty] {entry.displayName} {name} misplaced: {center}");
                        else Debug.Log($"[CarParty] {entry.displayName} {name}: {center}");
                    }
                }
                finally { Object.DestroyImmediate(root); }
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

        /// <summary>
        /// Finds the car-space hood camera anchor for a fitted model: uses an authored "HoodCamera" child on the model
        /// prefab when present, or measures the windshield/hood profile along the centreline.
        /// </summary>
        static Vector3 FindHoodCamera(GameObject temp, Vector3 position, Quaternion rotation, float scale)
        {
            temp.transform.SetPositionAndRotation(position, rotation);
            temp.transform.localScale = Vector3.one * scale;
            var authored = FindChild(temp.transform, CarVisuals.HoodCameraName);
            if (authored) return authored.position;

            var added = new List<Object>();
            try
            {
                Bounds bounds = new(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                foreach (var mf in temp.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || mf.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    added.Add(mc);
                    var r = mf.GetComponent<Renderer>();
                    if (r) { if (!hasBounds) { bounds = r.bounds; hasBounds = true; } else bounds.Encapsulate(r.bounds); }
                }
                foreach (var smr in temp.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.sharedMesh) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked);
                    var go = new GameObject("__TempBakedCollider");
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.transform.localScale = Vector3.one;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = baked;
                    added.Add(go);
                    added.Add(baked);
                    if (!hasBounds) { bounds = smr.bounds; hasBounds = true; } else bounds.Encapsulate(smr.bounds);
                }
                Physics.SyncTransforms();
                if (!hasBounds) return new Vector3(0f, 1.35f, 1.8f);

                var samples = new List<Vector2>();
                float peakY = bounds.min.y, peakZ = 0f;
                for (float z = -0.4f; z <= bounds.max.z - 0.08f; z += 0.05f)
                {
                    if (!Physics.Raycast(new Vector3(0f, 10f, z), Vector3.down, out RaycastHit h, 20f)) continue;
                    samples.Add(new Vector2(z, h.point.y));
                    if (z >= -0.2f && h.point.y > peakY) { peakY = h.point.y; peakZ = z; }
                }
                float hoodThreshold = Mathf.Min(peakY - 0.22f, peakY * 0.78f);
                int hoodStart = -1, hoodEnd = -1;
                for (int s = 0; s < samples.Count; s++)
                {
                    if (samples[s].x > peakZ + 0.04f && samples[s].y < hoodThreshold && samples[s].y > 0.42f)
                    {
                        if (hoodStart < 0) hoodStart = s;
                        hoodEnd = s;
                    }
                }
                float hoodLen = hoodStart >= 0 && hoodEnd > hoodStart ? samples[hoodEnd].x - samples[hoodStart].x : 0f;
                if (hoodLen >= 0.30f)
                {
                    float camZ = Mathf.Lerp(samples[hoodStart].x, samples[hoodEnd].x, 0.38f);
                    float surfaceY = samples[hoodStart].y;
                    for (int s = hoodStart; s <= hoodEnd; s++)
                        if (Mathf.Abs(samples[s].x - camZ) < 0.04f) { surfaceY = samples[s].y; break; }
                    float camY = surfaceY + 0.24f;
                    return new Vector3(0f, Mathf.Round(camY * 100f) / 100f, Mathf.Round(camZ * 100f) / 100f);
                }
                float cabY = peakY < 0.85f ? peakY + 0.14f : Mathf.Clamp(peakY - 0.38f, 1.25f, 2.15f);
                float cabZ = bounds.max.z - 0.12f;
                if (Physics.Raycast(new Vector3(0f, cabY, bounds.max.z + 1f), Vector3.back, out RaycastHit fh, 3f))
                    cabZ = fh.point.z + 0.10f;
                return new Vector3(0f, Mathf.Round(cabY * 100f) / 100f, Mathf.Round(cabZ * 100f) / 100f);
            }
            finally
            {
                foreach (var obj in added) if (obj) Object.DestroyImmediate(obj);
            }
        }
    }
}
