using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone F: the local player's items and abilities as cards: icon, name, key, fire direction.</summary>
    public sealed class HudSlots : VisualElement
    {
        sealed class Slot
        {
            public VisualElement Root, Box, Glow, Icon, Info, Edge;
            public Label Tag, Name, Count;
            public UseRow Use, Back;
            public HudRing Ring;
            public HudIcon ShownIcon = (HudIcon)(-1);
            public Color ShownTint = new(-1f, 0f, 0f, 0f);
            public bool Used;
        }

        // a key and which way it fires
        sealed class UseRow
        {
            public readonly VisualElement Root = Make(new VisualElement(), "hud-slot-use");
            readonly GlyphText key = Make(new GlyphText(), "hud-text", "hud-slot-key");
            readonly HudArrowShape arrow = Make(new HudArrowShape(), "hud-slot-arrow");
            readonly Label word = NewLabel("hud-text", "hud-slot-aim");

            public UseRow()
            {
                Root.Add(key);
                Root.Add(arrow);
                Root.Add(word);
            }

            public void Set(string action, int aim, bool lit, bool plain)
            {
                bool keyed = !string.IsNullOrEmpty(action);
                key.Template = keyed ? "{" + action + "}" : null;
                Show(key, keyed);
                Show(arrow, aim != 0);
                Show(word, aim != 0 && !plain);
                if (aim != 0) HudFormat.Set(word, Loc.T(aim > 0 ? "hud.aim.forward" : "hud.aim.back"));
                Root.EnableInClassList("hud-slot-use--back", aim < 0);
                Root.EnableInClassList("hud-slot-use--lit", lit);
                Show(Root, keyed || aim != 0);
            }
        }

        static readonly Color OwnTint = new(1f, 0.78f, 0.17f, 1f), GoingTint = new(1f, 0.32f, 0.3f, 1f);

        readonly List<Slot> slots = new();

        /// <summary>Picture and key only (an ability's name while it is new): no name, tag, way in words or free place (the name pops up as it is taken).</summary>
        public bool Plain;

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
            // a swap changes two cards; only the one now in hand jumps
            bool selectedPopped = false;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                bool used = i < count && !(Plain && data[i].Vacant);
                Show(slot.Root, used);
                if (!used)
                {
                    slot.Used = false;
                    continue;
                }
                var d = data[i];
                var icon = d.Vacant ? HudIcon.None : d.Icon > HudIcon.None ? d.Icon : HudIcon.PowerUp;
                if (slot.ShownIcon != icon || !slot.Used)
                {
                    if (slot.ShownIcon > HudIcon.None) slot.Icon.RemoveFromClassList(IconClass(slot.ShownIcon));
                    slot.ShownIcon = icon;
                    if (icon > HudIcon.None) slot.Icon.AddToClassList(IconClass(icon));
                    if (!d.Vacant && !(selectedPopped && d.Kind == HudSlotKind.Spare)) Pop(slot.Root);
                    selectedPopped |= d.Kind == HudSlotKind.Selected;
                }
                slot.Used = true;
                // going: the card reddens, its picture shrinks and the ring closes round it
                bool going = d.Discard > 0f;
                var tint = going ? GoingTint : d.Tint.a > 0f ? d.Tint : OwnTint;
                if (slot.ShownTint != tint)
                {
                    slot.ShownTint = tint;
                    slot.Edge.style.backgroundColor = tint;
                    slot.Glow.style.backgroundColor = new Color(tint.r, tint.g, tint.b, 0.2f);
                    slot.Box.style.borderTopColor = slot.Box.style.borderBottomColor =
                        slot.Box.style.borderLeftColor = slot.Box.style.borderRightColor = new Color(tint.r, tint.g, tint.b, 0.75f);
                    slot.Ring.style.color = tint;
                }
                bool named = !string.IsNullOrEmpty(d.NameKey) && (!Plain || going || d.Kind == HudSlotKind.Plain) && (!Plain || HudTeach.Words(d.NameKey));
                Set(slot.Name, named ? Loc.T(d.NameKey) : string.Empty);
                Show(slot.Name, named);
                slot.Use.Set(d.Action, d.Aim, d.Lit, Plain);
                slot.Back.Set(d.BackAction, string.IsNullOrEmpty(d.BackAction) ? 0 : -1, d.BackLit, Plain);
                string tag = d.Kind switch
                {
                    HudSlotKind.Selected => "hud.slot.selected",
                    HudSlotKind.Spare => "hud.slot.spare",
                    HudSlotKind.Effect => "hud.slot.effect",
                    _ => null,
                };
                Show(slot.Tag, tag != null && !Plain);
                if (tag != null) Set(slot.Tag, Loc.T(tag));
                Show(slot.Info, named || !string.IsNullOrEmpty(d.Action));
                Set(slot.Count, d.Count >= 0 ? "×" + d.Count : string.Empty);
                Show(slot.Count, d.Count >= 0);
                SmoothBar.Fill(slot.Ring, going ? d.Discard : d.Cooldown);
                slot.Icon.style.scale = new Scale(Vector2.one * (1f - 0.55f * d.Discard));
                slot.Root.EnableInClassList("hud-slot--going", going);
                slot.Root.EnableInClassList("hud-slot--cooling", d.Cooldown > 0f);
                slot.Root.EnableInClassList("hud-slot--lit", d.Lit && d.Cooldown <= 0f);
                slot.Root.EnableInClassList("hud-slot--empty", d.Count == 0);
                slot.Root.EnableInClassList("hud-slot--selected", d.Kind == HudSlotKind.Selected);
                slot.Root.EnableInClassList("hud-slot--spare", d.Kind == HudSlotKind.Spare);
                slot.Root.EnableInClassList("hud-slot--effect", d.Kind == HudSlotKind.Effect);
                slot.Root.EnableInClassList("hud-slot--vacant", d.Vacant);
                // twice and a half a second: seen from the corner of the eye, no strobe
                slot.Root.EnableInClassList("hud-slot--alert", d.Alert && Mathf.Repeat(UiClock.Now * 2.5f, 1f) < 0.55f);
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
                Use = new UseRow(),
                Back = new UseRow(),
                Edge = Make(new VisualElement(), "hud-slot-edge"),
                Tag = NewLabel("hud-slot-tag"),
                Name = NewLabel("hud-text", "hud-slot-name"),
                Count = NewLabel("hud-text", "hud-slot-count"),
                Ring = new HudRing(),
            };
            slot.Box.Add(slot.Glow);
            slot.Box.Add(slot.Icon);
            slot.Box.Add(slot.Ring);
            slot.Box.Add(slot.Count);
            var uses = Make(new VisualElement(), "hud-slot-uses");
            uses.Add(slot.Use.Root);
            uses.Add(slot.Back.Root);
            slot.Info.Add(slot.Tag);
            slot.Info.Add(slot.Name);
            slot.Info.Add(uses);
            slot.Root.Add(slot.Box);
            slot.Root.Add(slot.Info);
            slot.Root.Add(slot.Edge);
            Add(slot.Root);
            return slot;
        }
    }
}
