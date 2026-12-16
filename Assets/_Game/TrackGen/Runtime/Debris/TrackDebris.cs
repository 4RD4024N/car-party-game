using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>Each kind is one band of the decal atlas.</summary>
    public enum DecalKind : byte
    {
        SkidMark = 0,
        Marbles = 1,
        GravelSpill = 2,
        DirtTrack = 3,
    }

    [Serializable]
    public class TrackDebrisSettings
    {
        public bool enabled = true;

        [Header("Marks")]
        public bool skidMarks = true;
        public bool marbles = true;
        public bool gravelSpill = true;
        public bool dirtTracks = true;

        [Tooltip("Wide sideways arcs swept through every corner out to the outside edge (drift tracks).")]
        public bool driftArcs;

        [Tooltip("How strong the marks are, all together (0..1).")]
        [Range(0f, 1f)] public float intensity = 0.8f;

        [Tooltip("Marks sit this far above the surface, so they never flicker into it (m).")]
        [Range(0.005f, 0.06f)] public float lift = 0.02f;

        [Header("Loose things")]
        [Tooltip("Cones on the grass inside chicane apexes (cut the chicane and you knock them flying).")]
        public bool chicaneCones = true;

        [Tooltip("Loose tyres in the run-off of hairpins.")]
        public bool hairpinTyres = true;

        [Tooltip("At most this many loose things on the whole track (each is a physics body).")]
        [Range(0, 200)] public int maxLoose = 40;
    }

    public struct DecalStrip
    {
        public DecalKind kind;
        public int from, to;
        public float[] centre; // sideways offset per sample (m, + right)
        public float halfWidth;
        public float alpha;
        public float extraLift; // above the band surface (m): grass and kerbs aren't at road level
    }

    public enum LooseKind : byte { Cone, Tyre }

    public struct LooseThing
    {
        public LooseKind kind;
        public Pose pose;
        public int sample;
    }

    /// <summary>Plans wear marks (skids, marbles, gravel spill, dirt tracks) and loose cones and tyres from the analysis; deterministic per seed.</summary>
    public static class DebrisPlanner
    {
        public static List<DecalStrip> PlanMarks(TrackLine line, TrackAnalysis analysis, CrossSection[] sections,
            TrackDebrisSettings settings, int seed)
        {
            var strips = new List<DecalStrip>();
            if (!settings.enabled || analysis?.racingLineOffset == null || sections == null) return strips;
            var random = new System.Random(seed * 131 + 7);
            var samples = line.samples;
            float Rand(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // skid marks: two wheel tracks per set, a few overlapping sets from a third into the braking zone
            if (settings.skidMarks)
                foreach (var zone in analysis.brakeZones)
                {
                    if (zone.startSpeed - zone.endSpeed < 6f) continue;
                    int start = Advance(line, zone.from, zone.length * 0.35f);
                    int sets = 2 + random.Next(3);
                    for (int set = 0; set < sets; set++)
                    {
                        int from = Advance(line, start, Rand(0f, zone.length * 0.3f));
                        int to = Advance(line, zone.to, Rand(-zone.length * 0.15f, 8f));
                        float shift = Rand(-0.5f, 0.5f), alpha = Rand(0.45f, 0.95f);
                        foreach (float wheel in new[] { -0.8f, 0.8f })
                            strips.Add(Strip(line, DecalKind.SkidMark, from, to, i => analysis.racingLineOffset[i] + wheel + shift, 0.14f, alpha));
                    }
                }

            foreach (var corner in analysis.corners)
            {
                int outside = corner.direction > 0 ? -1 : 1; // sign of offsets on the outside of the bend

                if (settings.skidMarks && corner.apexSpeed < 25f && corner.turnDegrees >= 45f)
                {
                    int to = Advance(line, corner.exit, 18f);
                    foreach (float wheel in new[] { -0.8f, 0.8f })
                        strips.Add(Strip(line, DecalKind.SkidMark, corner.exit, to, i => analysis.racingLineOffset[i] + wheel, 0.12f, 0.35f));
                }

                // sideways arcs: in from the inside, out along the outside edge through the apex, back across at the exit
                if (settings.driftArcs && corner.turnDegrees >= 30f)
                {
                    int from = Advance(line, corner.entry, -22f), to = Advance(line, corner.exit, 26f);
                    float span = Mathf.Max(1f, line.Forward(from, to));
                    for (int set = 0; set < 4; set++)
                    {
                        float reach = Rand(0.5f, 0.82f), inner = Rand(0.05f, 0.4f), peak = Rand(0.45f, 0.65f), alpha = Rand(0.45f, 0.95f);
                        int start = Advance(line, from, Rand(0f, 14f)), end = Advance(line, to, -Rand(0f, 18f));
                        // four tyres cross a slide apart from each other, so the pairs spread at the peak
                        foreach (float wheel in new[] { -0.8f, 0.8f, 2.1f })
                            strips.Add(Strip(line, DecalKind.SkidMark, start, end, i =>
                            {
                                var s = samples[i];
                                float half = outside > 0 ? s.widthRight : s.widthLeft;
                                float u = Mathf.Clamp01(line.Forward(from, i) / span);
                                float rise = u < peak ? u / peak : (1f - u) / (1f - peak);
                                float w = Mathf.SmoothStep(0f, 1f, rise);
                                float at = Mathf.Lerp(-inner, reach, w) * half;
                                return outside * Mathf.Min(at + wheel * (wheel > 1f ? w : 1f), half - 0.35f);
                            }, 0.15f, alpha));
                    }
                }

                // marbles between the racing line and the outside edge
                if (settings.marbles && corner.turnDegrees >= 45f)
                {
                    int to = Advance(line, corner.exit, 12f);
                    strips.Add(Strip(line, DecalKind.Marbles, corner.apex, to, i =>
                    {
                        var s = samples[i];
                        float edge = outside > 0 ? s.widthRight - 0.4f : -(s.widthLeft - 0.4f);
                        float lineEdge = analysis.racingLineOffset[i] + outside * 1.5f;
                        return (edge + lineEdge) * 0.5f;
                    }, 1f, 0.7f, halfWidthAt: i =>
                    {
                        var s = samples[i];
                        float edge = outside > 0 ? s.widthRight - 0.4f : -(s.widthLeft - 0.4f);
                        float lineEdge = analysis.racingLineOffset[i] + outside * 1.5f;
                        return Mathf.Max(0f, Mathf.Abs(edge - lineEdge) * 0.5f);
                    }));
                }

                var exitSide = outside > 0 ? sections[corner.exit].right : sections[corner.exit].left;

                if (settings.gravelSpill && exitSide.outerType == BandType.Gravel)
                {
                    int to = Advance(line, corner.exit, 30f);
                    strips.Add(Strip(line, DecalKind.GravelSpill, corner.exit, to, i =>
                    {
                        var s = samples[i];
                        return outside > 0 ? s.widthRight - 0.9f : -(s.widthLeft - 0.9f);
                    }, 0.7f, 0.9f));
                }

                if (settings.dirtTracks && exitSide.grass > 1f && corner.turnDegrees >= 45f)
                {
                    int from = Advance(line, corner.exit, Rand(0f, 10f));
                    int to = Advance(line, from, Rand(10f, 18f));
                    float into = Rand(0.3f, 0.7f);
                    foreach (float wheel in new[] { -0.75f, 0.75f })
                        strips.Add(Strip(line, DecalKind.DirtTrack, from, to, i =>
                        {
                            var s = samples[i];
                            var side = outside > 0 ? sections[i].right : sections[i].left;
                            float road = outside > 0 ? s.widthRight : s.widthLeft;
                            return outside * (road + side.kerb + side.grass * into) + wheel;
                        }, 0.16f, 0.8f, extraLift: 0.02f));
                }
            }

            for (int i = 0; i < strips.Count; i++)
            {
                var strip = strips[i];
                strip.alpha *= settings.intensity;
                strips[i] = strip;
            }
            strips.RemoveAll(s => s.centre == null || s.centre.Length < 2);
            return strips;
        }

        public static List<LooseThing> PlanLoose(TrackLine line, TrackAnalysis analysis, CrossSection[] sections,
            TrackDebrisSettings settings)
        {
            var things = new List<LooseThing>();
            if (!settings.enabled || analysis == null || sections == null) return things;
            var samples = line.samples;

            foreach (var corner in analysis.corners)
            {
                if (things.Count >= settings.maxLoose) break;
                int inside = corner.direction > 0 ? 1 : -1;
                int outside = -inside;

                // five cones on the grass inside a chicane apex, past the kerb
                if (settings.chicaneCones && corner.chicane)
                    for (int k = -2; k <= 2 && things.Count < settings.maxLoose; k++)
                    {
                        int at = Advance(line, corner.apex, k * 3f);
                        var s = samples[at];
                        var side = inside > 0 ? sections[at].right : sections[at].left;
                        if (side.grass < 1f) continue;
                        float road = inside > 0 ? s.widthRight : s.widthLeft;
                        things.Add(Place(LooseKind.Cone, s, inside * (road + side.kerb + 0.7f), at));
                    }

                // three tyres in a hairpin's run-off, near the barrier
                if (settings.hairpinTyres && corner.hairpin)
                    for (int k = -1; k <= 1 && things.Count < settings.maxLoose; k++)
                    {
                        int at = Advance(line, corner.apex, k * 3f);
                        var s = samples[at];
                        var side = outside > 0 ? sections[at].right : sections[at].left;
                        if (side.outer < 4f) continue;
                        float road = outside > 0 ? s.widthRight : s.widthLeft;
                        things.Add(Place(LooseKind.Tyre, s, outside * (road + side.Beyond - 1.6f), at));
                    }
            }
            return things;
        }

        static LooseThing Place(LooseKind kind, TrackSample s, float lateral, int sample)
        {
            var forward = Vector3.ProjectOnPlane(s.tangent, Vector3.up).normalized;
            return new LooseThing
            {
                kind = kind,
                pose = new Pose(s.PointAt(lateral), Quaternion.LookRotation(forward, Vector3.up)),
                sample = sample,
            };
        }

        static DecalStrip Strip(TrackLine line, DecalKind kind, int from, int to, Func<int, float> centre, float halfWidth,
            float alpha, Func<int, float> halfWidthAt = null, float extraLift = 0f)
        {
            var offsets = new List<float>();
            float width = halfWidth;
            for (int i = from, guard = 0; guard <= line.Count; guard++)
            {
                offsets.Add(centre(i));
                if (halfWidthAt != null) width = Mathf.Min(width, Mathf.Max(0.05f, halfWidthAt(i)));
                if (i == to) break;
                int next = line.Wrap(i + 1);
                if (next == i) break;
                i = next;
            }
            return new DecalStrip { kind = kind, from = from, to = to, centre = offsets.ToArray(), halfWidth = width, alpha = alpha, extraLift = extraLift };
        }

        public static int Advance(TrackLine line, int from, float metres)
        {
            int i = from;
            if (metres >= 0f)
                for (float d = 0f; d < metres; )
                {
                    int next = line.Wrap(i + 1);
                    if (next == i) break;
                    d += line.Gap(i);
                    i = next;
                }
            else
                for (float d = 0f; d < -metres; )
                {
                    int prev = line.Wrap(i - 1);
                    if (prev == i) break;
                    d += line.Gap(prev);
                    i = prev;
                }
            return i;
        }
    }
}
