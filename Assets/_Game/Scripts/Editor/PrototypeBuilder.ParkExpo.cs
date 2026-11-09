using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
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
    /// PARK USTASI's "Oto Galeri Fuarı" (Map_Park_03): a bright motor show hall, 116 x 88 m, 18 m to the roof
    /// (ArtSource/Maps/_build/ParkExpo.py builds Art/Arenas/ParkExpo*.fbx; its numbers are the same as here). Five brand
    /// islands, each with a podium and a show car in the middle and four rotating turntable bays round it; 12 plain bays
    /// along the long walls; a truss ring turning over each island, banners from the roof, stages with more show cars.
    /// <para>
    /// The hall's root holds the mode's <see cref="ParkingHallView"/> (bay 0..19 the discs, 20..31 the plain ones; the
    /// sixteen starts down the main aisle) and <see cref="ParkExpoRig"/> (the turning). No disc has a collider: they stand
    /// 3 cm proud of the flat floor's collider and carry the cars by script, so nothing bumps and the bots can drive there.
    /// Walls, columns, pillars, stages and podiums are simple colliders; a slab under the roof, and the mode's fall check
    /// (center.y - 10, the hall stands at center.y) with a KillVolume trigger below catch anything else.
    /// </para>
    /// Built again by the upkeep when a model or this builder changes (<see cref="BuildParkExpoIfOutOfDate"/>).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string ParkExpoScene = "Map_Park_03";
        const int ParkExpoVersion = 1;
        const string ParkExpoPrefix = "ParkExpo #";
        const string ParkExpoArt = Root + "/Art/Arenas";
        // Where ParkingMode's center is (its fall check goes by that height); one map scene is loaded at a time.
        static readonly Vector3 ParkExpoCenter = new(-1200f, 300f, 2400f);

        const float ParkExpoHX = 58f, ParkExpoHZ = 44f, ParkExpoRoof = 18f;
        // On the disc's painted top / the floor's painted lines: ParkingMode's lit marks stand 1.5 cm over this.
        const float ParkExpoDiscTop = 0.03f, ParkExpoFloorPaint = 0.02f;
        const float ParkExpoStandTop = 0.8f;

        static readonly Vector2[] ParkExpoIslands =
        {
            new(0f, 0f), new(-34f, -22f), new(34f, -22f), new(-34f, 22f), new(34f, 22f),
        };
        const float ParkExpoTableOffset = 10f;
        // Each disc's rate (degrees a second, + clockwise from above): different and both ways, slow enough to catch.
        static readonly float[] ParkExpoRates = { 12f, -15f, 9f, -12f, 15f, -9f };
        static readonly Color[] ParkExpoBrandLight =
        {
            new(1f, 0.35f, 0.3f), new(0.35f, 0.55f, 1f), new(1f, 0.7f, 0.3f), new(0.35f, 0.9f, 0.5f), new(0.65f, 0.45f, 1f),
        };
        static readonly Color[] ParkExpoPaint =
        {
            new(0.72f, 0.06f, 0.05f), new(0.08f, 0.2f, 0.6f), new(0.95f, 0.55f, 0.08f), new(0.06f, 0.42f, 0.2f), new(0.35f, 0.15f, 0.55f),
            new(0.92f, 0.92f, 0.92f), new(0.08f, 0.08f, 0.09f),
        };
        static readonly string[] ParkExpoBanners =
        {
            "ParkExpoBanner", "ParkExpoBannerBlue", "ParkExpoBannerAmber", "ParkExpoBannerGreen", "ParkExpoBannerViolet",
        };

        static string ParkExpoScenePath => $"{MapsFolder}/{ParkExpoScene}.unity";
        static string ParkExpoModel(string key) => $"{ParkExpoArt}/{key}.fbx";

        static IEnumerable<string> ParkExpoModels =>
            new[] { "ParkExpoHall", "ParkExpoTurntable", "ParkExpoBayLamp", "ParkExpoStand", "ParkExpoRing" }.Concat(ParkExpoBanners);

        static string ParkExpoStamp()
        {
            var md5 = System.Security.Cryptography.MD5.Create();
            string sums = string.Join("|", ParkExpoModels.Select(k =>
            {
                string path = ParkExpoModel(k);
                return File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            }));
            return Hash128.Compute(sums + "|v" + ParkExpoVersion).ToString().Substring(0, 10);
        }

        /// <summary>The models are there and the scene was not built from them (or by this builder's version).</summary>
        public static bool ParkExpoOutOfDate()
        {
            if (ParkExpoModels.Any(k => !File.Exists(ParkExpoModel(k)))) return false;
            return !File.Exists(ParkExpoScenePath) || !File.ReadAllText(ParkExpoScenePath).Contains("m_Name: " + ParkExpoPrefix + ParkExpoStamp());
        }

        /// <summary>The upkeep: Map_Park_03 built again if out of date, the scenes open before put back after.</summary>
        public static void BuildParkExpoIfOutOfDate()
        {
            if (!ParkExpoOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkExpo();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Motor Show (Map_Park_03)")]
        public static void BuildParkExpo()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("ParkExpoHall").transform;
            root.position = ParkExpoCenter;
            float yaw = ParkExpoShell(root);
            ParkExpoColliders(root);

            // The bays: the discs first, then the plain ones (the rig's table i is the hall's bay i).
            var palette = PaletteMaterial();
            var lampMaterial = ParkExpoLampMaterial();
            var bays = new List<ParkingHallView.Bay>();
            var tables = new List<ParkExpoRig.Table>();
            var tablesRoot = new GameObject("Turntables").transform;
            tablesRoot.SetParent(root, false);
            foreach (var island in ParkExpoIslands)
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        int index = tables.Count;
                        var at = new Vector3(island.x + sx * ParkExpoTableOffset, ParkExpoDiscTop, island.y + sz * ParkExpoTableOffset);
                        var spin = new GameObject($"Table_{index}").transform;
                        spin.SetParent(tablesRoot, false);
                        spin.localPosition = at;
                        ParkExpoPart("ParkExpoTurntable", spin, new Vector3(0f, -0.15f, 0f), yaw, palette);
                        var lamp = ParkExpoPart("ParkExpoBayLamp", spin, new Vector3(0f, 0.012f, 2.85f), yaw, lampMaterial);
                        bays.Add(new ParkingHallView.Bay
                        {
                            position = at, into = Vector3.forward,
                            indicators = lamp.GetComponentsInChildren<Renderer>(true),
                        });
                        tables.Add(new ParkExpoRig.Table
                        {
                            spin = spin, degreesPerSecond = ParkExpoRates[index % ParkExpoRates.Length], phase = (index * 37f) % 360f,
                        });
                    }
            var plain = new GameObject("PlainBays").transform;
            plain.SetParent(root, false);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 6; i++)
                {
                    var at = new Vector3(-8f + i * 3.2f, ParkExpoFloorPaint, side * 40.6f);
                    var into = new Vector3(0f, 0f, side);
                    var holder = new GameObject($"Bay_{bays.Count}").transform;
                    holder.SetParent(plain, false);
                    holder.localPosition = at;
                    holder.localRotation = Quaternion.LookRotation(into);
                    var lamp = ParkExpoPart("ParkExpoBayLamp", holder, new Vector3(0f, 0.002f, 2.5f), yaw, lampMaterial);
                    bays.Add(new ParkingHallView.Bay { position = at, into = into, indicators = lamp.GetComponentsInChildren<Renderer>(true) });
                }

            var hall = root.gameObject.AddComponent<ParkingHallView>();
            hall.Bays = bays.ToArray();
            hall.Starts = ParkExpoStarts();
            EditorUtility.SetDirty(hall);

            var (showCars, rings) = ParkExpoShow(root, yaw, palette);
            var banners = ParkExpoBannerRow(root, yaw, palette);
            var rig = root.gameObject.AddComponent<ParkExpoRig>();
            rig.Configure(hall, tables.ToArray(), showCars, rings, banners);
            EditorUtility.SetDirty(rig);

            ParkExpoLight(root);

            // The map's link into the Playground's mode: this hall.
            string component = $"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "hall", values = new Object[] { hall } },
            });
            EditorUtility.SetDirty(links);
            new GameObject(ParkExpoPrefix + ParkExpoStamp());

            SaveWithNetworkIds(scene, ParkExpoScenePath);
            Debug.Log($"[CarParty] {ParkExpoScene} built: the motor show, {tables.Count} turntables, {bays.Count} bays.");
        }

        // Sixteen starts on the main aisle (clear of tables: they reach z +-8.5 at x +-24..48 and +-13.5 in the middle),
        // eight each side of the middle, facing it, the first players spread over both sides. 0.6 m over the floor.
        static ParkingHallView.StartPose[] ParkExpoStarts()
        {
            var starts = new List<ParkingHallView.StartPose>();
            float[] xs = { 28f, 40f, 22f, 34f };
            for (int i = 0; i < 16; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float x = xs[(i / 2) % 4];
                float z = (i / 8) % 2 == 0 ? 3f : -3f;
                starts.Add(new ParkingHallView.StartPose { position = new Vector3(side * x, 0.6f, z), forward = new Vector3(-side, 0f, 0f) });
            }
            return starts.ToArray();
        }

        // The hall model, turned so Blender (x, y) lands on the root's (x, z), checked against its marker. Returns the turn
        // (the parts come out of the same export). The floor is glossy, the lamps glow; roof and walls throw no shadow, the
        // "sun" is the roof's light coming down.
        static float ParkExpoShell(Transform root)
        {
            var model = InstantiatePrefixedModel(ParkExpoModel("ParkExpoHall"), "HallModel", root.position).transform;
            model.SetParent(root, true);
            float yaw = 180f;
            var mark = FindPrefixed(model, "MK_EXPO_X");
            if (mark)
            {
                Vector3 way = mark.position - model.position;
                way.y = 0f;
                if (way.sqrMagnitude > 1f) yaw = Mathf.Atan2(way.z, way.x) * Mathf.Rad2Deg; // Euler y turns clockwise from above: this brings the marker onto +x
                if (Mathf.Abs(way.magnitude - 10f) > 0.5f) Debug.LogWarning($"[CarParty] ParkExpoHall's scale is off: marker {way.magnitude} m out, not 10.");
            }
            else Debug.LogWarning("[CarParty] ParkExpoHall has no MK_EXPO_X marker: assuming the half turn.");
            model.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.localRotation;
            model.localPosition = Vector3.zero;

            var floor = FindPrefixed(model, "DECO_ExpoFloor");
            if (floor && floor.TryGetComponent(out Renderer floorRenderer))
            {
                floorRenderer.sharedMaterial = ParkExpoGlossMaterial();
                floorRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            var lights = FindPrefixed(model, "DECO_ExpoLights");
            if (lights && lights.TryGetComponent(out Renderer lightRenderer))
            {
                lightRenderer.sharedMaterial = ParkExpoGlowMaterial();
                lightRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            var shell = FindPrefixed(model, "BLD_ExpoShell");
            if (shell && shell.TryGetComponent(out Renderer shellRenderer)) shellRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return yaw;
        }

        // A part under a holder: its model turned by the export's half turn, centred at the holder's local point.
        static GameObject ParkExpoPart(string key, Transform holder, Vector3 local, float yaw, Material material)
        {
            var model = InstantiatePrefixedModel(ParkExpoModel(key), key, holder.position);
            model.transform.SetParent(holder, false);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;
            model.transform.localPosition = Vector3.zero;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = material;
            var bounds = HillChessBounds(model.transform);
            Vector3 want = holder.TransformPoint(local);
            model.transform.position += want - bounds.center;
            return model;
        }

        static void ParkExpoBox(Transform parent, string name, Vector3 center, Vector3 size, bool seen = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<BoxCollider>().size = size;
            if (!seen) go.AddComponent<CameraPassThrough>();
        }

        // The whole collision of the hall (the model has none): numbers as in ParkExpo.py.
        static void ParkExpoColliders(Transform root)
        {
            const float Thick = 6f, High = ParkExpoRoof + 8f;
            var parent = new GameObject("Colliders").transform;
            parent.SetParent(root, false);

            // The floor: its top exactly at the model's floor, thick so no car goes through.
            ParkExpoBox(parent, "Floor", new Vector3(0f, -2.5f, 0f), new Vector3(ParkExpoHX * 2f + Thick * 2f, 5f, ParkExpoHZ * 2f + Thick * 2f));
            // Walls all round, to above the roof.
            float width = ParkExpoHX * 2f + Thick * 2f, depth = ParkExpoHZ * 2f + Thick * 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                ParkExpoBox(parent, "WallLong", new Vector3(0f, High * 0.5f - 2f, s * (ParkExpoHZ + Thick * 0.5f)), new Vector3(width, High, Thick));
                ParkExpoBox(parent, "WallEnd", new Vector3(s * (ParkExpoHX + Thick * 0.5f), High * 0.5f - 2f, 0f), new Vector3(Thick, High, depth));
            }
            // The roof: nothing leaves the top, and the camera does not pull in for it (it is above the view).
            var ceiling = new GameObject("CeilingCollision"); // ParkingHallView makes its mall ceiling unless it finds this child
            ceiling.transform.SetParent(root, false);
            ceiling.transform.localPosition = new Vector3(0f, ParkExpoRoof + 1.5f, 0f);
            ceiling.AddComponent<BoxCollider>().size = new Vector3(width, 3f, depth);
            ceiling.AddComponent<CameraPassThrough>();

            // The wall columns.
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -42f, -27f, -12f, 12f, 27f, 42f })
                    ParkExpoBox(parent, "Column", new Vector3(x, ParkExpoRoof * 0.5f, s * (ParkExpoHZ - 0.35f)), new Vector3(1.2f, ParkExpoRoof, 0.7f));
                foreach (float z in new[] { -40f, -26f, -12f, 12f, 26f, 40f })
                    ParkExpoBox(parent, "Column", new Vector3(s * (ParkExpoHX - 0.35f), ParkExpoRoof * 0.5f, z), new Vector3(0.7f, ParkExpoRoof, 1.2f));
            }
            // The free pillars.
            foreach (var at in new[] { new Vector2(-17f, 0f), new Vector2(17f, 0f), new Vector2(-50f, 0f), new Vector2(50f, 0f) })
            {
                var pillar = new GameObject("Pillar");
                pillar.transform.SetParent(parent, false);
                pillar.transform.localPosition = new Vector3(at.x, ParkExpoRoof * 0.5f, at.y);
                var capsule = pillar.AddComponent<CapsuleCollider>();
                capsule.radius = 1.25f; // the flared foot (1.3 at the floor)
                capsule.height = ParkExpoRoof + 2f;
            }
            // The stages (with the height of a car over them, so nothing drives through the show car).
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -34f, 34f })
                    ParkExpoBox(parent, "StageLong", new Vector3(x, 1.6f, s * (ParkExpoHZ - 1.4f)), new Vector3(8f, 3.2f, 2.8f));
                ParkExpoBox(parent, "StageEnd", new Vector3(s * (ParkExpoHX - 1.4f), 1.6f, 0f), new Vector3(2.8f, 3.2f, 12f));
            }

            // The floor of the world: a trigger far below, marks it (the mode's fall check puts a car back first).
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.localPosition = Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(600f, 10f, 600f);
        }

        // The podiums and their show cars, the stages' cars, the rings over the islands, and a coloured light on each island.
        static (ParkExpoRig.ShowCar[] cars, Transform[] rings) ParkExpoShow(Transform root, float yaw, Material palette)
        {
            var parent = new GameObject("Show").transform;
            parent.SetParent(root, false);
            var cars = new List<ParkExpoRig.ShowCar>();
            var rings = new List<Transform>();
            void Car(Vector3 at, float heading, float turning)
            {
                var anchor = new GameObject($"ShowCar_{cars.Count}").transform;
                anchor.SetParent(parent, false);
                anchor.localPosition = at;
                anchor.localRotation = Quaternion.Euler(0f, heading, 0f);
                cars.Add(new ParkExpoRig.ShowCar { anchor = anchor, paint = ParkExpoPaint[cars.Count % ParkExpoPaint.Length], degreesPerSecond = turning });
            }

            for (int i = 0; i < ParkExpoIslands.Length; i++)
            {
                var island = ParkExpoIslands[i];
                var holder = new GameObject($"Stand_{i}").transform;
                holder.SetParent(parent, false);
                holder.localPosition = new Vector3(island.x, 0f, island.y);
                var stand = ParkExpoPart("ParkExpoStand", holder, new Vector3(0f, ParkExpoStandTop * 0.5f - 0.01f, 0f), yaw, palette);
                var mesh = stand.GetComponentInChildren<MeshFilter>(true);
                if (mesh)
                {
                    var collider = mesh.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh.sharedMesh;
                    collider.convex = true;
                }
                // The show car's height on it, so nothing drives through the car.
                ParkExpoBox(holder, "ShowCarGuard", new Vector3(0f, ParkExpoStandTop + 1.2f, 0f), new Vector3(4.8f, 2.4f, 4.8f));
                Car(new Vector3(island.x, ParkExpoStandTop - 0.01f + 0.005f, island.y), 30f + i * 40f, i % 2 == 0 ? 14f : -14f);

                var ring = new GameObject($"Ring_{i}").transform;
                ring.SetParent(parent, false);
                ring.localPosition = new Vector3(island.x, 13.5f, island.y); // spans 10 .. 17, above the cars, under the trusses' lights
                var ringModel = ParkExpoPart("ParkExpoRing", ring, Vector3.zero, yaw, palette);
                foreach (var r in ringModel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                rings.Add(ring);

                var light = new GameObject($"IslandLight_{i}").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.localPosition = new Vector3(island.x, 8f, island.y);
                light.type = LightType.Point;
                light.color = ParkExpoBrandLight[i];
                light.intensity = 12f;
                light.range = 24f;
                light.shadows = LightShadows.None;
            }
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -34f, 34f })
                    Car(new Vector3(x, 0.6f, s * (ParkExpoHZ - 1.4f)), 90f, 0f); // along the wall
                Car(new Vector3(s * (ParkExpoHX - 1.4f), 0.8f, 0f), 0f, 0f);
            }
            return (cars.ToArray(), rings.ToArray());
        }

        // Banners from the roof: over the aisles between the islands and along the walls, 8..17 m up, swaying a little.
        static ParkExpoRig.Swing[] ParkExpoBannerRow(Transform root, float yaw, Material palette)
        {
            var parent = new GameObject("Banners").transform;
            parent.SetParent(root, false);
            var spots = new (float x, float z, float heading)[]
            {
                (-17f, -22f, 90f), (17f, -22f, 90f), (-17f, 22f, 90f), (17f, 22f, 90f),
                (0f, -28f, 0f), (0f, 28f, 0f), (-29f, 0f, 0f), (29f, 0f, 0f),
                (-50f, -22f, 90f), (50f, -22f, 90f), (-50f, 22f, 90f), (50f, 22f, 90f),
            };
            var list = new List<ParkExpoRig.Swing>();
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = spots[i];
                // The pivot at the banner's top (17 m), the model hanging under it.
                var pivot = new GameObject($"Banner_{i}").transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = new Vector3(spot.x, 17f, spot.z);
                pivot.localRotation = Quaternion.Euler(0f, spot.heading, 0f);
                var banner = ParkExpoPart(ParkExpoBanners[i % ParkExpoBanners.Length], pivot, Vector3.down * 4.5f, yaw, palette);
                foreach (var r in banner.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                list.Add(new ParkExpoRig.Swing { transform = pivot, degrees = 1.6f, period = 5f + (i % 3), phase = i * 0.17f });
            }
            return list.ToArray();
        }

        static Material ParkExpoPaletteVariant(string name, float smoothness, bool glow)
        {
            string path = $"{ParkExpoArt}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            material.SetTexture("_BaseMap", paletteTexture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", smoothness);
            if (glow)
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", paletteTexture);
                material.SetColor("_EmissionColor", Color.white * 1.6f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material ParkExpoGlossMaterial() => ParkExpoPaletteVariant("Palette_Gloss_ParkExpo", 0.84f, false);
        static Material ParkExpoGlowMaterial() => ParkExpoPaletteVariant("Palette_Glow_ParkExpo", 0.3f, true);

        // The bay lamps: plain lit, coloured by ParkingHallView.ShowState through _BaseColor and _EmissionColor.
        static Material ParkExpoLampMaterial()
        {
            string path = $"{ParkExpoArt}/ParkExpo_BayLamp.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.white);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.white);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Daylight through the roof lanterns: a high soft "sun" that passes the roof (it throws no shadow), a bright even
        // ambient, a white haze; a realtime probe so the glossy floor reflects the hall.
        static readonly (Vector3 sun, Color sunColour, float intensity, Color fog, float density, Color sky, Color ambientSky, Color equator, Color ground, float ambient)
            ParkExpoAir = (new Vector3(72f, 35f, 0f), new Color(1f, 0.98f, 0.94f), 0.58f, new Color(0.93f, 0.95f, 0.98f), 0.0009f,
                new Color(0.93f, 0.95f, 0.98f), new Color(0.98f, 0.98f, 1f), new Color(0.9f, 0.9f, 0.92f), new Color(0.72f, 0.73f, 0.76f), 0.62f);

        static void ParkExpoLight(Transform root)
        {
            var a = ParkExpoAir;
            root.gameObject.AddComponent<DriftAtmosphere>().ClearToSky().Within(700f)
                .Configure(a.sun, a.sunColour, a.intensity, a.fog, a.density, a.sky, a.ambientSky, a.equator, a.ground, a.ambient);
            // The scene's own settings, seen while editing it alone (in play the DriftAtmosphere sets the Playground's).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = a.fog;
            RenderSettings.fogDensity = a.density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = a.ambientSky;
            RenderSettings.ambientEquatorColor = a.equator;
            RenderSettings.ambientGroundColor = a.ground;
            RenderSettings.skybox = null;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(a.sun);
            sun.color = a.sunColour;
            sun.intensity = a.intensity;
            sun.shadows = LightShadows.Soft;

            var probe = new GameObject("HallReflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.localPosition = new Vector3(0f, 5f, 0f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(ParkExpoHX * 2f, ParkExpoRoof + 2f, ParkExpoHZ * 2f);
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.hdr = false;
            probe.shadowDistance = 0f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = a.sky;
            probe.farClipPlane = 200f;
        }
    }
}
