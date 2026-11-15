using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone F, bottom centre over the hint (UI_HUD_PLAN 3.3, 5): the local player's items and abilities, where the eye
    /// already is while driving. Each is a card: a square with the icon, how many are left and a cooldown ring, and under
    /// it the key or the pad's button that uses it (drawn for the device in use) beside the item's name - never an icon
    /// alone. An item with no picture yet gets the generic one; its name says what it is. No slot, no plate (an empty
    /// plate is noise). From <see cref="Modes.GameMode.FillHudSlots"/>.
    /// </summary>
    public sealed class HudSlots : VisualElement
    {
        sealed class Slot
        {
            public VisualElement Root, Box, Icon, Label;
            public Label Name, Count, Arrow, Aim;
            public GlyphText Key;
            public HudRing Ring;
            public HudIcon ShownIcon = (HudIcon)(-1);
        }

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
                if (!used) continue;
                var d = data[i];
                // No picture for it yet: the generic one (the name under it says what it is).
                var icon = d.Icon > HudIcon.None ? d.Icon : HudIcon.PowerUp;
                if (slot.ShownIcon != icon)
                {
                    if (slot.ShownIcon > HudIcon.None) slot.Icon.RemoveFromClassList(IconClass(slot.ShownIcon));
                    slot.ShownIcon = icon;
                    slot.Icon.AddToClassList(IconClass(icon));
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
                Show(slot.Label, named || keyed);
                Set(slot.Count, d.Count >= 0 ? "×" + d.Count : string.Empty);
                Show(slot.Count, d.Count >= 0);
                slot.Ring.Value = d.Cooldown;
                slot.Root.EnableInClassList("hud-slot--cooling", d.Cooldown > 0f);
                slot.Root.EnableInClassList("hud-slot--lit", d.Lit && d.Cooldown <= 0f);
                slot.Root.EnableInClassList("hud-slot--empty", d.Count == 0);
            }
        }

        public static string IconClass(HudIcon icon) => "hud-icon--" + icon.ToString().ToLowerInvariant();

        Slot Build()
        {
            var slot = new Slot
            {
                Root = Make(new VisualElement(), "hud-slot"),
                Box = Make(new VisualElement(), "hud-slot-box"),
                Icon = Make(new VisualElement(), "hud-slot-icon"),
                Label = Make(new VisualElement(), "hud-slot-label"),
                Name = NewLabel("hud-text", "hud-slot-name"),
                Count = NewLabel("hud-text", "hud-slot-count"),
                Arrow = NewLabel("hud-text", "hud-slot-arrow"),
                Aim = NewLabel("hud-text", "hud-slot-aim"),
                Key = Make(new GlyphText(), "hud-text", "hud-slot-key"),
                Ring = new HudRing(),
            };
            // One up-pointing triangle; the back slot turns it round (USS), so no second glyph is needed from the font.
            Set(slot.Arrow, "▲");
            Show(slot.Arrow, false);
            Show(slot.Aim, false);
            slot.Box.Add(slot.Icon);
            slot.Box.Add(slot.Ring);
            slot.Box.Add(slot.Count);
            slot.Box.Add(slot.Arrow);
            slot.Label.Add(slot.Key);
            slot.Label.Add(slot.Name);
            slot.Label.Add(slot.Aim);
            slot.Root.Add(slot.Box);
            slot.Root.Add(slot.Label);
            Add(slot.Root);
            return slot;
        }
    }
}
