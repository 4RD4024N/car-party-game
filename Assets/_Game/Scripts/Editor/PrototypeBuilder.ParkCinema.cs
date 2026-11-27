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

namespace CarParty.EditorTools
{
    /// <summary>
    /// PARK USTASI's <b>Map_Park_Cinema - Açık Hava Sineması</b> (docs/MapPlan.md 3.21.2): a drive-in at night, made in Blender
    /// (ArtSource/Maps/_build/ParkCinema.py → Art/Arenas/ParkCinema.fbx) and put together here:
    /// <list type="bullet">
    /// <item>the model by its prefixes (ROAD_/SOLID_ colliders, COL_ the invisible cage, GLOW_ lit by themselves, ANIM_
    /// left free for <see cref="ParkCinemaRig"/>);</item>
    /// <item>a <see cref="ParkingHallView"/>, the mode's map hook: the curved rows' angled bays and their way in (MK_BAY_nnn,
    /// flat on their terraces: the car stops dead and counts as parked), the starts (MK_SPAWN_nn), each bay's lamp on its
    /// speaker post; the scene's <see cref="MapLinks"/> hands it to the Playground's ParkingMode;</item>
    /// <item>the film on the screen, the lights and the night air (<see cref="DriftAtmosphere"/>).</item>
    /// </list>
    /// Nobody falls out: the plank fence and a 15 m invisible cage go all round; a car that ever got out falls past
    /// ParkingMode's own check (center.y - 10: the root stands at the mode's center, so it is the same here as in the
    /// mall) and comes back at its start, with a KillVolume trigger under it all as the world's floor.
    /// The hall adds a ceiling slab for the mall (ParkingHallView.AddCeiling) unless it has a child of that name: an empty
    /// one here, the sky is open.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string ParkCinemaScene = "Map_Park_Cinema";
        const string ParkCinemaModelPath = Root + "/Art/Arenas/ParkCinema.fbx";
        const int ParkCinemaVersion = 1;
        const string ParkCinemaStampPrefix = "ParkCinema #";
        // ParkingMode.center: the mode's fall check is 10 m under its height.
        static readonly Vector3 ParkCinemaOrigin = new(-1200f, 300f, 2400f);
        const float ParkCinemaPostAhead = 3.25f;   // from a bay's middle to its speaker post (past the wheel stop, inside the band)
        const float ParkCinemaLampHeight = 1.76f;

        static string ParkCinemaScenePath => $"{MapsFolder}/{ParkCinemaScene}.unity";

        static string ParkCinemaStamp()
        {
            var bytes = File.Exists(ParkCinemaModelPath) ? File.ReadAllBytes(ParkCinemaModelPath) : new byte[0];
            string hash = System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            return Hash128.Compute(hash + "|v" + ParkCinemaVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool ParkCinemaOutOfDate()
        {
            if (!File.Exists(ParkCinemaModelPath)) return false;
            return !File.Exists(ParkCinemaScenePath)
                   || !File.ReadAllText(ParkCinemaScenePath).Contains("m_Name: " + ParkCinemaStampPrefix + ParkCinemaStamp());
        }

        /// <summary>The upkeep: the drive-in built again if its model changed, and on the mode's map list (the open scenes put back after).</summary>
        public static void BuildParkCinemaIfOutOfDate()
        {
            bool due = ParkCinemaOutOfDate();
            if (!File.Exists(ParkCinemaModelPath)) return;
            bool listed = File.Exists(PlaygroundScenePath) && File.ReadAllText(PlaygroundScenePath).Contains("- " + ParkCinemaScene);
            if (!due && listed && EditorBuildSettings.scenes.Any(b => b.path == ParkCinemaScenePath && b.enabled)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildParkCinemaScene();
                RegisterParkCinema();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Açık Hava Sineması (Map_Park_Cinema)")]
        public static void BuildParkCinema()
        {
            BuildParkCinemaScene();
            RegisterParkCinema();
        }

        // The scene into the build, and onto the Playground parking mode's map list (the mall first, the others kept).
        static void RegisterParkCinema()
        {
            if (!File.Exists(ParkCinemaScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == ParkCinemaScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(ParkCinemaScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + ParkCinemaScene)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<ParkingMode>(true))
                {
                    var so = new SerializedObject(mode);
                    var list = so.FindProperty("mapScenes");
                    // A list overrides the single scene: the mall (so far the single one) goes on it first.
                    string single = so.FindProperty("mapScene").stringValue;
                    if (list.arraySize == 0 && !string.IsNullOrEmpty(single))
                    {
                        list.arraySize = 1;
                        list.GetArrayElementAtIndex(0).stringValue = single;
                    }
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = ParkCinemaScene;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Park Ustası plays at the drive-in too.");
        }

        static void BuildParkCinemaScene()
        {
            if (!File.Exists(ParkCinemaModelPath))
            {
                Debug.LogError($"[CarParty] {ParkCinemaModelPath} is missing: run ArtSource/Maps/_build/ParkCinema.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // The hall's root stands unscaled at the mode's center; the model goes under it.
            var hallObject = new GameObject("ParkCinema");
            hallObject.transform.position = ParkCinemaOrigin;
            var root = hallObject.transform;
            new GameObject("CeilingCollision").transform.SetParent(root, false); // open sky: see ParkingHallView.AddCeiling
            var model = InstantiatePrefixedModel(ParkCinemaModelPath, "ParkCinemaModel", ParkCinemaOrigin).transform;
            model.SetParent(root, true);
            new GameObject(ParkCinemaStampPrefix + ParkCinemaStamp());

            var glow = ParkCinemaGlowMaterial();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("GLOW_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("DECO_ParkCinemaGround") || r.name.StartsWith("DECO_ParkCinemaHills") || r.name.StartsWith("DECO_ParkCinemaBayLines"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // The cage is nothing to keep the camera clear of.
            foreach (var cage in FindAllPrefixed(model, "COL_")) cage.gameObject.AddComponent<CameraPassThrough>();

            // The bays, their speaker posts and lamps.
            var markers = FindAllPrefixed(model, "MK_BAY_");
            var hall = hallObject.AddComponent<ParkingHallView>();
            hall.Bays = new ParkingHallView.Bay[markers.Length];
            var postTemplate = FindPrefixed(model, "ANIM_ParkCinemaSpeakerPost");
            var postFront = FindPrefixed(model, "MK_ParkCinemaPostFront");
            var postsParent = new GameObject("SpeakerPosts").transform;
            postsParent.SetParent(root, false);
            var lampMaterial = ParkCinemaLampMaterial();
            var posts = new List<Transform>();
            // The way the template's speaker looks (its Blender -Y), turned to look back at its bay.
            var templateFront = postFront ? Quaternion.LookRotation(postFront.forward) : Quaternion.identity;
            for (int i = 0; i < markers.Length; i++)
            {
                Vector3 into = Vector3.ProjectOnPlane(markers[i].forward, Vector3.up).normalized;
                Vector3 middle = markers[i].position;
                Renderer[] indicators = System.Array.Empty<Renderer>();
                if (postTemplate)
                {
                    var post = Object.Instantiate(postTemplate.gameObject, postsParent).transform;
                    post.name = $"SpeakerPost_{i:000}";
                    post.SetPositionAndRotation(middle + into * ParkCinemaPostAhead,
                        Quaternion.LookRotation(-into) * Quaternion.Inverse(templateFront) * postTemplate.rotation);
                    posts.Add(post);
                    var lamp = CreateVisual(PrimitiveType.Cube, "BayLamp", post, Vector3.zero, Quaternion.identity, Vector3.one, lampMaterial);
                    lamp.transform.SetPositionAndRotation(post.position + Vector3.up * ParkCinemaLampHeight, Quaternion.Euler(0f, 45f, 0f));
                    lamp.transform.localScale = Vector3.one * 0.26f;
                    var renderer = lamp.GetComponent<Renderer>();
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    indicators = new[] { renderer };
                }
                hall.Bays[i] = new ParkingHallView.Bay
                {
                    position = root.InverseTransformPoint(middle),
                    into = root.InverseTransformDirection(into),
                    indicators = indicators,
                };
            }
            if (postTemplate) Object.DestroyImmediate(postTemplate.gameObject);

            var starts = FindAllPrefixed(model, "MK_SPAWN_");
            hall.Starts = starts.Select(s => new ParkingHallView.StartPose
            {
                position = root.InverseTransformPoint(s.position),
                forward = root.InverseTransformDirection(Vector3.ProjectOnPlane(s.forward, Vector3.up).normalized),
            }).ToArray();
            EditorUtility.SetDirty(hall);

            // The film: on a quad before the sheet, inside the frame's opening, looking at the lot from the lens's side.
            var screenMark = FindPrefixed(model, "MK_ParkCinemaScreen");
            var lens = FindPrefixed(model, "MK_ParkCinemaLens");
            Vector3 toScreen = Vector3.ProjectOnPlane(screenMark.position - lens.position, Vector3.up).normalized;
            var filmQuad = CreateVisual(PrimitiveType.Quad, "FilmQuad", root, Vector3.zero, Quaternion.identity, Vector3.one, ParkCinemaFilmMaterial());
            filmQuad.transform.SetPositionAndRotation(screenMark.position, Quaternion.LookRotation(toScreen, Vector3.up));
            filmQuad.transform.localScale = new Vector3(39f, 19f, 1f);
            var filmRenderer = filmQuad.GetComponent<Renderer>();
            filmRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            filmRenderer.receiveShadows = false;

            var filmLight = ParkCinemaLights(root, model, screenMark.position, toScreen);

            var rig = hallObject.AddComponent<ParkCinemaRig>();
            rig.Setup(hall, filmRenderer, filmLight, lens, posts.ToArray(), FindAllPrefixed(model, "ANIM_ParkCinemaReel_"),
                FindPrefixed(model, "ANIM_ParkCinemaPopcorn"),
                FindPrefixed(model, "GLOW_ParkCinemaBulbsA")?.GetComponent<Renderer>(),
                FindPrefixed(model, "GLOW_ParkCinemaBulbsB")?.GetComponent<Renderer>());
            EditorUtility.SetDirty(rig);

            // The floor of the world: a big trigger far under the lot (ParkingMode's own check comes first).
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.localPosition = new Vector3(0f, -45f, -50f);
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(800f, 10f, 800f);

            // A clear night: a faint blue moon, navy air, cold ambient enough to read the lot by; the rest is the film's
            // light and the warm lamps.
            hallObject.AddComponent<DriftAtmosphere>().Within(340f).ClearToSky().Configure(
                new Vector3(38f, 200f, 0f), new Color(0.55f, 0.62f, 0.95f), 0.25f,
                new Color(0.03f, 0.04f, 0.09f), 0.0016f, new Color(0.012f, 0.018f, 0.055f),
                new Color(0.22f, 0.27f, 0.48f), new Color(0.22f, 0.22f, 0.34f), new Color(0.1f, 0.1f, 0.16f), 0.95f);

            // The map's link into the Playground's parking mode: this hall.
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}",
                    field = "hall", values = new Object[] { hall },
                },
            });
            EditorUtility.SetDirty(links);

            ParkCinemaValidate(hall);
            SaveWithNetworkIds(scene, ParkCinemaScenePath);
            Debug.Log($"[CarParty] {ParkCinemaScene} (Açık Hava Sineması) built from {ParkCinemaModelPath}: {hall.Bays.Length} bays, {hall.Starts.Length} starts.");
        }

        // The numbers the round counts on: ground under every bay at its own height, level there, under every start.
        static void ParkCinemaValidate(ParkingHallView hall)
        {
            Physics.SyncTransforms();
            int bad = 0;
            foreach (var bay in hall.Bays)
            {
                Vector3 at = hall.transform.TransformPoint(bay.position);
                Vector3 right = Vector3.Cross(Vector3.up, bay.into);
                foreach (var spot in new[] { at, at + bay.into * 2.8f, at - bay.into * 2.8f, at + right * 1.5f, at - right * 1.5f })
                    if (!Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out var hit, 4f) || Mathf.Abs(hit.point.y - at.y) > 0.03f || hit.normal.y < 0.999f) bad++;
                if (!Physics.Raycast(at - bay.into * 8f + Vector3.up * 1.5f, Vector3.down, 4f)) bad++;
            }
            foreach (var start in hall.Starts)
                if (!Physics.Raycast(hall.transform.TransformPoint(start.position) + Vector3.up, Vector3.down, 3f)) bad++;
            if (bad > 0) Debug.LogError($"[CarParty] {ParkCinemaScene}: {bad} spots of its bays and starts have no level ground under them.");
        }

        static Material ParkCinemaGlowMaterial()
        {
            const string path = Root + "/Art/Arenas/Palette_Glow_ParkCinema.mat";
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

        // A bay's lamp: the hall's ShowState gives each its colour (base and emission) through a property block.
        static Material ParkCinemaLampMaterial()
        {
            const string path = Root + "/Art/Arenas/ParkCinema_BayLamp.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(1f, 0.035f, 0.015f));
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(2f, 0.07f, 0.03f));
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        // The sheet: unlit, its picture drawn at runtime (ParkCinemaRig); a saved material, so the shader is in the build.
        static Material ParkCinemaFilmMaterial()
        {
            const string path = Root + "/Art/Arenas/ParkCinema_Film.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        // The screen's light over the lot (the rig tints it with the film), warm lamps on the posts, the stand, the
        // marquees and the plaza. No shadows but none are missed: the lot is lit from everywhere at once.
        static Light ParkCinemaLights(Transform root, Transform model, Vector3 screen, Vector3 toScreen)
        {
            var parent = new GameObject("Lights").transform;
            parent.SetParent(root, false);
            Light Make(string name, LightType type, Vector3 at, Color colour, float range, float intensity)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(parent, true);
                light.transform.position = at;
                light.type = type;
                light.color = colour;
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                return light;
            }
            var film = Make("FilmLight", LightType.Spot, screen - toScreen * 3f, Color.white, 150f, 2800f);
            film.transform.rotation = Quaternion.LookRotation((-toScreen + Vector3.down * 0.22f).normalized);
            film.spotAngle = 135f;
            film.innerSpotAngle = 70f;

            var warm = new Color(1f, 0.76f, 0.48f);
            foreach (var lamp in FindAllPrefixed(model, "MK_LAMP_"))
            {
                var light = Make("PostLamp", LightType.Spot, lamp.position, warm, 22f, 150f);
                light.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                light.spotAngle = 125f;
                light.innerSpotAngle = 70f;
            }
            var stand = FindPrefixed(model, "MK_ParkCinemaStandLight");
            if (stand)
            {
                Make("StandWarm", LightType.Point, stand.position, new Color(1f, 0.72f, 0.42f), 26f, 170f);
                Make("StandPink", LightType.Point, stand.position + Vector3.up * 3f - toScreen * 1f, new Color(1f, 0.25f, 0.6f), 18f, 60f);
            }
            Make("PlazaWarm", LightType.Point, screen - toScreen * 4f + Vector3.down * 11f, new Color(1f, 0.82f, 0.6f), 24f, 90f);
            foreach (var glow in FindAllPrefixed(model, "MK_ParkCinemaMarqueeLight_"))
                Make("MarqueeGlow", LightType.Point, glow.position, new Color(1f, 0.8f, 0.45f), 22f, 90f);
            return film;
        }
    }
}
