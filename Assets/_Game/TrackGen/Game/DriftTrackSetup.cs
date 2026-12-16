using System.Collections.Generic;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// After every build, makes a generated track a drift map: impact surfaces and the start's paint. The drift mode itself
    /// reads its course from <see cref="DriftCourses"/> by the scene's name, so the track's line must be that course's
    /// (the editor's DriftTracks lays it) and the generator must stand at the mode's centre.
    /// </summary>
    [DisallowMultipleComponent]
    public class DriftTrackSetup : MonoBehaviour, ITrackBuildStep
    {
        const string RootName = "Drift";
        const int GridSlots = 8;

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            TrackRaceSetup.TagImpacts(result);

            var generated = generator.transform.Find(TrackGenerator.GeneratedRootName);
            var old = generated ? generated.Find(RootName) : null;
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            var course = DriftCourses.ForScene(gameObject.scene.name);
            if (!generated || result.samples == null || result.samples.Length == 0) return;

            var root = new GameObject(RootName).transform;
            root.SetParent(generated, false);
            Physics.SyncTransforms(); // the paint measures the road just built
            var start = result.samples[0];
            var gate = Marker(root, "Start", start, 0f);
            // where DriftMode.GetSpawnPose stands the cars
            float spacing = course?.GridSpacing ?? 1f, column = (course?.Width ?? start.widthLeft + start.widthRight) * 0.22f;
            var slots = new List<Transform>();
            var line = new TrackLine(result.samples, true, result.length);
            for (int i = 0; i < GridSlots; i++)
            {
                int at = DebrisPlanner.Advance(line, 0, -(6f + i / 2 * 9f) * spacing);
                slots.Add(Marker(root, $"Slot_{i + 1}", result.samples[at], i % 2 == 0 ? -column : column));
            }
            RaceGateKit.StartPaint(root, gate, start.widthLeft, start.widthRight, slots);
        }

        static Transform Marker(Transform root, string name, TrackSample sample, float lateral)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root, false);
            marker.SetLocalPositionAndRotation(sample.PointAt(lateral), Quaternion.LookRotation(sample.tangent, Vector3.up));
            return marker;
        }
    }
}
