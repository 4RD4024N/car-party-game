using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The paint war's <b>Grafiti Parkı</b> (Map_Paint_Graffiti, PaintMode's fourth arena): a sunny concrete skate plaza covered in graffiti, PaintGraffiti.fbx (PaintGraffiti.py),
    /// built round PaintMode's floor centre. The play floor is the sunken street course, the 120 m paint square with its corners rounded off (12 m);
    /// round it, look only, the terrace with its pipes, banks and mural walls, a pool, containers, floodlights, the street and the city.
    /// The scene holds the model, the floor's picture on its sheet, the murals' picture on every sprayed surface, wet paint and lit lamps, the see-through paint layer's material,
    /// the loose props a car knocks over, its light (<see cref="DriftAtmosphere"/>: a clear day, a pale-blue haze), the giant can's spray, the turning sign,
    /// and the <see cref="MapLinks"/> giving PaintMode the layer. What it shares with the other arenas is in PrototypeBuilder.PaintArenas.cs.
    /// Built again when the model changes (<see cref="UpdatePaintGraffiti"/>, from the upkeep).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int PaintGraffitiVersion = 1;
        const string PaintGraffitiName = "PaintGraffiti";
        public const string PaintGraffitiScene = "Map_Paint_Graffiti";
        const float PaintGraffitiCorner = 12f;      // PaintGraffiti.py: the play edge's corners' radius

        // a high sun, 52 degrees up (PaintGraffiti.py: sun elevation, unity_yaw)
        static readonly Vector3 PaintGraffitiSun = new(52f, 205f, 0f);

        // kg, whether it rolls, what it sounds like; cars are ~800-1900 kg
        static readonly Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> PaintGraffitiProps = new()
        {
            ["cone"] = (4f, false, Impact.ImpactSurface.Plastic),
            ["trash"] = (25f, false, Impact.ImpactSurface.MetalBarrier),
            ["crate"] = (24f, false, Impact.ImpactSurface.Wood),
            ["spraycan"] = (15f, true, Impact.ImpactSurface.MetalBarrier),
            ["barrier"] = (25f, false, Impact.ImpactSurface.Plastic),
        };

        /// <summary>The upkeep's step: the scene when stale, then PaintMode's map list and the build (no-ops when they hold)</summary>
        public static void UpdatePaintGraffiti()
        {
            if (PaintArenaOutOfDate(PaintGraffitiName, PaintGraffitiScene, PaintGraffitiVersion)) PaintArenaKeepingScenes(BuildPaintGraffitiScene, restoreInBatch: true);
            RegisterPaintFactory();
        }

        [MenuItem("Car Party/Maps/Paint/Rebuild Grafiti Parkı")]
        public static void BuildPaintGraffiti()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PaintArenaKeepingScenes(() =>
            {
                BuildPaintGraffitiScene();
                RegisterPaintFactory();
            }, restoreInBatch: false);
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckPaintGraffiti</c>)</summary>
        public static void BuildAndCheckPaintGraffiti()
        {
            BuildPaintGraffitiScene();
            RegisterPaintFactory();
            bool ok = CheckPaintGraffiti();
            Debug.Log($"[CarParty] Paint graffiti park check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildPaintGraffitiScene() => BuildPaintArenaScene(PaintGraffitiName, PaintGraffitiScene, PaintGraffitiVersion, (root, origin) =>
        {
            var layer = PaintGraffitiLook(root);
            int props = CtfMarsPirateLooseProps(root, PaintGraffitiProps);
            int air = PaintGraffitiAir(root);
            int moving = PaintArenaSpinners(root, _ => 24f);    // the sign on its post
            return (layer, $"{props} loose props, {air} lamps and sprays, {moving} things turning");
        });

        // the floor's and the murals' pictures, wet paint and the pool's tiles, lit lamps, the see-through paint layer; the far ground and skyline throw no shadow
        static Renderer PaintGraffitiLook(Transform root)
        {
            var glow = MapGlowMaterial("Palette_PaintGraffiti_Glow", 1.6f);
            var gloss = MapPaintMaterial("Palette_PaintGraffiti_Gloss");
            var floor = PaintArenaFloorMaterial(PaintGraffitiName);
            var murals = PaintGraffitiMuralsMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("_glow_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_gloss_")) r.sharedMaterial = gloss;
                else if (n.EndsWith("_floor") && floor) r.sharedMaterial = floor;
                else if (n.EndsWith("_murals") && murals) r.sharedMaterial = murals;

                if (n.Contains("_shell_")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return PaintArenaLayer(root, PaintGraffitiName);
        }

        /// <summary>
        /// The sprayed surfaces' material: the murals' picture (PaintGraffiti_Murals.png, written by PaintGraffiti.py, every surface its own patch of it) on the mesh's own UVs,
        /// plain lit and matte. Null (and an error) without the picture: the walls keep the palette.
        /// </summary>
        static Material PaintGraffitiMuralsMaterial()
        {
            const string picture = Root + "/Art/Arenas/PaintGraffiti_Murals.png";
            if (!File.Exists(picture))
            {
                Debug.LogError($"[CarParty] {picture} is missing (run ArtSource/Maps/_build/PaintGraffiti.py): the murals keep the palette");
                return null;
            }
            if (!AssetImporter.GetAtPath(picture)) AssetDatabase.ImportAsset(picture);
            if (AssetImporter.GetAtPath(picture) is TextureImporter importer
                && (importer.wrapMode != TextureWrapMode.Clamp || importer.anisoLevel != 8 || importer.maxTextureSize != 4096 || !importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.CompressedHQ || importer.filterMode != FilterMode.Trilinear || !importer.sRGBTexture))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var m = MapShaderMaterial("PaintGraffiti_Murals", "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        // a clear day: the floodlights' heads lit low (MK_LAMP_), a mist of paint off the giant can's nozzle (MK_SPRAY), a pale-blue haze to the skyline
        static int PaintGraffitiAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var lamps = FindAllPrefixed(root, "MK_LAMP_");
            foreach (var mark in lamps)
            {
                var light = new GameObject("Lamp " + mark.name).AddComponent<Light>();
                light.transform.SetParent(air, true);
                light.transform.position = mark.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.95f, 0.84f);
                light.range = 34f;
                light.intensity = 30f;
                light.shadows = LightShadows.None;
            }

            var mist = CreateFxMaterial("PaintGraffitiSpray", additive: false, SoftParticleTexture());
            mist.SetColor("_BaseColor", new Color(0.96f, 0.2f, 0.62f, 0.3f));
            EditorUtility.SetDirty(mist);
            var sprays = FindAllPrefixed(root, "MK_SPRAY");
            foreach (var mark in sprays)
            {
                // out from the can's middle, level, falling away
                var outward = Vector3.ProjectOnPlane(mark.position - root.position, Vector3.up);
                var spray = PaintArenaParticles(air, "Spray " + mark.name, mark.position, mist, 60);
                spray.transform.rotation = Quaternion.LookRotation(outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward);
                var main = spray.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.05f;
                var emission = spray.emission;
                emission.rateOverTime = 14f;
                var shape = spray.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 14f;
                shape.radius = 0.08f;
                var grow = spray.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));
                PaintArenaFade(spray, 0.1f, 0.4f);
                spray.Play(true);
            }

            root.gameObject.AddComponent<DriftAtmosphere>().Within(700f).ClearToSky().Sky(SkyStyle.Day).Configure(PaintGraffitiSun, new Color(1f, 0.96f, 0.88f), 1.3f,
                new Color(0.76f, 0.86f, 0.96f), 0.0024f, new Color(0.28f, 0.52f, 0.9f),
                new Color(0.6f, 0.74f, 0.96f), new Color(0.78f, 0.8f, 0.8f), new Color(0.46f, 0.45f, 0.44f), 1f);
            return lamps.Length + sprays.Length;
        }

        /// <summary>
        /// Checks the built scene: PaintMode's contract (<see cref="CheckPaintArenaContract"/>), the walls on the square's sides with the corners rounded off,
        /// the floor's and the murals' pictures, the wet paint and the lit lamps, the sign turning about the upright.
        /// </summary>
        public static bool CheckPaintGraffiti()
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[PaintGraffiti] FAIL " + what);
            }

            Vector3 origin = PaintFactoryOrigin();
            var roots = CheckPaintArenaContract(PaintGraffitiName, PaintGraffitiScene, PaintGraffitiProps, Fail);
            var renderers = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).ToArray();
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();

            // the play edge: along each side's straight a wall on the square's edge; toward each corner the fillet, nearer than the square's corner
            // (from clear floor near the edge: 40 m out and 20 m along a side, 60 m out on a diagonal)
            float Out(Vector3 direction, float from, float along)
            {
                var start = origin + direction * from + Vector3.Cross(Vector3.up, direction) * along + Vector3.up * 3f;
                var hit = Physics.RaycastAll(start, direction, 200f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.rigidbody).OrderBy(h => h.distance).FirstOrDefault();
                return hit.collider ? from + hit.distance : float.PositiveInfinity;
            }
            float[] sides = { Out(Vector3.right, 40f, 20f), Out(Vector3.left, 40f, 20f), Out(Vector3.forward, 40f, 20f), Out(Vector3.back, 40f, 20f) };
            float[] corners = new[] { new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, -1f) }.Select(d => Out(d.normalized, 60f, 0f)).ToArray();
            float fillet = (PaintArenaHalf - PaintGraffitiCorner) * Mathf.Sqrt(2f) + PaintGraffitiCorner;
            Debug.Log($"[PaintGraffiti] Edge shape: walls {string.Join(" ", sides.Select(d => d.ToString("F2")))} m along the axes (edge {PaintArenaHalf:F0}), " +
                      $"{string.Join(" ", corners.Select(d => d.ToString("F2")))} m toward the corners (a {PaintGraffitiCorner:F0} m fillet: {fillet:F2})");
            if (sides.Any(d => Mathf.Abs(d - PaintArenaHalf) > 0.6f)) Fail("a side's wall is not on the square's edge");
            if (corners.Any(d => Mathf.Abs(d - fillet) > 1f)) Fail("a corner is not rounded off as modelled");

            var floor = renderers.FirstOrDefault(r => r.name.EndsWith("_floor"));
            var murals = renderers.FirstOrDefault(r => r.name.EndsWith("_murals"));
            if (!floor || !floor.sharedMaterial || floor.sharedMaterial.name != PaintGraffitiName + "_Floor" || !floor.sharedMaterial.GetTexture("_BaseMap")) Fail("the floor's sheet has no picture");
            var sprayed = murals && murals.sharedMaterial ? murals.sharedMaterial.GetTexture("_BaseMap") : null;
            if (!sprayed || murals.sharedMaterial.name != "PaintGraffiti_Murals" || murals.sharedMaterial.GetFloat("_Surface") > 0.5f) Fail("the murals have no picture on an opaque material");
            else
            {
                var uvs = murals.GetComponent<MeshFilter>().sharedMesh.uv;
                if (uvs.Length == 0 || uvs.Any(uv => uv.x < -0.001f || uv.y < -0.001f || uv.x > 1.001f || uv.y > 1.001f)) Fail("the murals' UVs leave their picture");
                if (sprayed.width != 4096) Fail($"the murals' picture is imported at {sprayed.width}, not 4096");
            }
            int glowing = renderers.Count(r => r.name.Contains("_glow_") && r.sharedMaterial && r.sharedMaterial.shader.name == "CarParty/Map Glow");
            int wet = renderers.Count(r => r.name.Contains("_gloss_") && r.sharedMaterial && r.sharedMaterial.shader.name == "CarParty/Map Wet Paint");
            if (glowing < 2) Fail($"{glowing} lit meshes, not the masts' and the lamps'");
            if (wet < 2) Fail($"{wet} wet-paint meshes, not the can's and the pool's");
            Debug.Log($"[PaintGraffiti] Look check: floor material {(floor && floor.sharedMaterial ? floor.sharedMaterial.name : "NONE")}, murals {(sprayed ? $"{sprayed.width} px" : "NONE")}, " +
                      $"{glowing} lit and {wet} wet-paint meshes, {all.Count(t => t.name.StartsWith("Lamp "))} lamps, {all.Count(t => t.name.StartsWith("Spray "))} sprays");

            var sign = roots.SelectMany(r => r.GetComponentsInChildren<DriftSpin>(true)).FirstOrDefault(s => s.name.Contains("_spinZ_"));
            if (!sign) Fail("the sign does not turn");
            else
            {
                var axis = sign.transform.TransformDirection(new SerializedObject(sign).FindProperty("axis").vector3Value).normalized;
                var bounds = sign.GetComponent<Renderer>().bounds;
                float off = Vector3.ProjectOnPlane(bounds.center - sign.transform.position, Vector3.up).magnitude;
                Debug.Log($"[PaintGraffiti] Sign check: turning about {axis:F2}, its middle {off:F2} m off its axis");
                if (Mathf.Abs(axis.y) < 0.99f) Fail("the sign does not turn about the upright (export axes?)");
                if (off > 1.5f) Fail("the sign swings wide of its post");
            }
            return ok;
        }
    }
}
