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
    /// <summary>PARK USTASI's Map_Park_Airport: an airport's car park by day, built from ParkAirport.fbx with hall view, gate rig, its own materials and map links</summary>
    public static partial class PrototypeBuilder
    {
        const int ParkAirportVersion = 1;
        public const string ParkAirportScene = "Map_Park_Airport";
        const string ParkAirportModelPath = Root + "/Art/Arenas/ParkAirport.fbx";
        const string ParkAirportStampPrefix = "ParkAirport #";
        const string ParkAirportStills = "Recordings/ParkAirport";

        // ParkingMode.center: its fall check and every map work round it
        static readonly Vector3 ParkAirportOrigin = new(-1200f, 300f, 2400f);

        // lot extent from its middle (ParkAirport.py XW, YW, WALL_T, CH). Unity x = Blender -x, z = -y:
        // the fence's outer face on three sides, the terminal's front (just before its fins) on -Z, the cut corners on +Z
        const float ParkAirportHalfX = 88.7f, ParkAirportSouthZ = 56.7f, ParkAirportNorthZ = 56.5f, ParkAirportCorner = 16f;
        // the road's way in, shut: its middle on the -X fence and its width (ParkAirport.py ENTRY_Y0, ENTRY_Y1)
        const float ParkAirportEntryZ = 22f, ParkAirportEntryWidth = 10f;

        // a clear midday, the sun from behind the lot onto the terminal's front
        static readonly Vector3 ParkAirportSun = new(50f, 200f, 0f);
        static readonly Color ParkAirportSunColour = new(1f, 0.96f, 0.86f);
        static readonly Color ParkAirportHaze = new(0.72f, 0.82f, 0.94f);
        static readonly Color ParkAirportSky = new(0.36f, 0.62f, 0.95f);
        static readonly Color ParkAirportAmbientSky = new(0.6f, 0.76f, 0.98f), ParkAirportAmbientEquator = new(0.86f, 0.86f, 0.8f),
            ParkAirportAmbientGround = new(0.42f, 0.42f, 0.4f);
        const float ParkAirportSunIntensity = 1.6f, ParkAirportFog = 0.00095f;

        static string ParkAirportPath => $"{MapsFolder}/{ParkAirportScene}.unity";

        static string ParkAirportStamp()
        {
            var bytes = File.Exists(ParkAirportModelPath) ? File.ReadAllBytes(ParkAirportModelPath) : new byte[0];
            string hash = System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            return Hash128.Compute(hash + "|v" + ParkAirportVersion).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / another version</summary>
        public static bool ParkAirportOutOfDate()
        {
            if (!File.Exists(ParkAirportModelPath)) return false;
            return !File.Exists(ParkAirportPath) || !File.ReadAllText(ParkAirportPath).Contains("m_Name: " + ParkAirportStampPrefix + ParkAirportStamp());
        }

        public static void BuildParkAirportIfOutOfDate()
        {
            if (!ParkAirportOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkAirportScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Havalimanı Otoparkı")]
        public static void BuildParkAirport()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildParkAirportScene();
        }

        static void BuildParkAirportScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(ParkAirportModelPath, "ParkAirport", ParkAirportOrigin);
            new GameObject(ParkAirportStampPrefix + ParkAirportStamp());

            var hall = root.AddComponent<ParkingHallView>();
            ParkAirportHall(hall);
            ParkAirportCage(root.transform);
            ParkAirportLook(root);
            var gates = ParkAirportGates(root.transform);

            Transform Moving(string name)
            {
                var t = FindPrefixed(root.transform, name);
                if (t) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                return t;
            }
            var jet = Moving("DECO_ParkAirportJet");
            var from = FindPrefixed(root.transform, "MK_JET_START");
            var toward = FindPrefixed(root.transform, "MK_JET_END");
            var beacon = Moving("DECO_ParkAirport_glow_beacon");
            var rig = new GameObject("ParkAirportRig").AddComponent<ParkAirportRig>();
            rig.transform.SetParent(root.transform, false);
            rig.Configure(hall, gates, Moving("DECO_ParkAirportRadar"), Moving("DECO_ParkAirportSock"), beacon ? beacon.GetComponent<Renderer>() : null, jet,
                from ? from.position : root.transform.position, toward ? toward.position : root.transform.position + Vector3.right,
                from ? Vector3.ProjectOnPlane(from.forward, Vector3.up).normalized : Vector3.forward);
            EditorUtility.SetDirty(rig);

            // floor of the world: big trigger far below
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root.transform, false);
            kill.transform.position = ParkAirportOrigin + Vector3.down * 30f;
            kill.layer = 2; // Ignore Raycast
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(900f, 10f, 900f);

            string component = $"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "hall", values = new Object[] { hall } },
            });
            EditorUtility.SetDirty(links);

            ParkAirportValidate(hall, gates);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int bays = hall.Bays.Length, starts = hall.Starts.Length;
            SaveWithNetworkIds(scene, ParkAirportPath);
            Debug.Log($"[CarParty] {ParkAirportScene} built: {bays} bays, {starts} starts, {gates.Length} gates.");
        }

        // bays and starts from markers, one unbatched lamp a bay
        static void ParkAirportHall(ParkingHallView hall)
        {
            var root = hall.transform;
            var lampMaterial = ParkAirportLampMaterial();
            var bays = FindAllPrefixed(root, "MK_BAY_");
            var lamps = FindAllPrefixed(root, "DECO_ParkAirportBayLamp_");
            if (bays.Length == 0 || bays.Length != lamps.Length)
                throw new System.InvalidOperationException($"ParkAirport: {bays.Length} bays, {lamps.Length} lamps.");
            hall.Bays = new ParkingHallView.Bay[bays.Length];
            for (int i = 0; i < bays.Length; i++)
            {
                var renderer = lamps[i].GetComponent<Renderer>();
                renderer.sharedMaterial = lampMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(lamps[i].gameObject, 0);
                hall.Bays[i] = new ParkingHallView.Bay
                {
                    position = root.InverseTransformPoint(bays[i].position),
                    into = root.InverseTransformDirection(Vector3.ProjectOnPlane(bays[i].forward, Vector3.up).normalized),
                    indicators = new[] { renderer },
                };
            }
            var starts = FindAllPrefixed(root, "MK_SPAWN_");
            hall.Starts = starts.Select(s => new ParkingHallView.StartPose
            {
                position = root.InverseTransformPoint(s.position),
                forward = root.InverseTransformDirection(Vector3.ProjectOnPlane(s.forward, Vector3.up).normalized),
            }).ToArray();
            EditorUtility.SetDirty(hall);
        }

        // keeps everyone in: floor slab, wall shell, the shut way in, sky lid
        static void ParkAirportCage(Transform root)
        {
            void Box(string name, Vector3 local, Vector3 size, bool seen = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = local;
                go.AddComponent<BoxCollider>().size = size;
                if (!seen) go.AddComponent<CameraPassThrough>();
            }

            float middleZ = (ParkAirportSouthZ - ParkAirportNorthZ) * 0.5f, lengthZ = ParkAirportSouthZ + ParkAirportNorthZ;
            // top just under the mesh floor, only matters to what got through it
            Box("FloorSlab", new Vector3(0f, -2.03f, middleZ), new Vector3(ParkAirportHalfX * 2f + 2f, 4f, lengthZ + 2f), seen: true);
            const float T = 2f, H = 40f;
            float y = H * 0.5f - 1f;
            Box("Shell +X", new Vector3(ParkAirportHalfX + T * 0.5f, y, middleZ), new Vector3(T, H, lengthZ + T * 2f));
            Box("Shell -X", new Vector3(-ParkAirportHalfX - T * 0.5f, y, middleZ), new Vector3(T, H, lengthZ + T * 2f));
            Box("Shell +Z", new Vector3(0f, y, ParkAirportSouthZ + T * 0.5f), new Vector3(ParkAirportHalfX * 2f, H, T));
            Box("Shell -Z", new Vector3(0f, y, -ParkAirportNorthZ - T * 0.5f), new Vector3(ParkAirportHalfX * 2f, H, T));
            // The cut corners on +Z (the fence from (88, 40) to (72, 56)): nobody lands in the triangle behind them.
            float inner = ParkAirportHalfX - 0.7f, far = ParkAirportSouthZ - 0.7f;
            foreach (float sx in new[] { 1f, -1f })
            {
                Vector3 a = new(sx * inner, 0f, far - ParkAirportCorner), b = new(sx * (inner - ParkAirportCorner), 0f, far);
                Vector3 along = (b - a).normalized, outward = new Vector3(sx, 0f, 1f).normalized;
                var corner = new GameObject("Shell corner");
                corner.transform.SetParent(root, false);
                corner.transform.localPosition = (a + b) * 0.5f + outward * (0.7f + T * 0.5f) + Vector3.up * y;
                corner.transform.localRotation = Quaternion.LookRotation(along);
                corner.AddComponent<BoxCollider>().size = new Vector3(T, H, (b - a).magnitude + 3f);
                corner.AddComponent<CameraPassThrough>();
            }
            // The gap the road comes in by, shut at the fence's line behind its bollards.
            Box("Entry barrier", new Vector3(-ParkAirportHalfX + 0.35f, 6f, ParkAirportEntryZ), new Vector3(0.7f, 12f, ParkAirportEntryWidth + 0.6f));
            // named so the hall view adds no 5.2 m garage ceiling
            Box("CeilingCollision", new Vector3(0f, 26f, middleZ), new Vector3(ParkAirportHalfX * 2f + 4f, 2f, lengthZ + 4f));
        }

        // the zone's gates: each arm, its signals, and the wall the rig puts across it while it is shut
        static ParkAirportRig.Gate[] ParkAirportGates(Transform root)
        {
            var gates = new List<ParkAirportRig.Gate>();
            foreach (var marker in FindAllPrefixed(root, "MK_GATE_"))
            {
                string key = marker.name.Substring("MK_GATE_".Length, 1);
                Vector3 across = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
                Vector3 opening = Vector3.Cross(Vector3.up, across);
                var boom = FindPrefixed(root, "DECO_ParkAirport_boom_" + key);
                var stop = FindPrefixed(root, "DECO_ParkAirport_glow_stop_" + key);
                var go = FindPrefixed(root, "DECO_ParkAirport_glow_go_" + key);
                foreach (var t in new[] { boom, stop, go })
                    if (t) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                var block = new GameObject("Gate block " + key);
                block.transform.SetParent(root, false);
                block.transform.SetPositionAndRotation(marker.position + Vector3.up * 1.5f, Quaternion.LookRotation(across));
                var box = block.AddComponent<BoxCollider>();
                box.size = new Vector3(6.4f, 3f, 0.4f);
                block.AddComponent<CameraPassThrough>();

                float side = boom ? Vector3.Dot(marker.position - boom.position, opening) : 1f;
                gates.Add(new ParkAirportRig.Gate
                {
                    boom = boom,
                    armAlong = opening * (side >= 0f ? 1f : -1f),
                    block = box,
                    stop = stop ? stop.GetComponent<Renderer>() : null,
                    go = go ? go.GetComponent<Renderer>() : null,
                    // the two gates on the long fences open together, the two on the short ones half a timetable later: one pair is always open
                    offset = key is "N" or "S" ? 0f : ParkAirportRig.Period * 0.5f,
                });
            }
            return gates.ToArray();
        }

        // one lamp material for every bay (the hall view colours each by a property block)
        static Material ParkAirportLampMaterial()
        {
            var m = MapShaderMaterial("ParkAirport_BayLamp", "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // the map's own materials, each an asset beside the model so its shader goes into the build with the scene
        static void ParkAirportLook(GameObject root)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);

            // the lot: the palette's own surfaces as everywhere, weathered harder and bleached by the sun
            var asphalt = MapShaderMaterial("ParkAirport_Asphalt", "CarParty/Surface Triplanar");
            asphalt.CopyPropertiesFromMaterial(PaletteMaterial());
            asphalt.SetColor("_BaseColor", new Color(1.12f, 1.1f, 1.05f));
            asphalt.SetFloat("_Weathering", 1.5f);
            asphalt.SetFloat("_MacroShade", 0.3f);
            EditorUtility.SetDirty(asphalt);

            var glass = MapShaderMaterial("ParkAirport_Glass", "CarParty/Park Airport Glass");
            glass.SetTexture("_BaseMap", palette);
            glass.SetColor("_BaseColor", Color.white);
            glass.SetColor("_ZenithColor", new Color(0.22f, 0.46f, 0.84f));
            glass.SetColor("_HorizonColor", new Color(0.72f, 0.85f, 0.97f));
            glass.SetColor("_GroundColor", new Color(0.33f, 0.34f, 0.36f));

            var tarmac = MapShaderMaterial("ParkAirport_Tarmac", "CarParty/Park Airport Tarmac");
            tarmac.SetTexture("_BaseMap", palette);
            tarmac.SetColor("_BaseColor", Color.white);
            tarmac.SetColor("_MirageColor", Color.Lerp(ParkAirportHaze, Color.white, 0.25f));

            // gloss paint for the airliners and the terminal's roof: the wet paint shader, still
            var paint = MapPaintMaterial("ParkAirport_Paint");
            paint.SetFloat("_Smoothness", 0.86f);
            paint.SetFloat("_FlowSpeed", 0f);
            paint.SetFloat("_RippleStrength", 0f);
            paint.SetFloat("_Runs", 0f);
            paint.SetFloat("_Sheen", 0.3f);
            paint.SetFloat("_Rim", 0.22f);

            var glow = MapGlowMaterial("ParkAirport_Glow", 1.8f);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool shines = n.Contains("_glow_"), glazed = n.Contains("_glass_");
                if (n == "ROAD_ParkAirport_floor") r.sharedMaterial = asphalt;
                else if (glazed) r.sharedMaterial = glass;
                else if (shines) r.sharedMaterial = glow;
                else if (n.Contains("_paint_") || n.StartsWith("DECO_ParkAirportJet")) r.sharedMaterial = paint;
                else if (n == "DECO_ParkAirport_env_tarmac") r.sharedMaterial = tarmac;

                bool flat = n.StartsWith("DECO_ParkAirport_env_") || n == "DECO_ParkAirport_paint" || n == "DECO_ParkAirport_decals"
                            || n == "DECO_ParkAirport_marks" || n == "DECO_ParkAirport_seams";
                if (shines || glazed || flat) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            root.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Sky(SkyStyle.Day).Configure(ParkAirportSun, ParkAirportSunColour, ParkAirportSunIntensity,
                ParkAirportHaze, ParkAirportFog, ParkAirportSky, ParkAirportAmbientSky, ParkAirportAmbientEquator, ParkAirportAmbientGround, 1.05f);
        }

        // numbers once more in the built scene: floor under starts and bays, lamps at the bays' heads, every gate with its parts
        static void ParkAirportValidate(ParkingHallView hall, ParkAirportRig.Gate[] gates)
        {
            Physics.SyncTransforms();
            var root = hall.transform;
            int problems = 0;
            void Bad(string what)
            {
                problems++;
                Debug.LogError("[CarParty] " + ParkAirportScene + ": " + what);
            }
            foreach (var s in hall.Starts)
                if (!Physics.Raycast(root.TransformPoint(s.position) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"start {s.position} has no floor");
            foreach (var b in hall.Bays)
            {
                if (!Physics.Raycast(root.TransformPoint(b.position) + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
                    Bad($"bay {b.position} has no floor");
                if (Mathf.Abs(b.into.y) > 0.01f || b.into.sqrMagnitude < 0.9f) Bad($"bay {b.position} leans: {b.into}");
                // lamp stands at the bay's head, else the marker's forward is wrong
                Vector3 toLamp = root.InverseTransformPoint(b.indicators[0].transform.position) - b.position;
                if (Vector3.Dot(toLamp, b.into) < 2f) Bad($"bay {b.position} points away from its head: {b.into}");
            }
            if (gates.Length != 4) Bad($"{gates.Length} gates, not 4");
            foreach (var g in gates)
                if (!g.boom || !g.stop || !g.go || !g.block) Bad("a gate lacks its arm, signals or wall");
            foreach (string shader in new[] { "CarParty/Park Airport Glass", "CarParty/Park Airport Tarmac" })
                if (!Shader.Find(shader)) Bad($"shader {shader} is missing");
            if (problems == 0) Debug.Log($"[CarParty] {ParkAirportScene}: starts and bays on the floor, gates whole.");
        }

        /// <summary>Batch mode entry: builds the scene if its model changed, then renders three stills of it into Recordings/ParkAirport (outside Assets)</summary>
        public static void ParkAirportStillsFromCommandLine()
        {
            BuildParkAirportIfOutOfDate();
            if (!File.Exists(ParkAirportPath))
            {
                Debug.LogError("[CarParty] ParkAirport stills: the scene was not built.");
                return;
            }
            EditorSceneManager.OpenScene(ParkAirportPath, OpenSceneMode.Single);
            var root = Object.FindAnyObjectByType<ParkingHallView>().transform;
            Directory.CreateDirectory(ParkAirportStills);

            // the map's light is put on by DriftAtmosphere in play; here its numbers by hand (nothing of this is saved)
            var sun = new GameObject("Stills sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(ParkAirportSun);
            sun.color = ParkAirportSunColour;
            sun.intensity = ParkAirportSunIntensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ParkAirportHaze;
            RenderSettings.fogDensity = ParkAirportFog;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ParkAirportAmbientSky;
            RenderSettings.ambientEquatorColor = ParkAirportAmbientEquator;
            RenderSettings.ambientGroundColor = ParkAirportAmbientGround;

            // gate N as it stands open (the rig's turn: about the arm's side axis), its stop signal off; the others shut, their go signals off
            foreach (var marker in FindAllPrefixed(root, "MK_GATE_"))
            {
                string key = marker.name.Substring("MK_GATE_".Length, 1);
                var boom = FindPrefixed(root, "DECO_ParkAirport_boom_" + key);
                var stop = FindPrefixed(root, "DECO_ParkAirport_glow_stop_" + key);
                var go = FindPrefixed(root, "DECO_ParkAirport_glow_go_" + key);
                bool open = key == "N";
                if (stop) stop.GetComponent<Renderer>().enabled = !open;
                if (go) go.GetComponent<Renderer>().enabled = open;
                if (!open || !boom) continue;
                Vector3 opening = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized);
                Vector3 along = opening * (Vector3.Dot(marker.position - boom.position, opening) >= 0f ? 1f : -1f);
                boom.rotation = Quaternion.AngleAxis(86f, Vector3.Cross(along, Vector3.up)) * boom.rotation;
            }

            var camera = new GameObject("Stills camera").AddComponent<Camera>();
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 2600f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.Lerp(ParkAirportSky, ParkAirportHaze, 0.45f);
            void Shot(string name, Vector3 from, Vector3 at, float fov)
            {
                camera.fieldOfView = fov;
                camera.transform.position = root.TransformPoint(from);
                camera.transform.LookAt(root.TransformPoint(at));
                const int w = 960, h = 540;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(ParkAirportStills, name + ".png"), tex.EncodeToPNG());
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
            // local: x = Blender -x, z = Blender -y (the terminal toward -z)
            Shot("1_overview", new Vector3(-78f, 40f, 108f), new Vector3(8f, 0f, -28f), 55f);
            Shot("2_driver", new Vector3(20f, 2.6f, 13.5f), new Vector3(-8f, 5f, -45f), 62f);
            Shot("3_gate", new Vector3(-33f, 2.8f, -25f), new Vector3(-44f, 1.5f, -16f), 52f);
            Debug.Log($"[CarParty] ParkAirport stills written to {ParkAirportStills}.");
        }
    }
}
