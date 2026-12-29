using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>The standings as a row of small squares in the players' colours: who is still in, on which side, who holds the bomb, the flag or the crown. Names and numbers are on Tab.</summary>
    public sealed class HudPips : VisualElement
    {
        sealed class Pip
        {
            public VisualElement Root, Badge, Icon, Bar, Fill, Strike;
            public Label Slot;
            public HudIcon Shown = HudIcon.None;
        }

        readonly VisualElement[] lines = new VisualElement[3];
        readonly Dictionary<ulong, Pip> pips = new();
        readonly List<ulong> gone = new();
        readonly List<HudRankEntry> sorted = new();
        static readonly System.Comparison<HudRankEntry> BySlot = (a, b) => a.Player.Slot.CompareTo(b.Player.Slot);

        public HudPips()
        {
            AddToClassList("hud-pips");
            pickingMode = PickingMode.Ignore;
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Make(new VisualElement(), "pips-line");
                if (i < 2)
                {
                    // the team's shape as well as its colour
                    var head = NewLabel("hud-text", "pips-team");
                    Set(head, i == 0 ? "▲" : "●");
                    head.style.color = TeamColor(i);
                    lines[i].Add(head);
                }
                Add(lines[i]);
            }
        }

        public void Refresh(IReadOnlyList<HudRankEntry> entries)
        {
            // by seat, not by place: a square that never moves is found without looking for it
            sorted.Clear();
            foreach (var e in entries) if (e.Player) sorted.Add(e);
            sorted.Sort(BySlot);
            var local = NetworkPlayer.Local;
            bool red = false, blue = false, none = false;
            foreach (var e in sorted)
            {
                var pip = Get(e.Player);
                int line = e.Team is 0 or 1 ? e.Team : 2;
                red |= line == 0;
                blue |= line == 1;
                none |= line == 2;
                if (pip.Root.parent != lines[line]) lines[line].Add(pip.Root);
                Fill(pip, e, e.Player == local);
            }
            Show(lines[0], red);
            Show(lines[1], blue);
            Show(lines[2], none);

            gone.Clear();
            foreach (var (id, pip) in pips)
            {
                bool kept = false;
                foreach (var e in sorted) kept |= e.Player.NetworkObjectId == id;
                if (kept) continue;
                pip.Root.RemoveFromHierarchy();
                gone.Add(id);
            }
            foreach (ulong id in gone) pips.Remove(id);
        }

        Pip Get(NetworkPlayer player)
        {
            if (pips.TryGetValue(player.NetworkObjectId, out var pip)) return pip;
            pip = new Pip
            {
                Root = Make(new VisualElement(), "pip"),
                Slot = NewLabel("pip-slot"),
                Badge = Make(new VisualElement(), "pip-badge"),
                Icon = Make(new VisualElement(), "pip-badge-icon"),
                Bar = Make(new VisualElement(), "pip-bar"),
                Fill = Make(new VisualElement(), "pip-fill"),
                Strike = Make(new VisualElement(), "pip-strike"),
            };
            pip.Bar.Add(pip.Fill);
            pip.Badge.Add(pip.Icon);
            pip.Root.Add(pip.Slot);
            pip.Root.Add(pip.Strike);
            pip.Root.Add(pip.Bar);
            pip.Root.Add(pip.Badge);
            return pips[player.NetworkObjectId] = pip;
        }

        static void Fill(Pip pip, in HudRankEntry e, bool local)
        {
            var p = e.Player;
            Set(pip.Slot, (p.Slot + 1).ToString());
            // out: a dark hole with the number in its colour, so that a white car's does not vanish against the sky
            bool gone = e.State is HudRankState.Out or HudRankState.Watching;
            var dark = new Color(0.08f, 0.08f, 0.1f);
            pip.Slot.style.backgroundColor = gone ? dark : p.Color;
            pip.Slot.style.color = gone ? p.TextColor : p.Color.grayscale > 0.5f ? dark : Color.white;
            pip.Root.EnableInClassList("pip--local", local);
            pip.Root.EnableInClassList("pip--out", gone);
            pip.Root.EnableInClassList("pip--done", e.State == HudRankState.Finished);
            bool bar = e.Max > 0f && e.State == HudRankState.Playing;
            Show(pip.Bar, bar);
            if (bar) pip.Fill.style.width = Length.Percent(Mathf.Clamp01(e.Value / e.Max) * 100f);
            var badge = e.State == HudRankState.Finished && e.Badge <= HudIcon.None ? HudIcon.Finish : e.State == HudRankState.Out ? HudIcon.None : e.Badge;
            if (badge <= HudIcon.None) badge = HudIcon.None;
            Show(pip.Badge, badge > HudIcon.None);
            if (pip.Shown == badge) return;
            if (pip.Shown > HudIcon.None) pip.Icon.RemoveFromClassList(HudSlots.IconClass(pip.Shown));
            pip.Shown = badge;
            if (badge > HudIcon.None) pip.Icon.AddToClassList(HudSlots.IconClass(badge));
        }
    }
}
