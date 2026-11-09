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
    /// TAÇ KAPMA's "Dev Satranç Parkı" (Map_Hill_03): a giant chessboard on a stone plinth in a city park on a bright
    /// spring morning (ArtSource/Maps/_build/HillChess.py builds Art/Arenas/HillChess*.fbx). 8 x 8 squares of 6 m, the
    /// middle 2 x 2 raised 0.8 m into the ring's dais with a ramp on each side; a 0.3 m curb round the board, then a
    /// 12 m drop into a sunken hedge garden (the mode's fall check puts a car that goes over back at a start); the
    /// park, its trees in blossom, benches, chess tables, fountains and the town's houses beyond.
    /// <para>
    /// The twist: six big pieces walk the board (<see cref="HillChessMover"/>, timed by the server's clock): every 10 s
    /// one of them moves a square - its target glowing 2 s first - shoving whatever car is in the way. Pigeons wheel over
    /// the park (<see cref="HillChessFlock"/>).
    /// </para>
    /// The scene holds the arena as a one-island <see cref="SumoArenaSet"/> (the ring, the eight starts) and the
    /// <see cref="MapLinks"/> pointing the Playground's King of the Hill mode at it. Built again by the upkeep when a
    /// model or this builder changes (<see cref="BuildHillChessIfOutOfDate"/>); putting the scene in the mode's map list
    /// is left to the hill maps' registration.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string HillChessScene = "Map_Hill_03";
        const int HillChessVersion = 1;
        const string HillChessPrefix = "HillChess #";
        const string HillChessArt = Root + "/Art/Arenas";
        // Out in the sky on its own, like the code arenas (one map scene is loaded at a time).
        static readonly Vector3 HillChessCenter = new(3200f, 300f, -3200f);
        const float HillChessRing = 5f;

        static string HillChessScenePath => $"{MapsFolder}/{HillChessScene}.unity";
        static string HillChessModel(string key) => $"{HillChessArt}/{key}.fbx";

        static IEnumerable<string> HillChessModels =>
            new[] { "HillChess", "HillChessTarget", "HillChessPigeon" }.Concat(HillChessMover.PieceModels).Distinct();

        static string HillChessStamp()
        {
            var md5 = System.Security.Cryptography.MD5.Create();
            string sums = string.Join("|", HillChessModels.Select(k =>
            {
                string path = HillChessModel(k);
                return File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            }));
            return Hash128.Compute(sums + "|v" + HillChessVersion).ToString().Substring(0, 10);
        }

        /// <summary>The models are there and the scene was not built from them (or by this builder's version).</summary>
        public static bool HillChessOutOfDate()
        {
            if (HillChessModels.Any(k => !File.Exists(HillChessModel(k)))) return false;
            return !File.Exists(HillChessScenePath) || !File.ReadAllText(HillChessScenePath).Contains("m_Name: " + HillChessPrefix + HillChessStamp());
        }

        /// <summary>The upkeep: Map_Hill_03 built again if out of date, the scenes open before put back after.</summary>
        public static void BuildHillChessIfOutOfDate()
        {
            if (!HillChessOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildHillChess();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Taç Kapma/Rebuild Chess Park (Map_Hill_03)")]
        public static void BuildHillChess()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PreserveHillHierarchy(HillChessModel("HillChess"));
            var root = InstantiatePrefixedModel(HillChessModel("HillChess"), "HillChess", HillChessCenter).transform;
            var set = HillChessArenaSet(root);

            // The board's frame from its corner markers: square a1's centre, a file and a rank along.
            var a1 = FindPrefixed(root, "MK_CHESS_A1");
            var h1 = FindPrefixed(root, "MK_CHESS_H1");
            var h8 = FindPrefixed(root, "MK_CHESS_H8");
            Vector3 fileStep = (h1.position - a1.position) / 7f, rankStep = (h8.position - h1.position) / 7f;

            var palette = PaletteMaterial();
            var pieces = HillChessPieces(root, a1.position, fileStep, rankStep, palette);
            var (target, glow) = HillChessTarget(root, rankStep);
            var mover = pieces.parent.gameObject.AddComponent<HillChessMover>();
            mover.Configure(pieces.pieces, a1.position, fileStep, rankStep, target, glow);
            EditorUtility.SetDirty(mover);

            HillChessPigeons(root, a1.position + (fileStep + rankStep) * 3.5f);
            HillChessLight(root);

            // The map's links into the Playground's King of the Hill mode: this arena set.
            string component = $"{typeof(KingOfTheHillMode).FullName}, {typeof(KingOfTheHillMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);
            new GameObject(HillChessPrefix + HillChessStamp());

            SaveWithNetworkIds(scene, HillChessScenePath);
            Debug.Log($"[CarParty] {HillChessScene} built: the chess park, {pieces.pieces.Length} moving pieces.");
        }

        // The arena as a one-island set: centre (the board's top), the eight starts, the ring on the dais.
        static SumoArenaSet HillChessArenaSet(Transform root)
        {
            var arena = root.Cast<Transform>().First(t => t.name.StartsWith("ARENA_"));
            var set = root.gameObject.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
            AssignArray(element.FindPropertyRelative("spawns"), FindAllPrefixed(arena, "MK_SPAWN_"));
            element.FindPropertyRelative("hill").objectReferenceValue = FindPrefixed(arena, "MK_HILL");
            element.FindPropertyRelative("hillRadius").floatValue = HillChessRing;
            so.ApplyModifiedPropertiesWithoutUndo();
            return set;
        }

        // The six pieces on their first squares: each a kinematic body at the board's top with its model (sunk 1 cm,
        // no bottom face) and a convex collider; the knight's facing from its MK_FWD marker.
        static (Transform parent, HillChessMover.Piece[] pieces) HillChessPieces(Transform root, Vector3 a1, Vector3 fileStep, Vector3 rankStep,
            Material palette)
        {
            var parent = new GameObject("ChessPieces").transform;
            parent.SetParent(root, true);
            var list = new List<HillChessMover.Piece>();
            for (int i = 0; i < HillChessMover.PieceModels.Length; i++)
            {
                string key = HillChessMover.PieceModels[i];
                var start = HillChessMover.StartSquare(i);
                Vector3 at = a1 + fileStep * start.x + rankStep * start.y;
                var holder = new GameObject($"Piece_{i + 1}_{key}");
                holder.transform.SetParent(parent, false);
                holder.transform.position = at;
                var model = InstantiatePrefixedModel(HillChessModel(key), key, at).transform;
                model.SetParent(holder.transform, true);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = palette;
                var bounds = HillChessBounds(model);
                model.position += new Vector3(at.x - bounds.center.x, at.y - 0.01f - bounds.min.y, at.z - bounds.center.z);
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    collider.convex = true;
                }
                var body = holder.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                Vector3 forward = Vector3.zero;
                var marker = FindPrefixed(model, "MK_FWD");
                if (marker)
                {
                    forward = holder.transform.InverseTransformDirection(marker.position - holder.transform.position);
                    forward.y = 0f;
                    forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.zero;
                }
                list.Add(new HillChessMover.Piece { body = body, localForward = forward });
            }
            return (parent, list.ToArray());
        }

        static Bounds HillChessBounds(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        // The warning frame (hidden until a piece is about to move) with its own glow: the palette lit by itself, and a
        // warm point light over it.
        static (Transform target, Light glow) HillChessTarget(Transform root, Vector3 rankStep)
        {
            var holder = new GameObject("ChessTarget").transform;
            holder.SetParent(root, false);
            holder.rotation = Quaternion.LookRotation(rankStep.normalized, Vector3.up);
            var model = InstantiatePrefixedModel(HillChessModel("HillChessTarget"), "HillChessTarget", holder.position).transform;
            model.SetParent(holder, true);
            var bounds = HillChessBounds(model);
            model.position += new Vector3(holder.position.x - bounds.center.x, holder.position.y - bounds.min.y, holder.position.z - bounds.center.z);
            string matPath = $"{HillChessArt}/Palette_Glow_HillChess.mat";
            var glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!glowMaterial)
            {
                glowMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(glowMaterial, matPath);
            }
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            glowMaterial.SetTexture("_BaseMap", paletteTexture);
            glowMaterial.SetColor("_BaseColor", Color.white);
            glowMaterial.SetFloat("_Smoothness", 0.3f);
            glowMaterial.EnableKeyword("_EMISSION");
            glowMaterial.SetTexture("_EmissionMap", paletteTexture);
            glowMaterial.SetColor("_EmissionColor", Color.white * 2.5f);
            glowMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(glowMaterial);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = glowMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = false;
            }
            var light = new GameObject("ChessTargetGlow").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Point;
            light.range = 10f;
            light.intensity = 0f;
            light.color = new Color(1f, 0.5f, 0.2f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            return (holder, light);
        }

        // Two flocks of pigeons wheeling over the park, the other way round from each other.
        static void HillChessPigeons(Transform root, Vector3 middle)
        {
            var flockRoot = new GameObject("Pigeons").transform;
            flockRoot.SetParent(root, true);
            flockRoot.position = middle;
            var random = new System.Random(303);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var birds = new List<HillChessFlock.Bird>();
            float modelYaw = 0f;
            for (int i = 0; i < 18; i++)
            {
                bool second = i >= 10;
                var bird = InstantiatePrefixedModel(HillChessModel("HillChessPigeon"), $"Pigeon_{i + 1}", middle).transform;
                bird.SetParent(flockRoot, true);
                foreach (var r in bird.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                var marker = FindPrefixed(bird, "MK_FWD");
                if (i == 0 && marker)
                {
                    Vector3 f = bird.InverseTransformPoint(marker.position) - bird.InverseTransformPoint(HillChessBounds(bird).center);
                    modelYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                }
                float phase = second ? 3.3f + i * 0.21f : i * 0.24f;
                birds.Add(new HillChessFlock.Bird
                {
                    transform = bird,
                    radius = second ? R(52f, 60f) : R(30f, 38f),
                    height = second ? R(20f, 24f) : R(13f, 17f),
                    speed = second ? -R(0.16f, 0.19f) : R(0.22f, 0.26f),
                    phase = phase + R(-0.05f, 0.05f),
                });
            }
            var flock = flockRoot.gameObject.AddComponent<HillChessFlock>();
            flock.Configure(birds.ToArray(), modelYaw);
            EditorUtility.SetDirty(flock);
        }

        // A bright spring morning: a low warm sun from the east, a clear pale-blue sky, light haze over the town; the
        // map's sky colour cleared to (it is out in the Playground's dark sky).
        static readonly (Vector3 sun, Color sunColour, float intensity, Color fog, float density, Color sky, Color ambientSky, Color equator, Color ground, float ambient)
            HillChessAir = (new Vector3(34f, 62f, 0f), new Color(1f, 0.95f, 0.84f), 1.65f, new Color(0.8f, 0.89f, 0.96f), 0.0016f,
                new Color(0.55f, 0.76f, 0.97f), new Color(0.6f, 0.75f, 0.98f), new Color(0.92f, 0.93f, 0.84f), new Color(0.42f, 0.52f, 0.34f), 1.05f);

        static void HillChessLight(Transform root)
        {
            var a = HillChessAir;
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
        }
    }
}
