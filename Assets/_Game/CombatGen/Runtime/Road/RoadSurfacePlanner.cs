using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    public enum RoadSurface : byte
    {
        Asphalt = 0,
        Dirt = 1,
    }

    public enum RoadSurfaceMode
    {
        Asphalt,
        Dirt,
        Mixed,
    }

    [Serializable]
    public class RoadSurfaceSettings
    {
        public RoadSurfaceMode mode = RoadSurfaceMode.Mixed;
        [Tooltip("Mixed: each stretch of one surface is this long (m), so the road does not flicker between them.")]
        [Range(100f, 2000f)] public float minBlock = 320f;
        [Range(100f, 3000f)] public float maxBlock = 780f;
        [Tooltip("Mixed: the start straight is asphalt, this far either side of the line (m).")]
        public bool asphaltStart = true;
        [Range(0f, 600f)] public float startAsphalt = 240f;

        [Header("Seams")]
        [Tooltip("Where dirt meets asphalt, the dirt runs on over the asphalt for about this far (m), fading out raggedly.")]
        [Range(2f, 60f)] public float seamSpread = 12f;
        [Tooltip("Earth carried on in the wheel tracks, about this far over the asphalt (m).")]
        [Range(2f, 120f)] public float seamTracks = 30f;
    }

    /// <summary>Which surface the road has at each sample: one for the whole map, or long blocks of each.</summary>
    public static class RoadSurfacePlanner
    {
        public static RoadSurface[] Plan(TrackLine line, RoadSurfaceSettings settings, int seed)
        {
            int n = line.Count;
            var result = new RoadSurface[n];
            if (settings.mode != RoadSurfaceMode.Mixed)
            {
                var only = settings.mode == RoadSurfaceMode.Dirt ? RoadSurface.Dirt : RoadSurface.Asphalt;
                for (int i = 0; i < n; i++) result[i] = only;
                return result;
            }

            var random = CombatSeed.Random(seed, "surface");
            var surface = settings.asphaltStart ? RoadSurface.Asphalt : (RoadSurface)random.Next(2);
            float min = Mathf.Min(settings.minBlock, settings.maxBlock), max = Mathf.Max(settings.minBlock, settings.maxBlock);
            float blockEnd = random.Range(min, max);
            for (int i = 0; i < n; i++)
            {
                float s = line.samples[i].distance;
                // a short last block would sit right before the start: the start's surface runs on instead
                if (s >= blockEnd && line.length - s > min * 0.5f)
                {
                    surface = surface == RoadSurface.Asphalt ? RoadSurface.Dirt : RoadSurface.Asphalt;
                    blockEnd = s + random.Range(min, max);
                }
                result[i] = surface;
            }
            if (settings.asphaltStart)
                for (int i = 0; i < n; i++)
                {
                    float s = line.samples[i].distance;
                    if (Mathf.Min(s, line.length - s) < settings.startAsphalt) result[i] = RoadSurface.Asphalt;
                }
            // a stretch the start cut short is not worth its two seams
            foreach (var (from, to, kind) in Runs(result))
            {
                if (kind == RoadSurface.Asphalt) continue;
                float length = line.samples[to].distance - line.samples[from].distance;
                if (length < min * 0.5f)
                    for (int i = from; i <= to; i++) result[i] = RoadSurface.Asphalt;
            }
            return result;
        }

        /// <summary>Runs of one surface as [from, to] sample ranges, in lap order; the lap's end counts as a boundary.</summary>
        public static System.Collections.Generic.List<(int from, int to, RoadSurface surface)> Runs(RoadSurface[] surfaces)
        {
            var runs = new System.Collections.Generic.List<(int, int, RoadSurface)>();
            int n = surfaces.Length;
            int start = 0;
            for (int i = 1; i <= n; i++)
            {
                if (i < n && surfaces[i] == surfaces[start]) continue;
                runs.Add((start, i - 1, surfaces[start]));
                start = i;
            }
            return runs;
        }
    }
}
