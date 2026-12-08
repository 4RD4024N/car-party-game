using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone F: the local player's items and abilities as cards in the item's colour: the icon in a square (count, cooldown ring), beside it the name, and under the name the key that uses it and which way it fires.</summary>
    public sealed class HudSlots : VisualElement
    {
        sealed class Slot
        {
            public VisualElement Root, Box, Glow, Icon, Info, Use, Edge;
            public Label Name, Count, Aim;
            public HudArrowShape Arrow;
            public GlyphText Key;
            public HudRing Ring;
            public HudIcon ShownIcon = (HudIcon)(-1);
            public Color ShownTint = new(-1f, 0f, 0f, 0f);
            public bool Used;
        }

        /// <summary>The HUD's yellow, for a slot that has no colour of its own.</summary>
        static readonly Color Plain = new(1f, 0.78f, 0.17f, 1f);

        readonly List<Slot> slots = new();

        public HudSlots()
        {
            AddToClassList("hud-slots");
            pickingMode = PickingMode.Ignore;
        }

        public void Refresh(List<HudSlot> data)
        {
            int count = data?.Count ?? 0;
            Show(this, count > 0);
            while (slots.Count < count) slots.Add(Build());
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                bool used = i < count;
                Show(slot.Root, used);
                if (!used)
                {
                    slot.Used = false;
                    continue;
                }
                var d = data[i];
                var icon = d.Icon > HudIcon.None ? d.Icon : HudIcon.PowerUp;
                if (slot.ShownIcon != icon || !slot.Used)
                {
                    if (slot.ShownIcon > HudIcon.None) slot.Icon.RemoveFromClassList(IconClass(slot.ShownIcon));
                    slot.ShownIcon = icon;
                    slot.Icon.AddToClassList(IconClass(icon));
                    // a new item lands on the card with a jump
                    Pop(slot.Root);
                }
                slot.Used = true;
                var tint = d.Tint.a > 0f ? d.Tint : Plain;
                if (slot.ShownTint != tint)
                {
                    slot.ShownTint = tint;
                    slot.Edge.style.backgroundColor = tint;
                    slot.Glow.style.backgroundColor = new Color(tint.r, tint.g, tint.b, 0.2f);
                    slot.Box.style.borderTopColor = slot.Box.style.borderBottomColor =
                        slot.Box.style.borderLeftColor = slot.Box.style.borderRightColor = new Color(tint.r, tint.g, tint.b, 0.75f);
                    slot.Ring.style.color = tint;
                }
                bool named = !string.IsNullOrEmpty(d.NameKey);
                Set(slot.Name, named ? Loc.T(d.NameKey) : string.Empty);
                Show(slot.Name, named);
                bool keyed = !string.IsNullOrEmpty(d.Action);
                slot.Key.Template = keyed ? "{" + d.Action + "}" : null;
                Show(slot.Key, keyed);
                bool aimed = d.Aim != 0;
                Show(slot.Arrow, aimed);
                Show(slot.Aim, aimed);
                slot.Root.EnableInClassList("hud-slot--back", d.Aim < 0);
                if (aimed) Set(slot.Aim, Loc.T(d.Aim > 0 ? "hud.aim.forward" : "hud.aim.back"));
                Show(slot.Use, keyed || aimed);
                Show(slot.Info, named || keyed);
                Set(slot.Count, d.Count >= 0 ? "×" + d.Count : string.Empty);
                Show(slot.Count, d.Count >= 0);
                slot.Ring.Value = d.Cooldown;
                slot.Root.EnableInClassList("hud-slot--cooling", d.Cooldown > 0f);
                slot.Root.EnableInClassList("hud-slot--lit", d.Lit && d.Cooldown <= 0f);
                slot.Root.EnableInClassList("hud-slot--empty", d.Count == 0);
                slot.Root.EnableInClassList("hud-slot--spare", d.Spare);
            }
        }

        public static string IconClass(HudIcon icon) => "hud-icon--" + icon.ToString().ToLowerInvariant();

        // up to the class's size at once, back down by the card's own transition
        static void Pop(VisualElement card)
        {
            card.AddToClassList("hud-slot--pop");
            card.schedule.Execute(() => card.RemoveFromClassList("hud-slot--pop")).ExecuteLater(110);
        }

        Slot Build()
        {
            var slot = new Slot
            {
                Root = Make(new VisualElement(), "hud-slot"),
                Box = Make(new VisualElement(), "hud-slot-box"),
                Glow = Make(new VisualElement(), "hud-slot-glow"),
                Icon = Make(new VisualElement(), "hud-slot-icon"),
                Info = Make(new VisualElement(), "hud-slot-info"),
                Use = Make(new VisualElement(), "hud-slot-use"),
                Edge = Make(new VisualElement(), "hud-slot-edge"),
                Name = NewLabel("hud-text", "hud-slot-name"),
                Count = NewLabel("hud-text", "hud-slot-count"),
                Aim = NewLabel("hud-text", "hud-slot-aim"),
                Arrow = Make(new HudArrowShape(), "hud-slot-arrow"),
                Key = Make(new GlyphText(), "hud-text", "hud-slot-key"),
                Ring = new HudRing(),
            };
            Show(slot.Arrow, false);
            Show(slot.Aim, false);
            slot.Box.Add(slot.Glow);
            slot.Box.Add(slot.Icon);
            slot.Box.Add(slot.Ring);
            slot.Box.Add(slot.Count);
            slot.Use.Add(slot.Key);
            slot.Use.Add(slot.Arrow);
            slot.Use.Add(slot.Aim);
            slot.Info.Add(slot.Name);
            slot.Info.Add(slot.Use);
            slot.Root.Add(slot.Box);
            slot.Root.Add(slot.Info);
            slot.Root.Add(slot.Edge);
            Add(slot.Root);
            return slot;
        }
    }
}
