using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The modelled race tracks (Assets/_Game/Art/Tracks, made in Blender, see ArtSource/Tracks): set up by the same name
    /// prefixes as the city and arenas, placed far around the Playground, with gate arches on their MK_GATE_ markers and
    /// the centre line (ArtSource/Tracks/&lt;Name&gt;.path.json) for the bots.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string TracksFolder = Root + "/Art/Tracks";

        /// <summary>Shown name, model (FBX and path file name) and where its MK_TRACK_CENTER goes, clear of the rest.</summary>
        static readonly (string name, string model, Vector3 position)[] RaceTracks =
        {
            ("Kartal Geçidi", "MountainPass", new Vector3(-1500f, 0f, 0f)),
            ("Anadolu Grand Prix", "GrandPrix", new Vector3(0f, 0f, 1400f)),
            ("Ege Sahil Yolu", "CoastalRoad", new Vector3(0f, 0f, -1500f)),
        };

        const float TrackRoundTime = 240f;
        const int TrackLaps = 1;
        /// <summary>The camera sees the far side of a track (mountains, the sea) without the playground's short range.</summary>
        const float TrackCameraRange = 1500f;

        /// <summary>
        /// Puts the race tracks into the existing Playground scene (keeping everything else): replaces the playground's
        /// gates and any previous tracks, and points the race at the new ones.
        /// </summary>
        public static void AddRaceTracksToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "RaceTracks" or "RaceGates" or "RaceSpawnPoints").ToList())
                Object.DestroyImmediate(root);

            // The race and the combat race (a RaceMode too) both run on the tracks.
            var races = Object.FindObjectsByType<RaceMode>(FindObjectsSortMode.None);
            if (races.Length == 0)
            {
                Debug.LogError("[CarParty] The Playground scene has no RaceMode.");
                return;
            }
            var set = BuildRaceTracks();
            foreach (var race in races) ConfigureRaceForTracks(race, set);

            var camera = Object.FindFirstObjectByType<Camera>();
            if (camera) camera.farClipPlane = Mathf.Max(camera.farClipPlane, TrackCameraRange);

            SaveWithNetworkIds(scene, PlaygroundScenePath);
        }

        /// <summary>The race on the track set: no playground gates, one long lap.</summary>
        static void ConfigureRaceForTracks(RaceMode race, RaceTrackSet set)
        {
            var so = new SerializedObject(race);
            so.FindProperty("tracks").objectReferenceValue = set;
            so.FindProperty("checkpoints").arraySize = 0;
            so.FindProperty("gateHighlights").arraySize = 0;
            so.FindProperty("spawnPoints").arraySize = 0;
            so.FindProperty("laps").intValue = TrackLaps;
            so.FindProperty("roundTimeLimit").floatValue = TrackRoundTime;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Every track in <see cref="RaceTracks"/> under one RaceTracks root with its <see cref="RaceTrackSet"/>.</summary>
        static RaceTrackSet BuildRaceTracks()
        {
            var root = new GameObject("RaceTracks");
            var set = root.AddComponent<RaceTrackSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 0;
            var report = new List<string>();
            foreach (var (name, model, position) in RaceTracks)
            {
                string modelPath = $"{TracksFolder}/{model}.fbx";
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(modelPath))
                {
                    Debug.LogWarning($"[CarParty] Race track model missing: {modelPath}");
                    continue;
                }
                var track = BuildRaceTrack(name, model, position, root.transform);
                list.arraySize++;
                var element = list.GetArrayElementAtIndex(list.arraySize - 1);
                element.FindPropertyRelative("name").stringValue = name;
                AssignArray(element.FindPropertyRelative("gates"), track.gates);
                var halfWidths = element.FindPropertyRelative("gateHalfWidths");
                halfWidths.arraySize = track.halfWidths.Length;
                for (int i = 0; i < track.halfWidths.Length; i++) halfWidths.GetArrayElementAtIndex(i).floatValue = track.halfWidths[i];
                AssignArray(element.FindPropertyRelative("banners"), track.banners);
                AssignArray(element.FindPropertyRelative("spawns"), track.spawns);
                element.FindPropertyRelative("fallY").floatValue = track.fallY;
                var path = element.FindPropertyRelative("path");
                path.arraySize = track.path.Length;
                for (int i = 0; i < track.path.Length; i++) path.GetArrayElementAtIndex(i).vector3Value = track.path[i];
                var gatePathIndex = element.FindPropertyRelative("gatePathIndex");
                gatePathIndex.arraySize = track.gatePathIndex.Length;
                for (int i = 0; i < track.gatePathIndex.Length; i++) gatePathIndex.GetArrayElementAtIndex(i).intValue = track.gatePathIndex[i];
                report.Add($"{name} ({track.gates.Length} gates {track.halfWidths.Min() * 2f:0}-{track.halfWidths.Max() * 2f:0} m wide, " +
                           $"{track.spawns.Length} starts, {track.path.Length} path points, falls below {track.fallY:0.0})");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[CarParty] Race tracks: " + string.Join(", ", report));
            return set;
        }

        static (Transform[] gates, float[] halfWidths, Renderer[] banners, Transform[] spawns, float fallY, Vector3[] path, int[] gatePathIndex)
            BuildRaceTrack(string name, string model, Vector3 position, Transform parent)
        {
            var root = InstantiatePrefixedModel($"{TracksFolder}/{model}.fbx", model, position).transform;
            root.SetParent(parent, true);
            Physics.SyncTransforms();

            var markers = FindAllPrefixed(root, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, root)).ToArray();
            var arches = BuildRaceGates($"RaceGates_{model}", poses, halfWidths);
            arches.gates[0].parent.SetParent(root, true);

            var spawns = FindAllPrefixed(root, "MK_SPAWN_");
            var fall = FindPrefixed(root, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : arches.gates.Min(g => g.position.y) - 15f;

            var path = LoadTrackPath(model, markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(path, g.position)).ToArray();
            if (spawns.Length == 0) Debug.LogWarning($"[CarParty] {name} has no MK_SPAWN_ markers.");
            return (arches.gates, halfWidths, arches.banners, spawns, fallY, path, gatePathIndex);
        }

        /// <summary>Pillars just inside the walls either side of the gate (6-11 m from the centre).</summary>
        static float GateHalfWidth(Pose gate, Transform track)
        {
            Vector3 origin = gate.position + Vector3.up * 1f;
            Vector3 right = gate.rotation * Vector3.right;
            float nearest = float.MaxValue;
            foreach (float side in new[] { -1f, 1f })
                foreach (var hit in Physics.RaycastAll(origin, right * side, 20f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.rigidbody && hit.transform.IsChildOf(track) && hit.normal.y < 0.5f)
                        nearest = Mathf.Min(nearest, hit.distance);
            return nearest < float.MaxValue ? Mathf.Clamp(nearest - 0.7f, 6f, 11f) : 9f;
        }

        [System.Serializable]
        class TrackPathFile
        {
            public float[] gates;
            public float[] path;
        }

        /// <summary>
        /// The track's centre line from ArtSource/Tracks/&lt;model&gt;.path.json (Blender coordinates), mapped into the scene by
        /// matching its gate points to the imported gate markers.
        /// </summary>
        static Vector3[] LoadTrackPath(string model, Vector3[] gateMarkers)
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", model + ".path.json"));
            if (!File.Exists(file))
            {
                Debug.LogWarning($"[CarParty] No centre line for {model} ({file}); bots drive gate to gate.");
                return System.Array.Empty<Vector3>();
            }
            var data = JsonUtility.FromJson<TrackPathFile>(File.ReadAllText(file));
            var gates = Triples(data.gates);
            var path = Triples(data.path);
            if (gates.Length != gateMarkers.Length)
            {
                Debug.LogWarning($"[CarParty] {model}.path.json has {gates.Length} gates, the model {gateMarkers.Length}; re-export it.");
                return System.Array.Empty<Vector3>();
            }

            // Blender is Z up; the import turns its ground plane into Unity's X/Z with some flip. Try them all, keep the
            // one that lands the gates on the markers.
            System.Func<Vector3, Vector3> best = null;
            float bestError = float.MaxValue;
            foreach (bool swap in new[] { false, true })
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Vector3 Map(Vector3 b) => swap ? new Vector3(sx * b.y, b.z, sz * b.x) : new Vector3(sx * b.x, b.z, sz * b.y);
                        Vector3 offset = Vector3.zero;
                        for (int i = 0; i < gates.Length; i++) offset += gateMarkers[i] - Map(gates[i]);
                        offset /= gates.Length;
                        float error = 0f;
                        for (int i = 0; i < gates.Length; i++) error = Mathf.Max(error, Vector3.Distance(gateMarkers[i], Map(gates[i]) + offset));
                        if (error < bestError)
                        {
                            bestError = error;
                            var o = offset;
                            best = b => Map(b) + o;
                        }
                    }
            if (bestError > 1f)
            {
                Debug.LogWarning($"[CarParty] {model}'s centre line doesn't fit its gates ({bestError:0.0} m off); bots drive gate to gate.");
                return System.Array.Empty<Vector3>();
            }
            return path.Select(best).ToArray();
        }

        static Vector3[] Triples(float[] values)
        {
            var points = new Vector3[(values?.Length ?? 0) / 3];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector3(values[3 * i], values[3 * i + 1], values[3 * i + 2]);
            return points;
        }

        static int ClosestIndex(Vector3[] path, Vector3 point)
        {
            int best = 0;
            for (int i = 1; i < path.Length; i++)
                if ((path[i] - point).sqrMagnitude < (path[best] - point).sqrMagnitude) best = i;
            return best;
        }
    }
}
