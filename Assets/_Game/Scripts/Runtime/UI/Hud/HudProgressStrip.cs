using System.Collections.Generic;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The race's progress strip under the header (UI_HUD_PLAN 6, R): a START → FINISH line with a dot per car in its
    /// colour, the local car's bigger and ringed yellow. Cars close together step up and down off the line so eight of
    /// them stay apart. Fed from the tower's rows (<see cref="Modes.Hud.HudRankEntry.Progress"/>).
    /// </summary>
    public sealed class HudProgressStrip : VisualElement
    {
        public struct Dot
        {
            public ulong Id;
            public Color Color;
            public float Progress;
            public bool Local;
            public bool Finished;
        }

        const float Close = 0.03f;   // nearer than this (of the strip) and they step off the line
        const float Step = 11f;      // px up or down

        readonly VisualElement track, dots;
        readonly Dictionary<ulong, VisualElement> byId = new();
        readonly List<Dot> sorted = new();
        readonly List<ulong> gone = new();
        readonly HashSet<ulong> seen = new();

        public HudProgressStrip()
        {
            AddToClassList("progress-strip");
            pickingMode = PickingMode.Ignore;
            Add(Loc.Bind(NewLabel("hud-text", "progress-end"), "hud.progress.start"));
            track = Make(new VisualElement(), "progress-track");
            dots = Make(new VisualElement(), "progress-dots");
            track.Add(dots);
            Add(track);
            Add(Loc.Bind(NewLabel("hud-text", "progress-end", "progress-end--finish"), "hud.progress.finish"));
        }

        public void Refresh(List<Dot> data)
        {
            int count = data?.Count ?? 0;
            Show(this, count > 0);
            if (count == 0) return;
            sorted.Clear();
            sorted.AddRange(data);
            sorted.Sort((a, b) => a.Progress.CompareTo(b.Progress));

            seen.Clear();
            float last = -1f;
            int lane = 0;
            foreach (var d in sorted)
            {
                // Next to the one before it: off the line, alternately above and below.
                lane = last >= 0f && d.Progress - last < Close ? (lane == 0 ? -1 : lane == -1 ? 1 : 0) : 0;
                last = d.Progress;
                var dot = Get(d.Id);
                seen.Add(d.Id);
                dot.style.left = Length.Percent(Mathf.Clamp01(d.Progress) * 100f);
                dot.style.top = lane * Step;
                dot.style.backgroundColor = d.Color;
                dot.EnableInClassList("progress-dot--local", d.Local);
                dot.EnableInClassList("progress-dot--done", d.Finished);
                if (d.Local) dot.BringToFront();
            }
            gone.Clear();
            foreach (var (id, dot) in byId)
                if (!seen.Contains(id))
                {
                    dot.RemoveFromHierarchy();
                    gone.Add(id);
                }
            foreach (var id in gone) byId.Remove(id);
        }

        VisualElement Get(ulong id)
        {
            if (byId.TryGetValue(id, out var dot)) return dot;
            dot = Make(new VisualElement(), "progress-dot");
            byId[id] = dot;
            dots.Add(dot);
            return dot;
        }
    }
}
