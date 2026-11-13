using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Where to look (UI_HUD_PLAN 3.3): each target the mode gives (<see cref="Modes.GameMode.FillHudArrows"/>) pinned to
    /// the screen's edge with its distance while it is off screen, or as a marker over it while on screen (when the
    /// mode asks). The one that matters now is yellow and bigger; a team's is in its colour. Placed every frame.
    /// </summary>
    public sealed class HudArrows : VisualElement
    {
        const float Margin = 70f;

        sealed class Mark
        {
            public VisualElement Root;
            public HudArrowShape Arrow;
            public VisualElement Pin;
            public Label Distance;
        }

        readonly List<Mark> marks = new();

        public HudArrows()
        {
            AddToClassList("cp-layer");
            AddToClassList("hud-arrows");
            pickingMode = PickingMode.Ignore;
        }

        /// <param name="from">Where distances are measured from (the local car).</param>
        public void Refresh(List<HudArrow> targets, Camera cam, Vector3 from)
        {
            int count = cam && panel != null && targets != null ? targets.Count : 0;
            while (marks.Count < count) marks.Add(Build());
            int shown = 0;
            for (int i = 0; i < count; i++)
            {
                var t = targets[i];
                bool onScreen = WorldLabels.ScreenPoint(panel, cam, t.Position, Margin, out var at, out float angle);
                if (onScreen && !t.OnScreen) continue;
                var mark = marks[shown++];
                Show(mark.Root, true);
                mark.Root.style.left = at.x;
                mark.Root.style.top = at.y;
                Show(mark.Arrow, !onScreen);
                Show(mark.Pin, onScreen);
                if (!onScreen) mark.Arrow.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
                Set(mark.Distance, Loc.Distance(Vector3.Distance(from, t.Position)));
                mark.Root.EnableInClassList("hud-mark--primary", t.Primary);
                if (t.Team >= 0)
                {
                    var tint = TeamColor(t.Team);
                    mark.Arrow.style.color = tint;
                    mark.Pin.style.backgroundColor = tint;
                }
                else
                {
                    mark.Arrow.style.color = StyleKeyword.Null;
                    mark.Pin.style.backgroundColor = StyleKeyword.Null;
                }
            }
            for (int i = shown; i < marks.Count; i++) Show(marks[i].Root, false);
        }

        Mark Build()
        {
            var mark = new Mark
            {
                Root = Make(new VisualElement(), "hud-mark"),
                Arrow = new HudArrowShape(),
                Pin = Make(new VisualElement(), "hud-mark-pin"),
                Distance = NewLabel("hud-text", "hud-mark-distance"),
            };
            mark.Root.Add(mark.Arrow);
            mark.Root.Add(mark.Pin);
            mark.Root.Add(mark.Distance);
            Add(mark.Root);
            return mark;
        }
    }
}
