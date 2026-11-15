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
    /// SAVAŞ YARIŞI "Askeri Poligon" (docs/MapPlan.md 3.5 #1): Map_Combat_Poligon, a dusty steppe proving ground at hard
    /// noon, from ArtSource/Maps/_build/CombatPoligon.py's whole-scene model (Art/Arenas/CombatPoligon.fbx) and centre
    /// line (ArtSource/Tracks/CombatPoligon.path.json):
    /// <list type="bullet">
    /// <item>A winding circuit, 4.7 km, 21 corners, no straight over ~410 m (v2; v1 was a 2.64 km rectangle): the 408 m start
    /// straight past the firing range's berm with target dummies sliding across the road, two fast kinks, the long SE
    /// sweeper, an S-bend onto the ammunition-store straight (tumbleweeds blow across it), the NE hairpin (radius 35), the
    /// hangar straight with the hangar split and the tank-hull chicane, the NW sweeper, the esses down the west side, the
    /// tank-park straight and two lefts back to the start. 17 gates about 265 m apart (455 m across the split).</item>
    /// <item>The split: straight on through the hangar (15 m lane with an S-bend, dark, no boxes, 51 m shorter) or round
    /// it on the 18 m bypass (the bots' line, with the boxes). Gates stand before and after the split, so either way
    /// counts.</item>
    /// <item>Safety: 1.4 m concrete rails, their colliders to 5 m; the terrain has no collider, so a car thrown over
    /// them falls to the track's fallY (MK_FALL_Y, 10 m under the road) and the race puts it back at its last gate; a
    /// KillVolume trigger 30 m down marks the world's floor.</item>
    /// <item>Life (<see cref="CombatPoligonShow"/>, <see cref="DriftTumbleweeds"/>); the dummies are props, nothing happens
    /// when one is hit.</item>
    /// </list>
    /// The combat race alone plays here (its MapLinks entry fills <c>CombatRaceMode.tracks</c>; the race's list is untouched).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CombatPoligonVersion = 2;
        public const string CombatPoligonSceneName = "Map_Combat_Poligon";
        const string CombatPoligonStampPrefix = "CombatPoligon #";
        const string CombatPoligonModel = "CombatPoligon"; // the model's and the centre line's file name
        const string CombatPoligonTrackName = "Askeri Poligon";
        // Where the model's middle goes: this map's scene is alone with the Playground, clear of what stays there.
        static readonly Vector3 CombatPoligonPosition = new(1500f, 0f, 0f);

        static string CombatPoligonModelPath => $"{Root}/Art/Arenas/{CombatPoligonModel}.fbx";

        static string CombatPoligonPathFile =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", CombatPoligonModel + ".path.json"));

        static string CombatPoligonStamp()
        {
            var md5 = System.Security.Cryptography.MD5.Create();
            string Sum(string p) => File.Exists(p) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(p))) : "-";
            return Hash128.Compute($"{Sum(CombatPoligonModelPath)}|{Sum(CombatPoligonPathFile)}|v{CombatPoligonVersion}").ToString().Substring(0, 10);
        }

        /// <summary>The map's scene is missing or older than its model (or this builder).</summary>
        public static bool CombatPoligonOutOfDate()
        {
            if (!File.Exists(CombatPoligonModelPath) || !File.Exists(CombatPoligonPathFile)) return false;
            string path = $"{MapsFolder}/{CombatPoligonSceneName}.unity";
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + CombatPoligonStampPrefix + CombatPoligonStamp());
        }

        /// <summary>The upkeep: the map rebuilt when its model changed; the open scenes put back.</summary>
        public static void BuildCombatPoligonIfOutOfDate()
        {
            if (!CombatPoligonOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCombatPoligon();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Combat/Rebuild Askeri Poligon")]
        public static void BuildCombatPoligon()
        {
            string path = $"{MapsFolder}/{CombatPoligonSceneName}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject(CombatPoligonStampPrefix + CombatPoligonStamp());

            // The track set, as the race's scenes have it: one entry, the model under the root.
            var setRoot = new GameObject("RaceTracks");
            var set = setRoot.AddComponent<RaceTrackSet>();
            var model = InstantiatePrefixedModel(CombatPoligonModelPath, CombatPoligonModel, CombatPoligonPosition).transform;
            model.SetParent(setRoot.transform, true);
            Physics.SyncTransforms();

            var markers = FindAllPrefixed(model, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, model)).ToArray();
            var arches = BuildRaceGates($"RaceGates_{CombatPoligonModel}", poses, halfWidths);
            arches.gates[0].parent.SetParent(model, true);
            var spawns = FindAllPrefixed(model, "MK_SPAWN_");
            var fall = FindPrefixed(model, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : arches.gates.Min(g => g.position.y) - 10f;
            var line = LoadTrackPath(CombatPoligonModel, markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(line, g.position)).ToArray();

            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = CombatPoligonTrackName;
            AssignArray(element.FindPropertyRelative("gates"), arches.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = halfWidths.Length;
            for (int i = 0; i < halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), arches.banners);
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("fallY").floatValue = fallY;
            var pathProperty = element.FindPropertyRelative("path");
            pathProperty.arraySize = line.Length;
            for (int i = 0; i < line.Length; i++) pathProperty.GetArrayElementAtIndex(i).vector3Value = line[i];
            var indices = element.FindPropertyRelative("gatePathIndex");
            indices.arraySize = gatePathIndex.Length;
            for (int i = 0; i < gatePathIndex.Length; i++) indices.GetArrayElementAtIndex(i).intValue = gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            CombatPoligonLife(model);

            // The floor of the world: a big trigger far under the road (the race's fall check is well above it).
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(model, false);
            kill.transform.localPosition = Vector3.down * 30f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(5000f, 10f, 4000f);

            // Hard noon on the steppe: the sun nearly overhead and pale, short shadows, a tan dust haze closing the far
            // hills, a washed-out sky, warm light thrown up from the dust.
            model.gameObject.AddComponent<DriftAtmosphere>().Within(1700f).ClearToSky().Configure(new Vector3(74f, -35f, 0f), new Color(1f, 0.96f, 0.86f), 1.6f,
                new Color(0.82f, 0.76f, 0.62f), 0.0011f, new Color(0.74f, 0.78f, 0.78f),
                new Color(0.62f, 0.7f, 0.82f), new Color(0.86f, 0.78f, 0.64f), new Color(0.56f, 0.47f, 0.34f), 0.95f);

            // The map's link into the Playground's combat race: its track set (the race's own list stays on its tracks).
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(CombatRaceMode).FullName}, {typeof(CombatRaceMode).Assembly.GetName().Name}",
                    field = "tracks",
                    values = new Object[] { set },
                },
            });
            EditorUtility.SetDirty(links);

            string report = $"{markers.Length} gates, {spawns.Length} starts, {line.Length} path points, falls below {fallY:0.0}";
            SaveWithNetworkIds(scene, path);

            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == path);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            Debug.Log($"[CarParty] {CombatPoligonSceneName} built ({CombatPoligonTrackName}): {report}.");
        }

        static Transform CombatPoligonPart(Transform model, string name) =>
            model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>A part of the model that moves: out of the static batch.</summary>
        static Transform CombatPoligonMoving(Transform model, string name)
        {
            var part = CombatPoligonPart(model, name);
            if (part) GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
            else Debug.LogWarning($"[CarParty] {CombatPoligonModel}: no {name} in the model.");
            return part;
        }

        static Transform[] CombatPoligonMovingAll(Transform model, string prefix) =>
            FindAllPrefixed(model, prefix).Select(t => CombatPoligonMoving(model, t.name)).ToArray();

        static void CombatPoligonLife(Transform model)
        {
            var dummies = new List<CombatPoligonShow.Dummy>();
            // Each rail at its own pace, so the three never line up into one gap. Rail 1 has one dummy, the others two
            // (names as CombatPoligon.py's: DECO_CombatPoligonTarget_<rail>_<dummy>).
            float[] periods = { 7f, 9.5f, 8.2f };
            for (int rail = 1; rail <= periods.Length; rail++)
            {
                var a = FindPrefixed(model, $"MK_TARGET_RAIL_{rail}_A");
                var b = FindPrefixed(model, $"MK_TARGET_RAIL_{rail}_B");
                if (!a || !b) continue;
                int count = rail == 1 ? 1 : 2;
                for (int slot = 0; slot < count; slot++)
                {
                    var trolley = CombatPoligonMoving(model, $"DECO_CombatPoligonTarget_{rail}_{slot + 1}");
                    var board = CombatPoligonMoving(model, $"DECO_CombatPoligonTargetBoard_{rail}_{slot + 1}");
                    if (!trolley || !board) continue;
                    dummies.Add(new CombatPoligonShow.Dummy
                    {
                        trolley = trolley, board = board, from = a.position, to = b.position, period = periods[rail - 1],
                        slot = slot, slots = count, boardRest = board.rotation,
                    });
                }
            }

            // Hangar lamps: the model's light panels glow, a point light under each. The noon's ambient stays out of the
            // dark inside only by the dark faces, so the lamps are modest.
            var lampMaterial = CreateMaterial("CombatPoligonLamp", new Color(1f, 0.87f, 0.5f), 0.3f);
            lampMaterial.EnableKeyword("_EMISSION");
            lampMaterial.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.45f) * 2.2f);
            lampMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(lampMaterial);
            var glow = CombatPoligonPart(model, "DECO_CombatPoligon_glow_lamps");
            if (glow && glow.TryGetComponent(out Renderer glowRenderer))
            {
                glowRenderer.sharedMaterial = lampMaterial;
                glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var lampRoot = new GameObject("HangarLamps").transform;
            lampRoot.SetParent(model, false);
            var lamps = FindAllPrefixed(model, "MK_LAMP_").Select(marker =>
            {
                var light = new GameObject(marker.name.Replace("MK_", "Light_")).AddComponent<Light>();
                light.transform.SetParent(lampRoot, false);
                light.transform.position = marker.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.86f, 0.6f);
                light.range = 22f;
                light.intensity = 26f;
                light.shadows = LightShadows.None;
                return light;
            }).ToArray();

            // The mast's red light: a small glowing ball over its top.
            Renderer mastBall = null;
            var mastMarker = FindPrefixed(model, "MK_MAST_LIGHT");
            if (mastMarker)
            {
                var red = CreateMaterial("CombatPoligonMastLight", new Color(0.9f, 0.1f, 0.06f), 0.3f);
                red.EnableKeyword("_EMISSION");
                red.SetColor("_EmissionColor", new Color(1f, 0.12f, 0.06f) * 3f);
                red.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(red);
                var ball = CreateVisual(PrimitiveType.Sphere, "MastLight", model, Vector3.zero, Quaternion.identity, Vector3.one * 1.1f, red);
                ball.transform.position = mastMarker.position + Vector3.up * 0.4f;
                mastBall = ball.GetComponent<Renderer>();
                mastBall.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var heli = CombatPoligonMoving(model, "DECO_CombatPoligonHeli");
            var heliCentre = FindPrefixed(model, "MK_HELI_CENTER");
            var show = model.gameObject.AddComponent<CombatPoligonShow>();
            show.Setup(dummies.ToArray(), CombatPoligonMoving(model, "DECO_CombatPoligonRadar"),
                CombatPoligonMovingAll(model, "DECO_CombatPoligonBeacon_"), CombatPoligonMovingAll(model, "DECO_CombatPoligonFlag_"),
                heli, CombatPoligonMoving(model, "DECO_CombatPoligonHeliRotor"),
                heliCentre ? heliCentre.position : model.position + Vector3.up * 46f, 420f, lamps, mastBall);
            EditorUtility.SetDirty(show);

            // Tumbleweeds blown across the ammunition-store straight (it runs north): their root's Z (the span they travel) square across the road.
            var weeds = CombatPoligonMovingAll(model, "DECO_CombatPoligonWeed_");
            var weedsMarker = FindPrefixed(model, "MK_WEEDS");
            if (weeds.Length > 0 && weedsMarker)
            {
                var weedRoot = new GameObject("Tumbleweeds").transform;
                weedRoot.SetParent(model, false);
                weedRoot.SetPositionAndRotation(weedsMarker.position, Quaternion.Euler(0f, 90f, 0f));
                foreach (var weed in weeds)
                {
                    weed.SetParent(weedRoot, false);
                    if (weed.TryGetComponent(out Renderer weedRenderer)) weedRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                var blow = weedRoot.gameObject.AddComponent<DriftTumbleweeds>();
                blow.Configure(110f, 180f, 6f);
                EditorUtility.SetDirty(blow);
            }
        }
    }
}
