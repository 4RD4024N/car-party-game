using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone B under the mode's name and clock: map name, goal line and fuse bar; labels are pooled.</summary>
    public sealed class HudHeader : VisualElement
    {
        const float MapNameSeconds = 4f;

        readonly HudObjective objective = new();
        readonly Label map;
        readonly VisualElement line, chips, fuse, fuseFill;
        readonly List<Label> counters = new();
        readonly List<Label> chipLabels = new();

        /// <summary>Only what no other piece tells (<see cref="HudSay"/>). The last lap: the counter swells once and settles, instead of staying big beside a chip.</summary>
        public bool Plain;
        bool lastLap;

        public HudHeader()
        {
            AddToClassList("hud-header");
            pickingMode = PickingMode.Ignore;
            map = NewLabel("hud-text", "hud-map");
            line = Make(new VisualElement(), "hud-objective");
            chips = Make(new VisualElement(), "hud-chips");
            fuse = Make(new VisualElement(), "hud-fuse");
            fuseFill = Make(new VisualElement(), "hud-fuse-fill");
            fuse.Add(fuseFill);
            Add(map);
            Add(line);
            Add(fuse);
            Add(chips);
        }

        public void Refresh(GameMode mode, float intoRound, bool demo = false)
        {
            objective.Clear();
            if (demo) HudDemo.FillObjective(objective);
            else if (mode) mode.FillHudObjective(objective);
            if (Plain)
            {
                objective.Counters.RemoveAll(static c => !HudSay.Shows(c));
                objective.Chips.RemoveAll(static c => !HudSay.Shows(c));
            }

            bool showMap = objective.MapKey != null && intoRound >= 0f && intoRound < MapNameSeconds;
            Show(map, showMap);
            if (showMap)
            {
                Set(map, Loc.T(objective.MapKey));
                map.style.opacity = Mathf.Clamp01((MapNameSeconds - intoRound) / 0.6f);
            }

            Pool(counters, line, objective.Counters.Count, "hud-counter");
            for (int i = 0; i < objective.Counters.Count; i++)
            {
                var c = objective.Counters[i];
                var label = counters[i];
                Set(label, c.Text.Render());
                label.EnableInClassList("hud-counter--team", c.Team >= 0);
                bool final = c.Icon == HudIcon.Lap && c.Max > 1f && c.Value >= c.Max;
                label.EnableInClassList("hud-counter--final", final);
                label.EnableInClassList("hud-counter--plain", Plain);
                if (c.Icon == HudIcon.Lap)
                {
                    if (Plain && final && !lastLap)
                    {
                        label.AddToClassList("hud-counter--beat");
                        label.schedule.Execute(() => label.RemoveFromClassList("hud-counter--beat")).ExecuteLater(1100);
                    }
                    lastLap = final;
                }
                if (c.Team >= 0) label.style.borderBottomColor = TeamColor(c.Team);
                else label.style.borderBottomColor = StyleKeyword.Null;
            }
            Show(line, objective.Counters.Count > 0);

            Pool(chipLabels, chips, objective.Chips.Count, "hud-chip");
            for (int i = 0; i < objective.Chips.Count; i++) HudChips.Apply(chipLabels[i], objective.Chips[i]);
            Show(chips, objective.Chips.Count > 0);

            bool hasFuse = objective.Fuse >= 0f && !Plain; // plain: round the bomb itself
            Show(fuse, hasFuse);
            if (hasFuse)
            {
                SmoothBar.Width(fuseFill, objective.Fuse);
                fuse.EnableInClassList("hud-fuse--short", objective.Fuse < 0.25f);
            }
        }

        static void Pool(List<Label> pool, VisualElement parent, int count, string className)
        {
            while (pool.Count < count)
            {
                var label = NewLabel("hud-text", className);
                pool.Add(label);
                parent.Add(label);
            }
            for (int i = 0; i < pool.Count; i++) Show(pool[i], i < count);
        }
    }
}
