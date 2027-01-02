using System.Globalization;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.EditorTools;
using CarParty.Fx;
using CarParty.TrackGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>Stills along a generated track (race or combat race) from the player's camera, always at the same places, for before and after; its load from there too.
    /// <c>-executeMethod CarParty.CombatGen.EditorTools.RoadStills.Capture -scenes Map_Race_Plains -tag before [-shots 8 | -places 0.12,0.4] [-hour Sunset] [-out folder]</c></summary>
    public static class RoadStills
    {
        public static void Capture()
        {
            ShaderUtil.allowAsyncCompilation = false;
            string tag = Argument("-tag") ?? "still";
            string folder = Path.GetFullPath(Argument("-out") ?? "ArtSource/Renders/roads");
            Directory.CreateDirectory(folder);
            var places = Argument("-places")?.Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            int shots = int.Parse(Argument("-shots") ?? "8");
            var hour = System.Enum.Parse<MapHour>(Argument("-hour") ?? "Own");
            places ??= Enumerable.Range(0, shots).Select(i => (i + 0.12f) / shots).ToArray();
            foreach (string map in (Argument("-scenes") ?? "").Split(',').Where(s => s.Length > 0))
                Debug.Log("[Load]\n" + Take(map, folder, tag, places, hour, Argument("-load") != null));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>The same for one map from the open editor: the stills, and (with <paramref name="load"/>) what each view has to draw.</summary>
        public static string Take(string map, string folder, string tag, float[] places, MapHour hour = MapHour.Own, bool load = true)
        {
            EditorSceneManager.OpenScene($"Assets/_Game/Scenes/Maps/{map}.unity", OpenSceneMode.Single);
            TrackSample[] samples;
            Transform root;
            var air = Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault();
            var race = Object.FindObjectsByType<TrackGenerator>().FirstOrDefault();
            if (race) (samples, root) = (race.Generate().samples, race.transform);
            else
            {
                var combat = Object.FindObjectsByType<CombatTrackGenerator>().First();
                (samples, root) = (combat.Generate().plan.samples, combat.transform);
                // built with the map and never saved: a search of the scene passes it by
                air = combat.GetComponentInChildren<DriftAtmosphere>();
            }
            Physics.SyncTransforms();
            MapStill.Set(air, map, hour: hour);
            var views = new System.Collections.Generic.List<(Vector3, Vector3)>();
            foreach (float at in places)
            {
                var s = samples[Mathf.Clamp((int)(at * samples.Length), 0, samples.Length - 1)];
                Vector3 p = root.TransformPoint(s.position), on = Vector3.ProjectOnPlane(root.TransformDirection(s.tangent), Vector3.up).normalized;
                var view = (p - on * 8f + Vector3.up * 3.4f, p + on * 9f + Vector3.up * 1.2f);
                views.Add(view);
                MapStill.Shoot(Path.Combine(folder, $"{map}_{at:0.000}_{tag}.jpg".Replace(',', '.')), view.Item1, view.Item2, 62f, 1280, 720);
            }
            return load ? MapLoadCount.Views(map + " " + tag, views) : map;
        }

        static string Argument(string name)
        {
            var all = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }
    }
}
