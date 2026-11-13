using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone B under the mode's name and clock (GameUI keeps those): the map's name for the round's first seconds, the
    /// goal line - counters and chips, an icon and a number, never a sentence and never the clock again - and the
    /// fuse bar (<see cref="GameMode.FillHudObjective"/>). Labels are pooled; nothing is built per refresh.
    /// </summary>
    public sealed class HudHeader : VisualElement
    {
        const float MapNameSeconds = 4f;

        readonly HudObjective objective = new();
        readonly Label map;
        readonly VisualElement line, chips, fuse, fuseFill;
        readonly List<Label> counters = new();
        readonly List<Label> chipLabels = new();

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

        /// <param name="intoRound">Seconds since the round started (the map's name only for the first few).</param>
        public void Refresh(GameMode mode, float intoRound, bool demo = false)
        {
            objective.Clear();
            if (demo) HudDemo.FillObjective(objective);
            else if (mode) mode.FillHudObjective(objective);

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
                if (c.Team >= 0) label.style.borderBottomColor = TeamColor(c.Team);
                else label.style.borderBottomColor = StyleKeyword.Null;
            }
            Show(line, objective.Counters.Count > 0);

            Pool(chipLabels, chips, objective.Chips.Count, "hud-chip");
            for (int i = 0; i < objective.Chips.Count; i++) HudChips.Apply(chipLabels[i], objective.Chips[i]);
            Show(chips, objective.Chips.Count > 0);

            bool hasFuse = objective.Fuse >= 0f;
            Show(fuse, hasFuse);
            if (hasFuse)
            {
                fuseFill.style.width = Length.Percent(Mathf.Clamp01(objective.Fuse) * 100f);
                fuse.EnableInClassList("hud-fuse--short", objective.Fuse < 0.25f);
            }
        }

        // As many labels as needed in place, the rest hidden (kept for the next time).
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
